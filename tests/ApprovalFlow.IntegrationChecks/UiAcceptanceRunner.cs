using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class UiAcceptanceRunner
{
    public static async Task RunAsync(string? publishedAppPath = null, bool sqlite = false)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ApprovalFlow.sln")))
            directory = directory.Parent;
        var root = directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        var appPath = publishedAppPath is null ? Path.Combine(root, "src/ApprovalFlow.Web/bin/Debug/net10.0/ApprovalFlow.Web.dll") : Path.GetFullPath(publishedAppPath, root);
        if (!File.Exists(appPath)) throw new FileNotFoundException("Application DLL not found.", appPath);
        var contentRoot = publishedAppPath is null ? Path.Combine(root, "src/ApprovalFlow.Web") : Path.GetDirectoryName(appPath)!;
        var databaseName = $"ApprovalFlow_UiCheck_{Guid.NewGuid():N}";
        var sqlitePath = Path.Combine(Path.GetTempPath(), databaseName + ".db");
        var connection = sqlite ? $"Data Source={sqlitePath};Foreign Keys=True;Default Timeout=30;Pooling=False"
            : $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
        listener.Stop();
        await using ApprovalFlowDbContext db = sqlite
            ? new SqliteApprovalFlowDbContext(new DbContextOptionsBuilder<SqliteApprovalFlowDbContext>().UseSqlite(connection).Options)
            : new ApprovalFlowDbContext(new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connection).Options);
        Process? server = null;
        Task<string>? stdout = null, stderr = null;
        try
        {
            await db.Database.MigrateAsync();
            var unit = new OrganizationUnit("UI", "驗收部門"); db.OrganizationUnits.Add(unit);
            var hasher = new PasswordHasher<UserProfile>();
            var people = new Dictionary<string, UserProfile>(StringComparer.Ordinal);
            foreach (var number in new[] { "UI-ADMIN", "UI-ADMIN-MOBILE", "UI-USER", "UI-MANAGER", "UI-HR", "UI-HR-MOBILE", "UI-FIRST" })
            {
                var person = UserProfile.CreateUnpaired(number, $"{number.ToLowerInvariant()}@example.com", number, unit.Id, null, null, false);
                if (number is "UI-ADMIN" or "UI-ADMIN-MOBILE") person.BootstrapLocalAdministrator(); else person.Activate();
                if (number != "UI-FIRST") person.SetLocalPasswordHash(hasher.HashPassword(person, "Acceptance-password-2026"));
                people.Add(number, person);
                db.Users.Add(person);
            }
            people["UI-ADMIN"].AssignManager(people["UI-MANAGER"].Id);
            people["UI-ADMIN-MOBILE"].AssignManager(people["UI-MANAGER"].Id);
            await db.SaveChangesAsync();
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = root };
            start.ArgumentList.Add(appPath);
            start.ArgumentList.Add("--contentRoot"); start.ArgumentList.Add(contentRoot);
            start.ArgumentList.Add("--urls"); start.ArgumentList.Add(url);
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["DOTNET_ENVIRONMENT"] = "Development";
            start.Environment["Database__Provider"] = sqlite ? "Sqlite" : "SqlServer";
            start.Environment["ConnectionStrings__ApprovalFlow"] = connection;
            if (sqlite) start.Environment["ConnectionStrings__ApprovalFlowSqlite"] = connection;
            start.Environment["Email__Enabled"] = "false";
            start.Environment["Attachments__RootPath"] = Path.Combine(root, "App_Data/acceptance-ui-attachments");
            start.Environment["Database__SqliteAttachmentsPath"] = Path.Combine(root, "App_Data/acceptance-ui-attachments");
            server = Process.Start(start) ?? throw new InvalidOperationException("Could not start UI test server.");
            stdout = server.StandardOutput.ReadToEndAsync(); stderr = server.StandardError.ReadToEndAsync();
            using var probe = new HttpClient(); var ready = false;
            for (var attempt = 0; attempt < 60; attempt++)
            {
                if (server.HasExited) throw new InvalidOperationException("UI server exited before ready.");
                try
                {
                    using var response = await probe.GetAsync(url + "/health/ready");
                    ready = response.IsSuccessStatusCode;
                    if (ready && sqlite)
                    {
                        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                        ready = document.RootElement.GetProperty("databaseProvider").GetString() == "SQLite";
                    }
                }
                catch (HttpRequestException) { }
                if (ready) break;
                await Task.Delay(500);
            }
            if (!ready) throw new InvalidOperationException("UI server did not become ready.");
            var python = new ProcessStartInfo("py") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
                RedirectStandardOutput = true, RedirectStandardError = true };
            python.Environment["PYTHONIOENCODING"] = "utf-8";
            python.Environment["APPROVALFLOW_ACCEPTANCE_URL"] = url;
            python.ArgumentList.Add("tests/acceptance_ui.py");
            using var check = Process.Start(python) ?? throw new InvalidOperationException("Could not start Playwright.");
            var checkOutput = check.StandardOutput.ReadToEndAsync();
            var checkError = check.StandardError.ReadToEndAsync();
            await check.WaitForExitAsync();
            var result = await checkOutput + await checkError;
            await File.WriteAllTextAsync(Path.Combine(root, "App_Data/acceptance-playwright.log"), result);
            Console.WriteLine(result);
            if (check.ExitCode != 0) throw new InvalidOperationException($"Playwright exited {check.ExitCode}.");
            Console.WriteLine($"PASS: UI acceptance against production cookie/CSRF/assignment-lock pipeline and disposable {(sqlite ? "SQLite" : "SQL Server")} database.");
        }
        finally
        {
            if (server is not null)
            {
                if (!server.HasExited) server.Kill(entireProcessTree: true);
                await server.WaitForExitAsync();
                await File.WriteAllTextAsync(Path.Combine(root, "App_Data/acceptance-ui-server.log"),
                    (stdout is null ? "" : await stdout) + (stderr is null ? "" : await stderr));
                server.Dispose();
            }
            if (!databaseName.StartsWith("ApprovalFlow_UiCheck_", StringComparison.Ordinal) || databaseName.Length != 53)
                throw new InvalidOperationException("UI cleanup target failed validation.");
            await db.Database.EnsureDeletedAsync();
            if (sqlite && File.Exists(sqlitePath + ".write.lock")) File.Delete(sqlitePath + ".write.lock");
        }
    }
}

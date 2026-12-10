using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Infrastructure;
using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Web.Deployment;
using ApprovalFlow.Web.Endpoints;
using ApprovalFlow.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class SqliteAcceptanceRunner
{
    public static async Task RunAsync()
    {
        ProductionConfigurationChecks.Run();
        await VerifyBootstrapAsync();
        var name = "ApprovalFlow_SqliteCheck_" + Guid.NewGuid().ToString("N");
        var path = Path.Combine(Path.GetTempPath(), name + ".db");
        var connection = $"Data Source={path};Foreign Keys=True;Default Timeout=30;Pooling=False";
        var options = new DbContextOptionsBuilder<SqliteApprovalFlowDbContext>().UseSqlite(connection).Options;
        await using var db = new SqliteApprovalFlowDbContext(options);
        WebApplication? app = null;
        try
        {
            await db.Database.MigrateAsync();
            var sqliteVersion = await db.Database.SqlQueryRaw<string>("SELECT sqlite_version() AS [Value]").SingleAsync();
            if (!Version.TryParse(sqliteVersion, out var nativeVersion) || nativeVersion < new Version(3, 50, 2))
                throw new InvalidOperationException("SQLite native library is older than the patched version 3.50.2.");
            Console.WriteLine($"PASS: SQLite engine version {sqliteVersion} meets the security minimum.");
            var root = new OrganizationUnit("SQLITE", "SQLite 驗收");
            var admin = UserProfile.CreateUnpaired("SQLITE-ADMIN", "sqlite-admin@example.invalid", "SQLite 管理員", root.Id, null, null, false);
            admin.BootstrapLocalAdministrator(); admin.SetLocalPasswordHash("test-host-only"); db.AddRange(root, admin);
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            // Exercise competing context snapshots independently of the serialized API writer lease.
            await using (var first = new SqliteApprovalFlowDbContext(options))
            await using (var second = new SqliteApprovalFlowDbContext(options))
            {
                var a = await first.Users.SingleAsync(x => x.Id == admin.Id);
                var b = await second.Users.SingleAsync(x => x.Id == admin.Id);
                var original = a.RowVersion.ToArray(); a.RecordFailedLocalLogin(DateTime.UtcNow); await first.SaveChangesAsync();
                if (a.RowVersion.Length != 8 || a.RowVersion.SequenceEqual(original)) throw new InvalidOperationException("SQLite did not advance its version token.");
                b.RecordFailedLocalLogin(DateTime.UtcNow);
                try { await second.SaveChangesAsync(); throw new InvalidOperationException("SQLite accepted a stale writer."); }
                catch (DbUpdateConcurrencyException) { }
            }
            var fault = new AcceptanceFault();
            var builder = WebApplication.CreateBuilder(); builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Services.AddDbContext<SqliteApprovalFlowDbContext>(o => o.UseSqlite(connection).AddInterceptors(fault));
            builder.Services.AddScoped<ApprovalFlowDbContext>(s => s.GetRequiredService<SqliteApprovalFlowDbContext>());
            builder.Services.AddProblemDetails(); builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
            builder.Services.AddSingleton<ApprovalFlow.Application.Routing.ApprovalRouteResolver>();
            builder.Services.AddSingleton<ApprovalFlow.Application.Leave.BusinessHourCalculator>();
            builder.Services.AddAuthentication("TestOnly").AddScheme<AuthenticationSchemeOptions, TestOnlyAuthentication>("TestOnly", _ => { });
            builder.Services.AddScoped<IAuthorizationHandler, ProvisionedAdministratorHandler>();
            builder.Services.AddScoped<IAuthorizationHandler, ProvisionedHumanResourcesHandler>();
            builder.Services.AddAuthorizationBuilder().AddPolicy(AuthorizationPolicies.Administrator,
                p => p.RequireRole(AuthorizationPolicies.AdministratorRole).AddRequirements(new ProvisionedAdministratorRequirement()))
                .AddPolicy(AuthorizationPolicies.HumanResources,
                p => p.RequireRole(AuthorizationPolicies.HumanResourcesRole, AuthorizationPolicies.AdministratorRole)
                    .AddRequirements(new ProvisionedHumanResourcesRequirement()));
            app = builder.Build(); app.UseExceptionHandler(); app.UseAuthentication(); app.UseAuthorization(); app.UseMiddleware<SqliteWriteMiddleware>();
            app.MapOrganizationAdminEndpoints(); app.MapPersonnelAdministrationEndpoints(); app.MapCurrentUserEndpoints();
            app.MapApprovalTaskEndpoints(); app.MapDynamicFormRequestEndpoints(); app.MapSubmitRequestEndpoints();
            app.MapLeaveRequestEndpoints(); app.MapAttendanceEndpoints(); app.MapAttendanceAdministrationEndpoints(); app.MapPurchaseRequestEndpoints(); app.MapRequestTimelineEndpoints(); app.MapUserDirectoryEndpoints();
            app.MapFormDesignerEndpoints(); app.MapWorkflowEndpoints(); app.MapMyRequestEndpoints(); app.MapRequestLifecycleEndpoints();
            app.MapEmailNotificationAdminEndpoints(); app.MapAttachmentScanAdminEndpoints(); app.MapAuditLogAdminEndpoints();
            app.MapApprovalTimingEndpoints(); app.MapScheduledProxyEndpoints();
            await app.StartAsync();
            await AttendanceAcceptanceChecks.RunAsync(new Uri(app.Urls.Single()), db, root.Id, admin.Id);
            await AttendanceAdministrationAcceptanceChecks.RunAsync(new Uri(app.Urls.Single()), db, root.Id, admin.Id);
            await AcceptanceChecks.RunAsync(new Uri(app.Urls.Single()), db, admin.Id, root.Id, fault);
            await using var reopened = new SqliteApprovalFlowDbContext(options);
            if (!await reopened.FormRequests.AnyAsync() || !await reopened.AuditLogs.AnyAsync()) throw new InvalidOperationException("SQLite data did not persist.");
            Console.WriteLine("PASS: SQLite migration, persistent data, eight-byte optimistic versions and API acceptance without SQL Server.");
        }
        finally
        {
            if (app is not null) { await app.StopAsync(); await app.DisposeAsync(); }
            if (!name.StartsWith("ApprovalFlow_SqliteCheck_", StringComparison.Ordinal) || Path.GetDirectoryName(path) != Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar))
                throw new InvalidOperationException("SQLite cleanup target failed validation.");
            await db.Database.EnsureDeletedAsync();
            if (File.Exists(path + ".write.lock")) File.Delete(path + ".write.lock");
        }
    }

    private static async Task VerifyBootstrapAsync()
    {
        var name = "ApprovalFlow_BootstrapCheck_" + Guid.NewGuid().ToString("N");
        var path = Path.Combine(Path.GetTempPath(), name + ".db");
        var connection = $"Data Source={path};Foreign Keys=True;Pooling=False";
        var services = new ServiceCollection();
        services.AddInfrastructure(connection, Path.GetTempPath(), "Sqlite");
        await using var provider = services.BuildServiceProvider();
        try
        {
            await SqliteDevelopmentDatabase.InitializeAsync(provider);
            await AttendanceFormCatalogInitializer.InitializeAsync(provider);
            using (var scope = provider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApprovalFlowDbContext>();
                var users = await db.Users.ToListAsync();
                if (users.Count != 1 || users[0].EmployeeNumber != "112011" || !users[0].IsSystemAdministrator
                    || !users[0].MustChangePassword || users[0].PasswordHash is not null)
                    throw new InvalidOperationException("SQLite first-start administrator was not initialized safely.");
                var codes = await db.WorkflowDefinitions.Where(x => x.Code == "LEAVE-STANDARD" || x.Code == "PURCHASE-STANDARD")
                    .OrderBy(x => x.Code).Select(x => x.Code).ToListAsync();
                if (!codes.SequenceEqual(new[] { "LEAVE-STANDARD", "PURCHASE-STANDARD" }))
                    throw new InvalidOperationException("SQLite baseline workflows were not installed.");
                var attendanceForms = await db.FormDefinitions.Include(x => x.Versions).ThenInclude(x => x.Fields)
                    .Where(x => x.Code.StartsWith("ATTENDANCE-")).OrderBy(x => x.Code).ToListAsync();
                if (!attendanceForms.Select(x => x.Code).SequenceEqual(new[]
                    { "ATTENDANCE-OVERTIME", "ATTENDANCE-PUNCH-CORRECTION", "ATTENDANCE-TRAVEL" })
                    || attendanceForms.Any(x => x.Versions.Count != 1 || x.Versions.Single().Fields.Count == 0))
                    throw new InvalidOperationException("SQLite attendance request forms were not initialized.");
                users[0].SetLocalPasswordHash("test-only-preserved-password-hash");
                await db.SaveChangesAsync();
            }
            await SqliteDevelopmentDatabase.InitializeAsync(provider);
            await AttendanceFormCatalogInitializer.InitializeAsync(provider);
            using var verify = provider.CreateScope();
            var verifyDb = verify.ServiceProvider.GetRequiredService<ApprovalFlowDbContext>();
            var saved = await verifyDb.Users.SingleAsync();
            if (saved.PasswordHash != "test-only-preserved-password-hash")
                throw new InvalidOperationException("SQLite restart overwrote the existing administrator.");
            if (await verifyDb.FormDefinitions.CountAsync(x => x.Code.StartsWith("ATTENDANCE-")) != 3)
                throw new InvalidOperationException("Attendance form initialization was not idempotent.");
            Console.WriteLine("PASS: SQLite first start preserves the administrator and idempotently installs attendance forms and manager workflows.");
        }
        finally
        {
            if (!name.StartsWith("ApprovalFlow_BootstrapCheck_", StringComparison.Ordinal)
                || Path.GetDirectoryName(path) != Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar))
                throw new InvalidOperationException("Bootstrap cleanup target failed validation.");
            using var cleanup = provider.CreateScope();
            await cleanup.ServiceProvider.GetRequiredService<ApprovalFlowDbContext>().Database.EnsureDeletedAsync();
            if (File.Exists(path + ".write.lock")) File.Delete(path + ".write.lock");
        }
    }
}

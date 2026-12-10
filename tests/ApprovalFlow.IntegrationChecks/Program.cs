using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using ApprovalFlow.Application.PersonnelImport;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.PersonnelImport;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Endpoints;
using ApprovalFlow.Web.Security;
using ApprovalFlow.Web.Concurrency;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.IntegrationChecks;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        if (args.Contains("--sqlite-check")) { await SqliteAcceptanceRunner.RunAsync(); return; }
        if (args.Contains("--ui-check"))
        {
            var index = Array.IndexOf(args, "--published-app");
            if (index >= 0 && index + 1 >= args.Length) throw new ArgumentException("--published-app requires a DLL path.");
            await UiAcceptanceRunner.RunAsync(index >= 0 ? args[index + 1] : null, args.Contains("--sqlite")); return;
        }
        ProductionConfigurationChecks.Run();
        await LegacyMigrationChecks.RunAsync();
        var databaseName = $"ApprovalFlow_Check_{Guid.NewGuid():N}";
        var connectionString = $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new ApprovalFlowDbContext(options);
        WebApplication? app = null;
        try
        {
            await db.Database.MigrateAsync();
            OrganizationImportMap map = new("test.pdf", true, [
                new("ROOT", "測試總部", null, []), new("DEPT", "測試部", "ROOT", ["別名部"]),
                new("AUDIT", "測試稽核", "ROOT", [], true)]);
            PersonnelSourceRow[] rows = [
                new(3, "別名部", "100001", "測試甲", "test-a@example.com", "300", "桃園"),
                new(4, "別名部", "100002", "測試乙", "test-b@example.com", "301", "台中"),
                new(24, "別名部", "99008", "待確認", "test-c@example.com", "", "")];
            var preview = PersonnelImportPlanner.Create(rows, map, [], [], [], "test.xlsx", "測試", "hash", "pdf", "map", 0, true, DateTime.UtcNow);
            var first = await new PersonnelImportService(db).ApplyAsync(preview, map, "integration-check");
            Check(first.CreatedPeople == 3 && first.CreatedOrganizations == 3, "Initial import");
            Check(await db.Users.CountAsync(x => x.EntraObjectId != null || x.IsActive) == 0, "No implicit account activation");
            var audit = await db.OrganizationUnits.SingleAsync(x => x.Code == "AUDIT");
            Check(audit.ParentId is null && audit.StructureReviewRequired, "Unconfirmed hierarchy stays unresolved");
            var root = await db.OrganizationUnits.SingleAsync(x => x.Code == "ROOT");
            var a = await db.Users.SingleAsync(x => x.EmployeeNumber == "100001");
            var b = await db.Users.SingleAsync(x => x.EmployeeNumber == "100002");
            var pending = await db.Users.SingleAsync(x => x.EmployeeNumber == "99008");
            var firstIds = await db.Users.Select(x => x.Id).OrderBy(x => x).ToArrayAsync();
            a.AssignManager(b.Id);
            root.AssignManager(b.Id);
            await db.SaveChangesAsync();
            var second = await new PersonnelImportService(db).ApplyAsync(preview, map, "integration-check");
            Check(second.CreatedPeople == 0 && second.CreatedOrganizations == 0 && second.UnchangedPeople == 3, "Repeated import");
            var repeatedIds = await db.Users.Select(x => x.Id).OrderBy(x => x).ToArrayAsync();
            Check(firstIds.SequenceEqual(repeatedIds), "Stable identities");
            Check(a.ManagerId == b.Id && root.ManagerId == b.Id, "Import preserves manual managers");

            var conflictRows = rows.Concat([new PersonnelSourceRow(50, "別名部", "100003", "衝突", a.Email, "", "")]).ToArray();
            var conflict = PersonnelImportPlanner.Create(conflictRows, map, [], [], [], "test.xlsx", "測試", "hash", "pdf", "map", 0, true, DateTime.UtcNow);
            await ExpectFailure(() => new PersonnelImportService(db).ApplyAsync(conflict, map, "integration-check"));
            Check(await db.Users.CountAsync() == 3, "Invalid source not applied");

            // Exercise transaction rollback after one new entity has already entered the change tracker.
            var colliding = new UserProfile(Guid.NewGuid().ToString(), "occupied@example.com", "既有帳號", root.Id);
            db.Users.Add(colliding);
            await db.SaveChangesAsync();
            var lateConflictRows = new[] {
                new PersonnelSourceRow(30, "別名部", "100004", "新資料", "new@example.com", "", ""),
                new PersonnelSourceRow(31, "別名部", "100005", "衝突", "occupied@example.com", "", "") };
            var lateConflict = PersonnelImportPlanner.Create(lateConflictRows, map, [], [], [], "test.xlsx", "測試", "hash", "pdf", "map", 0, true, DateTime.UtcNow);
            await ExpectFailure(() => new PersonnelImportService(db).ApplyAsync(lateConflict, map, "integration-check"));
            db.ChangeTracker.Clear();
            Check(await db.Users.CountAsync(x => x.EmployeeNumber == "100004") == 0, "Whole import rolls back on existing-account collision");

            var admin = UserProfile.CreateUnpaired("900001", "admin@example.com", "測試管理員", root.Id, null, null, false);
            admin.BootstrapLocalAdministrator();
            db.Users.Add(admin);
            await db.SaveChangesAsync();
            foreach (var profile in await db.Users.Where(x => !x.PersonnelReviewRequired).ToListAsync())
                profile.SetLocalPasswordHash("test-only-authentication");
            await db.SaveChangesAsync();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            var concurrencyRace = new RequestConcurrencyRace(options);
            var commandBarrier = new ApprovalCommandBarrier();
            var acceptanceFault = new AcceptanceFault();
            builder.Services.AddDbContext<ApprovalFlowDbContext>(o => o.UseSqlServer(connectionString).AddInterceptors(concurrencyRace, commandBarrier, acceptanceFault));
            builder.Services.AddProblemDetails();
            builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
            builder.Services.AddSingleton<ApprovalFlow.Application.Routing.ApprovalRouteResolver>();
            builder.Services.AddSingleton<ApprovalFlow.Application.Leave.BusinessHourCalculator>();
            builder.Services.AddAuthentication("TestOnly").AddScheme<AuthenticationSchemeOptions, TestOnlyAuthentication>("TestOnly", _ => { });
            builder.Services.AddScoped<IAuthorizationHandler, ProvisionedAdministratorHandler>();
            builder.Services.AddAuthorizationBuilder().AddPolicy(AuthorizationPolicies.Administrator,
                p => p.RequireRole(AuthorizationPolicies.AdministratorRole).AddRequirements(new ProvisionedAdministratorRequirement()));
            app = builder.Build();
            app.UseExceptionHandler();
            app.UseAuthentication(); app.UseAuthorization();
            app.MapOrganizationAdminEndpoints(); app.MapPersonnelAdministrationEndpoints(); app.MapCurrentUserEndpoints();
            app.MapApprovalTaskEndpoints();
            app.MapDynamicFormRequestEndpoints(); app.MapSubmitRequestEndpoints();
            app.MapLeaveRequestEndpoints(); app.MapAttendanceEndpoints(); app.MapPurchaseRequestEndpoints();
            app.MapRequestTimelineEndpoints(); app.MapUserDirectoryEndpoints();
            app.MapFormDesignerEndpoints(); app.MapWorkflowEndpoints(); app.MapMyRequestEndpoints();
            app.MapRequestLifecycleEndpoints(); app.MapEmailNotificationAdminEndpoints();
            app.MapAttachmentScanAdminEndpoints(); app.MapAuditLogAdminEndpoints();
            app.MapApprovalTimingEndpoints();
            app.MapScheduledProxyEndpoints();
            await app.StartAsync();
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var usersPath = "/api/admin/users";
            Check((await client.GetAsync(usersPath)).StatusCode == HttpStatusCode.Unauthorized, "Anonymous blocked");
            client.DefaultRequestHeaders.Add("X-Test-Role", "user");
            client.DefaultRequestHeaders.Add("X-Test-UserId", a.Id.ToString());
            Check((await client.GetAsync(usersPath)).StatusCode == HttpStatusCode.Forbidden, "Non-admin blocked");
            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
            client.DefaultRequestHeaders.Remove("X-Test-UserId"); client.DefaultRequestHeaders.Add("X-Test-UserId", admin.Id.ToString());
            var usersResponse = await client.GetAsync(usersPath);
            Check(usersResponse.IsSuccessStatusCode, "Admin list includes pending personnel");
            var users = JsonDocument.Parse(await usersResponse.Content.ReadAsStringAsync()).RootElement;
            Check(users.GetArrayLength() == 5, "All users returned");
            string Version(Guid id) => users.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == id).GetProperty("rowVersion").GetString()!;
            using var selfDeactivate = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{admin.Id}/status")
                { Content = JsonContent.Create(new { isActive = false }) };
            selfDeactivate.Headers.TryAddWithoutValidation("If-Match", $"\"{Version(admin.Id)}\"");
            Check((await client.SendAsync(selfDeactivate)).StatusCode == (HttpStatusCode)422, "Admin cannot disable current account");
            async Task<HttpResponseMessage> Manager(Guid id, Guid? managerId, string? version)
            {
                using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{id}/manager")
                    { Content = JsonContent.Create(new { managerId }) };
                if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", $"\"{version}\"");
                return await client.SendAsync(request);
            }
            Check((int)(await Manager(a.Id, b.Id, null)).StatusCode == 428, "Missing version rejected");
            Check((await Manager(a.Id, a.Id, Version(a.Id))).StatusCode == (HttpStatusCode)422, "Self manager rejected");
            Check((await Manager(b.Id, a.Id, Version(b.Id))).StatusCode == (HttpStatusCode)422, "Manager cycle rejected");
            Check((await Manager(a.Id, pending.Id, Version(a.Id))).StatusCode == (HttpStatusCode)422, "Unconfirmed manager rejected");
            Check((await Manager(a.Id, null, Version(a.Id))).IsSuccessStatusCode, "Clear manager");
            Check((await Manager(a.Id, b.Id, Version(a.Id))).StatusCode == HttpStatusCode.Conflict, "Stale version rejected");
            var unitsResponse = await client.GetFromJsonAsync<JsonElement>("/api/admin/organization-units");
            var rootVersion = unitsResponse.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == root.Id).GetProperty("rowVersion").GetString();
            using var unitRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/organization-units/{root.Id}/manager") { Content = JsonContent.Create(new { managerId = a.Id }) };
            unitRequest.Headers.TryAddWithoutValidation("If-Match", $"\"{rootVersion}\"");
            Check((await client.SendAsync(unitRequest)).IsSuccessStatusCode, "Department manager can be unpaired confirmed staff");

            users = await client.GetFromJsonAsync<JsonElement>(usersPath);
            var realObjectId = Guid.NewGuid().ToString();
            using var bindRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/users/{b.Id}/identity")
                { Content = JsonContent.Create(new { entraObjectId = realObjectId }) };
            bindRequest.Headers.TryAddWithoutValidation("If-Match", $"\"{Version(b.Id)}\"");
            Check((await client.SendAsync(bindRequest)).IsSuccessStatusCode, "Explicit identity pairing");
            users = await client.GetFromJsonAsync<JsonElement>(usersPath);
            using var activateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{b.Id}/status")
                { Content = JsonContent.Create(new { isActive = true }) };
            activateRequest.Headers.TryAddWithoutValidation("If-Match", $"\"{Version(b.Id)}\"");
            Check((await client.SendAsync(activateRequest)).IsSuccessStatusCode, "Paired identity can be activated explicitly");
            users = await client.GetFromJsonAsync<JsonElement>(usersPath);
            using var unpairedActivation = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{a.Id}/status")
                { Content = JsonContent.Create(new { isActive = true }) };
            unpairedActivation.Headers.TryAddWithoutValidation("If-Match", $"\"{Version(a.Id)}\"");
            Check((await client.SendAsync(unpairedActivation)).IsSuccessStatusCode, "Confirmed employee can be activated for local login");
            using var pendingBind = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/users/{pending.Id}/identity")
                { Content = JsonContent.Create(new { entraObjectId = Guid.NewGuid().ToString() }) };
            pendingBind.Headers.TryAddWithoutValidation("If-Match", $"\"{Version(pending.Id)}\"");
            Check((await client.SendAsync(pendingBind)).StatusCode == HttpStatusCode.Conflict, "Unconfirmed employee cannot be paired");

            var pairedBefore = await db.Users.AsNoTracking().SingleAsync(x => x.Id == b.Id);
            db.ChangeTracker.Clear();
            await new PersonnelImportService(db).ApplyAsync(preview, map, "integration-check");
            db.ChangeTracker.Clear();
            var pairedAfter = await db.Users.AsNoTracking().SingleAsync(x => x.Id == b.Id);
            Check(pairedAfter.EntraObjectId == realObjectId && pairedAfter.IsActive && pairedBefore.Id == pairedAfter.Id,
                "Reimport preserves explicit identity and activation");

            var now = DateTime.UtcNow;
            var request = new FormRequest("CHECK-DELEGATE-001", RequestType.Leave, a.Id, root.Id, now);
            request.Submit(now);
            var workflowDefinition = new WorkflowDefinition("CHECK-DELEGATE", "轉簽驗證", "Leave", null, false, false, now);
            var workflowVersion = new WorkflowVersion(workflowDefinition.Id, 1, now);
            var workflow = new WorkflowInstance(request.Id, workflowDefinition.Id, workflowVersion.Id, "測試流程", 1, now);
            var task = new ApprovalTask(workflow.Id, b.Id, 1, now);
            db.FormRequests.Add(request);
            db.WorkflowDefinitions.Add(workflowDefinition);
            db.WorkflowVersions.Add(workflowVersion);
            db.WorkflowInstances.Add(workflow);
            db.ApprovalTasks.Add(task);
            await db.SaveChangesAsync();

            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "user");
            client.DefaultRequestHeaders.Remove("X-Test-UserId"); client.DefaultRequestHeaders.Add("X-Test-UserId", b.Id.ToString());
            var taskVersion = Convert.ToBase64String(task.RowVersion);
            async Task<HttpResponseMessage> DelegateTo(Guid targetId, string key)
            {
                using var delegateRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/tasks/{task.Id}/delegate")
                    { Content = JsonContent.Create(new { delegateUserId = targetId, comment = "測試" }) };
                delegateRequest.Headers.TryAddWithoutValidation("If-Match", $"\"{taskVersion}\"");
                delegateRequest.Headers.TryAddWithoutValidation("Idempotency-Key", key);
                return await client.SendAsync(delegateRequest);
            }
            Check((int)(await DelegateTo(a.Id, "delegate-applicant")).StatusCode == 422, "Applicant cannot receive delegated task");
            Check((int)(await DelegateTo(b.Id, "delegate-self")).StatusCode == 422, "Current assignee cannot receive delegated task");
            Check((int)(await DelegateTo(pending.Id, "delegate-unconfirmed")).StatusCode == 422, "Unconfirmed employee cannot receive delegated task");
            db.ChangeTracker.Clear();
            Check((await db.ApprovalTasks.SingleAsync(x => x.Id == task.Id)).Status == ApprovalTaskStatus.Pending,
                "Rejected delegation leaves task unchanged");
            Check(!await db.ApprovalActions.AnyAsync(x => x.ApprovalTaskId == task.Id),
                "Rejected delegation creates no action");

            await DynamicFormChecks.RunAsync(client, db, admin.Id, concurrencyRace);
            await IdempotencyChecks.RunAsync(client, db, commandBarrier, a.Id, b.Id, admin.Id, root.Id);
            await AuthorizationChecks.RunAsync(client, db, a.Id, b.Id, admin.Id, root.Id);
            await LocalSessionChecks.RunAsync(options, root.Id);
            await AcceptanceChecks.RunAsync(client.BaseAddress!, db, admin.Id, root.Id, acceptanceFault);

            // A role claim alone is insufficient; the profile must be provisioned as an administrator.
            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "admin");
            client.DefaultRequestHeaders.Remove("X-Test-UserId"); client.DefaultRequestHeaders.Add("X-Test-UserId", Guid.NewGuid().ToString());
            Check((await client.GetAsync(usersPath)).StatusCode == HttpStatusCode.Forbidden, "Unprovisioned admin role blocked");
            await using var verify = new ApprovalFlowDbContext(options);
            Check(await verify.AuditLogs.AnyAsync(x => x.EventType == "OrganizationUnit.ManagerChanged"), "Management audit saved");
            Console.WriteLine("PASS: SQL Server migration/import/repeat/rollback; HTTP authorization, versions, manager cycles, delegation eligibility, dynamic forms, concurrent rollback, command receipts, three-form authorization/state matrix, pending route/delegate rejection, real-cookie password-reset/setup/reactivation revocation and audit.");
        }
        finally
        {
            if (app is not null) { await app.StopAsync(); await app.DisposeAsync(); }
            if (!databaseName.StartsWith("ApprovalFlow_Check_", StringComparison.Ordinal) || databaseName.Length != 51)
                throw new InvalidOperationException("Test cleanup target failed validation.");
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static void Check(bool passed, string name)
    { if (!passed) throw new InvalidOperationException($"FAIL: {name}"); }
    private static async Task ExpectFailure(Func<Task<PersonnelImportResult>> action)
    {
        try { await action(); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Expected import rejection.");
    }
}

// Only this standalone check host registers this handler; production identity comes from local account cookies.
internal sealed class TestOnlyAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Role", out var role))
            return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Request.Headers["X-Test-UserId"].ToString()) };
        if (role == "admin") claims.Add(new Claim(ClaimTypes.Role, AuthorizationPolicies.AdministratorRole));
        if (role == "hr") claims.Add(new Claim(ClaimTypes.Role, AuthorizationPolicies.HumanResourcesRole));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name)));
    }
}

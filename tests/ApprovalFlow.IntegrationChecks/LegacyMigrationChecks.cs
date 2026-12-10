using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ApprovalFlow.IntegrationChecks;

internal static class LegacyMigrationChecks
{
    public static async Task RunAsync()
    {
        var name = $"ApprovalFlow_MigrationCheck_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(
            $"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
        await using var db = new ApprovalFlowDbContext(options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261021130642_AccountAuthenticationVersion");
            var form = Guid.NewGuid(); var first = Guid.NewGuid(); var second = Guid.NewGuid();
            // Seed the old schema directly: current entity mappings intentionally use the new schema.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO FormDefinitions (Id, Code, Name, Description, IsActive, CreatedAtUtc, UpdatedAtUtc)
                VALUES ({form}, N'LEGACY-AC', N'舊表單名稱', N'舊表單說明', 1, SYSUTCDATETIME(), SYSUTCDATETIME());
                INSERT INTO FormVersions (Id, FormDefinitionId, VersionNumber, Status, CreatedAtUtc, PublishedAtUtc)
                VALUES ({first}, {form}, 1, N'Retired', SYSUTCDATETIME(), SYSUTCDATETIME()),
                       ({second}, {form}, 2, N'Published', SYSUTCDATETIME(), SYSUTCDATETIME());
                INSERT INTO FormWorkflowBindings (Id, FormDefinitionId, WorkflowDefinitionId, IsDefault, IsSelectable)
                SELECT NEWID(), {form}, Id, 1, 1 FROM WorkflowDefinitions WHERE Code = N'LEAVE-STANDARD';
                """);
            var bindingCount = await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM FormWorkflowBindings WHERE FormDefinitionId = {form}").SingleAsync();
            if (bindingCount != 1) throw new InvalidOperationException("Legacy fixture missing default workflow.");
            await migrator.MigrateAsync("20261022143928_RequestDraftDeletionAndWithdrawal");
            var organization = new ApprovalFlow.Domain.Entities.OrganizationUnit("LEGACY-TIME", "Migration fixture");
            var person = new ApprovalFlow.Domain.Entities.UserProfile("legacy-timing", "migration@example.com", "Migration fixture", organization.Id);
            var request = new ApprovalFlow.Domain.Entities.FormRequest("LEGACY-TIMING", ApprovalFlow.Domain.Enums.RequestType.Leave,
                person.Id, organization.Id, DateTime.UtcNow);
            db.AddRange(organization, person, request);
            await db.SaveChangesAsync();
            var instance = Guid.NewGuid(); var active = Guid.NewGuid(); var waiting = Guid.NewGuid();
            var originalDue = new DateTime(2026, 10, 27, 8, 0, 0, DateTimeKind.Utc);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO WorkflowInstances (Id, RequestId, DefinitionVersion, Status, CreatedAtUtc, WorkflowName, CurrentRound, ApproverSnapshotCaptured)
                VALUES ({instance}, {request.Id}, 1, N'InReview', SYSUTCDATETIME(), N'Legacy timing', 1, 0);
                INSERT INTO ApprovalTasks (Id, WorkflowInstanceId, AssigneeId, Sequence, Status, CreatedAtUtc, DueAtUtc, Round, StepName, RestartedForConditionChange)
                VALUES ({active}, {instance}, {person.Id}, 1, N'Pending', SYSUTCDATETIME(), {originalDue}, 1, N'First', 0),
                       ({waiting}, {instance}, {person.Id}, 2, N'Waiting', SYSUTCDATETIME(), {originalDue}, 1, N'Second', 0);
                """);
            await migrator.MigrateAsync("20261024042526_ApprovalTimingPolicies");
            var settings = await db.ApprovalTimingSettings.SingleAsync();
            settings.Update(ApprovalFlow.Domain.Scheduling.ApprovalTimingPolicy.Default with { DeadlineDays = 9, RemindersEnabled = true, ReminderIntervalHours = 36 }, DateTime.UtcNow);
            await db.SaveChangesAsync();
            var savedPolicy = settings.PolicyJson;
            db.ChangeTracker.Clear();
            await migrator.MigrateAsync();
            if ((await db.ApprovalTimingSettings.AsNoTracking().SingleAsync()).PolicyJson != savedPolicy)
                throw new InvalidOperationException("Reminder migration overwrote administrator timing settings.");
            Console.WriteLine("PASS: D07 migration preserves existing administrator timing settings.");
            var legacyTasks = await db.ApprovalTasks.AsNoTracking().Where(x => x.WorkflowInstanceId == instance).ToListAsync();
            if (legacyTasks.Single(x => x.Id == active).DueAtUtc != originalDue
                || legacyTasks.Single(x => x.Id == waiting).DueAtUtc is not null
                || legacyTasks.Any(x => x.ActivatedAtUtc is not null || x.ScheduledProxySettingId is not null
                    || x.ScheduledProxyOriginalUserId is not null || x.ScheduledProxyDecision is not null)
                || await db.ScheduledApprovalProxies.CountAsync() != 0
                || (await db.WorkflowInstances.AsNoTracking().SingleAsync(x => x.Id == instance)).DeadlinePolicyJson is not null
                || await db.ApprovalTimingSettings.CountAsync() != 1)
                throw new InvalidOperationException("Legacy timing migration changed active history or retained a waiting deadline.");
            Console.WriteLine("PASS: D06 migration preserves active deadlines, clears waiting deadlines and leaves unknown activation history unset.");
            var versions = await db.FormVersions.AsNoTracking().Include(x => x.WorkflowBindings)
                .Where(x => x.FormDefinitionId == form).ToListAsync();
            if (versions.Count != 2 || versions.Any(x => x.Name != "舊表單名稱" || x.Description != "舊表單說明"
                || x.WorkflowBindings.Count != 1 || string.IsNullOrWhiteSpace(x.WorkflowBindings.Single().WorkflowName)))
                throw new InvalidOperationException("Legacy metadata/binding migration failed.");
            if (!versions.Select(x => x.Id).ToHashSet().SetEquals([first, second]))
                throw new InvalidOperationException("Migration changed version identities.");
            Console.WriteLine("PASS: C01 existing-data migration preserves two version IDs and copies shared metadata/bindings to each version.");
        }
        finally
        {
            if (!name.StartsWith("ApprovalFlow_MigrationCheck_", StringComparison.Ordinal) || name.Length != 60)
                throw new InvalidOperationException("Migration cleanup target failed validation.");
            await db.Database.EnsureDeletedAsync();
        }
    }
}

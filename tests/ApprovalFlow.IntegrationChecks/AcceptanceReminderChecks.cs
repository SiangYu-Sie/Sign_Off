using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.IntegrationChecks;

internal sealed partial class AcceptanceChecks
{
    private async Task RemindersAsync()
    {
        var start = assertions;
        var applicant = await Person("AC-D07-A"); var approver = await Person("AC-D07-M");
        var successor = await Person("AC-D07-N");
        // Keep simulated scheduling times in the past so the real delivery clock can claim them.
        var now = DateTime.UtcNow.AddDays(-10);
        var definition = await db.WorkflowVersions.AsNoTracking().FirstAsync();
        ApprovalFlowDbContext Peer() => db.Database.IsSqlite()
            ? new SqliteApprovalFlowDbContext(new DbContextOptionsBuilder<SqliteApprovalFlowDbContext>().UseSqlite(db.Database.GetConnectionString()).Options)
            : new ApprovalFlowDbContext(new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(db.Database.GetConnectionString()).Options);
        async Task<int> Run(DateTime at)
        {
            await using var isolated = Peer();
            return await new ApprovalReminderScheduler(isolated).RunAsync(at);
        }
        async Task<(FormRequest request, ApprovalTask task)> Case(string suffix, bool enabled = true, bool waiting = false, bool escalation = false)
        {
            var request = new FormRequest("D07-" + suffix, RequestType.Leave, applicant.Id, departmentId, now.AddDays(-5));
            request.Submit(now.AddDays(-5));
            var instance = new WorkflowInstance(request.Id, definition.WorkflowDefinitionId, definition.Id, "Test reminders", definition.VersionNumber, now.AddDays(-5));
            instance.CaptureDeadlinePolicy((ApprovalTimingPolicy.Default with { RemindersEnabled = enabled, ReminderIntervalHours = 24, EscalationsEnabled = escalation }).ToJson());
            var task = new ApprovalTask(instance.Id, approver.Id, 1, now.AddDays(-5), now.AddHours(-1), isActive: !waiting, stepName: "<Sensitive step>");
            db.AddRange(request, instance, task); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            return (request, task);
        }
        var sample = await Case("reminder");
        await Case("disabled", enabled: false); await Case("waiting", waiting: true);
        Check(await Run(now) == 1, "D07 only overdue enabled pending stage schedules");
        var first = await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.ApprovalTaskId == sample.task.Id);
        Check(first.TemplateKey == "ApprovalOverdue" && first.RecipientUserId == approver.Id && first.ReminderSequence == 0,
            "D07 first notification targets current signer with durable identity");
        Check(first.BodyHtml.Contains("&lt;Sensitive step&gt;") && !first.BodyHtml.Contains("<Sensitive step>"), "D07 reminder encodes untrusted step name");
        Check(await Run(now.AddDays(3)) == 0, "D07 pending backlog does not accumulate reminders or missed periods");
        using var services = new ServiceCollection().BuildServiceProvider();
        using var worker = new EmailNotificationWorker(services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new GraphEmailOptions { Enabled = true }), NullLogger<EmailNotificationWorker>.Instance);
        var sender = new ReminderSender();
        async Task Deliver(Guid id)
        {
            await using var isolated = Peer();
            await worker.ProcessOneAsync(id, isolated, sender, CancellationToken.None);
        }
        await Deliver(first.Id);
        Check(sender.Sends == 1 && (await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.Id == first.Id)).Status == EmailNotificationStatus.Sent,
            "D07 existing outbox pipeline delivers through injected sender");
        Check(await Run(now.AddHours(1)) == 0, "D07 same interval never queues twice after successful delivery");
        Check(await Run(now.AddHours(25)) == 1, "D07 next interval schedules one new reminder");
        var latest = await db.EmailNotifications.AsNoTracking().Where(x => x.ApprovalTaskId == sample.task.Id).OrderByDescending(x => x.CreatedAtUtc).FirstAsync();
        sender.Fail = true; await Deliver(latest.Id);
        var failed = await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.Id == latest.Id);
        Check(failed.Status == EmailNotificationStatus.Pending && failed.AttemptCount == 1 && failed.LastError is not null,
            "D07 send failure preserves retry state without a new notification");
        await Run(now.AddHours(50));
        Check(await db.EmailNotifications.CountAsync(x => x.ApprovalTaskId == sample.task.Id) == 2, "D07 failed pending retry suppresses further scheduled reminders");
        using var admin = Client(adminId, true);
        using var user = Client(applicant.Id);
        var task = await db.ApprovalTasks.SingleAsync(x => x.Id == sample.task.Id);
        db.Add(task.Delegate(approver.Id, successor.Id, "test", "d07-delegate", now));
        var replacement = task.CreateDelegatedTask(successor.Id, now);
        db.Add(replacement); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Send(admin, HttpMethod.Post, $"/api/admin/email-notifications/{latest.Id}/retry", version: Convert.ToBase64String(failed.RowVersion), expected: 409);
        await Deliver(latest.Id);
        Check(sender.Sends == 2 && (await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.Id == latest.Id)).Status == EmailNotificationStatus.Cancelled,
            "D07 delegated task's old reminder is cancelled before sending");
        sender.Fail = false;
        Check(await Run(now) == 1, "D07 overdue replacement gets its own reminder");
        var replacementMail = await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.ApprovalTaskId == replacement.Id);
        Check(replacementMail.RecipientUserId == successor.Id, "D07 replacement reminder targets successor");
        await Send(user, HttpMethod.Post, $"/api/requests/{sample.request.Id}/withdraw", new { reason = "stop reminder" }, await RequestVersion(sample.request.Id), expected: 204);
        await Deliver(replacementMail.Id);
        Check(sender.Sends == 2 && (await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.Id == replacementMail.Id)).Status == EmailNotificationStatus.Cancelled,
            "D07 withdrawal stops unsent reminder");
        var race = await Case("race");
        var result = await Task.WhenAll(Run(now), Run(now));
        Check(result.Sum() == 1 && await db.EmailNotifications.CountAsync(x => x.ApprovalTaskId == race.task.Id) == 1,
            "D07 two schedulers serialize and queue one reminder");
        var completed = await db.ApprovalTasks.SingleAsync(x => x.Id == race.task.Id);
        completed.Approve(approver.Id, null, "d07-approve", now); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Run(now);
        Check((await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.ApprovalTaskId == race.task.Id)).Status == EmailNotificationStatus.Cancelled,
            "D07 scheduler cancels pending reminders for completed stages even when delivery is disabled");
        var manager = await Person("AC-D07-BOSS");
        var signer = await db.Users.SingleAsync(x => x.Id == approver.Id);
        signer.AssignManager(manager.Id); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var escalationCase = await Case("escalate", escalation: true);
        await Run(now);
        Check(!await db.EmailNotifications.AnyAsync(x => x.ApprovalTaskId == escalationCase.task.Id && x.TemplateKey == "ApprovalEscalated"),
            "D07 escalation waits one full interval after due time");
        await Run(now.AddHours(25));
        var escalated = await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.ApprovalTaskId == escalationCase.task.Id && x.TemplateKey == "ApprovalEscalated");
        Check(escalated.RecipientUserId == manager.Id && escalated.ReminderSequence == 0, "D07 escalation targets valid current manager");
        await Run(now.AddHours(75));
        Check(await db.EmailNotifications.CountAsync(x => x.ApprovalTaskId == escalationCase.task.Id && x.TemplateKey == "ApprovalEscalated") == 1,
            "D07 escalation is queued once per task");
        signer = await db.Users.SingleAsync(x => x.Id == approver.Id);
        signer.AssignManager(applicant.Id); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Deliver(escalated.Id);
        Check((await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.Id == escalated.Id)).Status == EmailNotificationStatus.Cancelled,
            "D07 manager change invalidates queued escalation before delivery");
        var fallback = await Case("fallback", escalation: true);
        await Run(now.AddHours(25));
        var fallbackRecipients = await db.EmailNotifications.Where(x => x.ApprovalTaskId == fallback.task.Id && x.TemplateKey == "ApprovalEscalated")
            .Select(x => x.RecipientUserId).ToListAsync();
        Check(fallbackRecipients.Contains(adminId) && !fallbackRecipients.Contains(applicant.Id) && !fallbackRecipients.Contains(approver.Id),
            "D07 applicant manager falls back to active administrators without notifying applicant or signer");
        Check(!await db.EmailNotifications.AnyAsync(x => x.ApprovalTaskId == race.task.Id && x.TemplateKey == "ApprovalEscalated"),
            "D07 escalation remains off for old snapshots");
        var claimCase = await Case("claim"); await Run(now);
        var claimMail = await db.EmailNotifications.AsNoTracking().SingleAsync(x => x.ApprovalTaskId == claimCase.task.Id);
        var blockedSender = new BlockingReminderSender();
        await using var firstWorkerDb = Peer();
        await using var secondWorkerDb = Peer();
        var sending = worker.ProcessOneAsync(claimMail.Id, firstWorkerDb, blockedSender, CancellationToken.None);
        try
        {
            await blockedSender.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            await worker.ProcessOneAsync(claimMail.Id, secondWorkerDb, blockedSender, CancellationToken.None);
            Check(blockedSender.Sends == 1, "D07 concurrent delivery workers cannot claim an unexpired lease twice");
        }
        finally { blockedSender.Release.TrySetResult(); await sending; }
        Console.WriteLine($"PASS acceptance: D07 reminder cadence, deduplication, retry, delegation, withdrawal and concurrent scheduling: {assertions - start} assertions.");
    }

    private sealed class ReminderSender : IEmailSender
    {
        public int Sends;
        public bool Fail;
        public Task SendAsync(string recipientEmail, string subject, string bodyHtml, CancellationToken cancellationToken)
        {
            Sends++;
            if (Fail) throw new IOException("Test-only sender failure");
            return Task.CompletedTask;
        }
    }

    private sealed class BlockingReminderSender : IEmailSender
    {
        public int Sends;
        public TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task SendAsync(string recipientEmail, string subject, string bodyHtml, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Sends); Entered.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
        }
    }
}

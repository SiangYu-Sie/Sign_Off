using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Notifications;

public sealed class ApprovalReminderScheduler(ApprovalFlowDbContext db)
{
    // Scheduling is separate from delivery: Email.Enabled still controls all external sends.
    public async Task<int> RunAsync(DateTime now, CancellationToken token = default)
    {
        await using var sqliteLease = await SqliteWriteLease.AcquireAsync(db, token);
        now = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        var unsent = await db.EmailNotifications.Where(x => x.ApprovalTaskId != null
            && x.Status != EmailNotificationStatus.Sent && x.Status != EmailNotificationStatus.Cancelled).ToListAsync(token);
        foreach (var notification in unsent)
            if (await ApprovalReminderGuard.IsObsoleteAsync(notification, db, now, token)) notification.CancelUnsent();
        await db.SaveChangesAsync(token);
        var ids = await db.ApprovalTasks.AsNoTracking()
            .Where(x => x.Status == ApprovalTaskStatus.Pending && x.DueAtUtc < now)
            .OrderBy(x => x.DueAtUtc).ThenBy(x => x.Id).Select(x => x.Id).ToListAsync(token);
        var count = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            // All instances serialize on the task row; status changes also update this row.
            var lockedTasks = db.Database.IsSqlite() ? db.ApprovalTasks.Where(x => x.Id == id)
                : db.ApprovalTasks.FromSqlInterpolated($"SELECT * FROM [ApprovalTasks] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}");
            var task = await lockedTasks
                .Include(x => x.WorkflowInstance).ThenInclude(x => x.Request).Include(x => x.Assignee)
                .SingleAsync(token);
            var instance = task.WorkflowInstance;
            var request = instance.Request;
            var policy = ApprovalTimingPolicy.FromJson(instance.DeadlinePolicyJson);
            if (task.Status != ApprovalTaskStatus.Pending || task.DueAtUtc is null || task.DueAtUtc >= now
                || instance.CurrentRound != task.Round || instance.Status != FormRequestStatus.InReview
                || request.Status != FormRequestStatus.InReview || request.DeletedAtUtc is not null
                || !policy.RemindersEnabled || !task.Assignee.IsActive || task.Assignee.PersonnelReviewRequired || task.Assignee.IsOffboarded)
                continue;
            var sequence = (now.Ticks - task.DueAtUtc.Value.Ticks) / TimeSpan.FromHours(policy.ReminderIntervalHours).Ticks;
            var history = await db.EmailNotifications.Where(x => x.ApprovalTaskId == id).ToListAsync(token);
            var reminders = history.Where(x => x.TemplateKey == "ApprovalOverdue").ToList();
            if (!reminders.Any(x => x.Status is EmailNotificationStatus.Pending or EmailNotificationStatus.Processing)
                && !reminders.Any(x => x.ReminderSequence >= sequence))
            {
                db.EmailNotifications.Add(EmailNotificationTemplates.Overdue(request, task, task.Assignee, sequence, now));
                count++;
            }
            if (policy.EscalationsEnabled && sequence >= 1 && !history.Any(x => x.TemplateKey == "ApprovalEscalated"))
            {
                foreach (var recipient in await ApprovalEscalationRecipients.ResolveAsync(task, db, token))
                {
                    db.EmailNotifications.Add(EmailNotificationTemplates.Overdue(request, task, recipient, 0, now, escalation: true));
                    count++;
                }
            }
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        return count;
    }
}

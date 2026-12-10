using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Notifications;

public static class ApprovalReminderGuard
{
    public static async Task<bool> IsObsoleteAsync(EmailNotification notification, ApprovalFlowDbContext db,
        DateTime now, CancellationToken token = default)
    {
        if (notification.ApprovalTaskId is null) return false;
        var task = await db.ApprovalTasks.AsNoTracking().Include(x => x.WorkflowInstance).ThenInclude(x => x.Request)
            .Include(x => x.Assignee).SingleOrDefaultAsync(x => x.Id == notification.ApprovalTaskId, token);
        if (task is null || task.Status != ApprovalTaskStatus.Pending || task.DueAtUtc is null || task.DueAtUtc >= now
            || task.Round != task.WorkflowInstance.CurrentRound || task.WorkflowInstance.Status != FormRequestStatus.InReview
            || task.WorkflowInstance.Request.Status != FormRequestStatus.InReview || task.WorkflowInstance.Request.DeletedAtUtc is not null
            || !task.Assignee.IsActive || task.Assignee.PersonnelReviewRequired || task.Assignee.IsOffboarded
            || !ApprovalTimingPolicy.FromJson(task.WorkflowInstance.DeadlinePolicyJson).RemindersEnabled)
            return true;
        var recipient = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == notification.RecipientUserId, token);
        if (recipient is null || !recipient.IsActive || recipient.PersonnelReviewRequired || recipient.IsOffboarded
            || !string.Equals(recipient.Email, notification.RecipientEmail, StringComparison.OrdinalIgnoreCase)) return true;
        if (notification.TemplateKey == "ApprovalEscalated")
            return !ApprovalTimingPolicy.FromJson(task.WorkflowInstance.DeadlinePolicyJson).EscalationsEnabled
                || !(await ApprovalEscalationRecipients.ResolveAsync(task, db, token)).Any(x => x.Id == recipient.Id);
        if (notification.TemplateKey != "ApprovalOverdue" || recipient.Id != task.AssigneeId) return true;
        return await db.EmailNotifications.AnyAsync(x => x.ApprovalTaskId == task.Id && x.TemplateKey == notification.TemplateKey
            && x.ReminderSequence > notification.ReminderSequence, token);
    }
}

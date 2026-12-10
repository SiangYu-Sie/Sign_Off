using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Notifications;

internal static class NotificationWithdrawalGuard
{
    public static async Task<bool> IsObsoleteAsync(EmailNotification notification, ApprovalFlowDbContext db, CancellationToken token)
    {
        if (notification.ApprovalTaskId is not null)
            return await ApprovalReminderGuard.IsObsoleteAsync(notification, db, DateTime.UtcNow, token);
        if (notification.RequestId is null) return false;
        var request = await db.FormRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Id == notification.RequestId).Select(x => new { x.Status, x.DeletedAtUtc }).SingleOrDefaultAsync(token);
        return request is not null && (request.DeletedAtUtc is not null
            || (request.Status == FormRequestStatus.Cancelled && notification.TemplateKey != "RequestWithdrawn"));
    }
}

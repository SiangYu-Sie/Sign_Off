using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;
using ApprovalFlow.Web.Notifications;

namespace ApprovalFlow.Web.Endpoints;

public static class EmailNotificationAdminEndpoints
{
    public static IEndpointRouteBuilder MapEmailNotificationAdminEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/email-notifications")
            .RequireAuthorization(AuthorizationPolicies.Administrator);

        group.MapGet("", async (
            string? status,
            int? page,
            int? pageSize,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            EmailNotificationStatus? parsedStatus = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<EmailNotificationStatus>(
                        status,
                        true,
                        out var value) || !Enum.IsDefined(value))
                {
                    return Results.ValidationProblem(
                        new Dictionary<string, string[]>
                        {
                            ["status"] = ["未知的 Email 通知狀態。"]
                        },
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                parsedStatus = value;
            }

            var normalizedPage = Math.Max(page ?? 1, 1);
            var normalizedPageSize = Math.Clamp(pageSize ?? 20, 1, 100);
            var query = dbContext.EmailNotifications.AsNoTracking();
            if (parsedStatus is not null)
            {
                query = query.Where(x => x.Status == parsedStatus);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var notifications = await query
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .ToListAsync(cancellationToken);
            return Results.Ok(new EmailNotificationListResponse(
                normalizedPage,
                normalizedPageSize,
                totalCount,
                notifications.Select(Map).ToList()));
        });

        group.MapPost("/{id:guid}/retry", async (
            Guid id,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var notification = await dbContext.EmailNotifications
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (notification is null)
            {
                return Results.NotFound();
            }

            var concurrency = ValidateIfMatch(request, notification);
            if (concurrency is not null)
            {
                return concurrency;
            }

            if (notification.Status is not (
                EmailNotificationStatus.Failed
                or EmailNotificationStatus.Pending))
            {
                return Results.Conflict(new
                {
                    message = "只有失敗或等待中的通知可以重新排程。"
                });
            }

            var previousStatus = notification.Status.ToString();
            if (await NotificationWithdrawalGuard.IsObsoleteAsync(notification, dbContext, cancellationToken))
                return Results.Conflict(new { message = "案件或關卡狀態、通知對象已變更，不能重新排程失效通知。" });
            var previousAttemptCount = notification.AttemptCount;
            var now = DateTime.UtcNow;
            notification.Retry(now);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "EmailNotification.Retried",
                nameof(EmailNotification),
                notification.Id.ToString(),
                new
                {
                    notification.RequestId,
                    previousStatus,
                    previousAttemptCount
                },
                now,
                cancellationToken);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ConcurrencyResponses.Conflict();
            }

            return Results.Ok(Map(notification));
        });

        return endpoints;
    }

    private static IResult? ValidateIfMatch(
        HttpRequest request,
        EmailNotification notification)
        => ConcurrencyResponses.ValidateVersion(request, notification.RowVersion);

    private static EmailNotificationResponse Map(
        EmailNotification notification) =>
        new(
            notification.Id,
            notification.RequestId,
            notification.RecipientEmail,
            notification.TemplateKey,
            notification.Subject,
            notification.Status.ToString(),
            notification.AttemptCount,
            notification.NextAttemptAtUtc,
            notification.CreatedAtUtc,
            notification.SentAtUtc,
            notification.LastError,
            Convert.ToBase64String(notification.RowVersion));
}

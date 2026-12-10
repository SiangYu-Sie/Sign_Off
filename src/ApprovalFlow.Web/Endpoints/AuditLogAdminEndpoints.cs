using ApprovalFlow.Contracts;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class AuditLogAdminEndpoints
{
    public static IEndpointRouteBuilder MapAuditLogAdminEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/admin/audit-logs", async (
            string? eventType,
            string? entityType,
            string? entityId,
            Guid? actorId,
            DateTime? fromUtc,
            DateTime? toUtc,
            int? page,
            int? pageSize,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (fromUtc is not null
                && toUtc is not null
                && fromUtc > toUtc)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["fromUtc"] = ["開始時間不可晚於結束時間。"]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var normalizedPage = Math.Max(page ?? 1, 1);
            var normalizedPageSize = Math.Clamp(pageSize ?? 20, 1, 100);
            var query = dbContext.AuditLogs.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(eventType))
            {
                var value = eventType.Trim();
                query = query.Where(x => x.EventType == value);
            }

            if (!string.IsNullOrWhiteSpace(entityType))
            {
                var value = entityType.Trim();
                query = query.Where(x => x.EntityType == value);
            }

            if (!string.IsNullOrWhiteSpace(entityId))
            {
                var value = entityId.Trim();
                query = query.Where(x => x.EntityId == value);
            }

            if (actorId is not null)
            {
                query = query.Where(x => x.ActorId == actorId);
            }

            if (fromUtc is not null)
            {
                query = query.Where(x => x.CreatedAtUtc >= fromUtc);
            }

            if (toUtc is not null)
            {
                query = query.Where(x => x.CreatedAtUtc <= toUtc);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var logs = await query
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .Select(x => new AuditLogResponse(
                    x.Id,
                    x.ActorId,
                    dbContext.Users
                        .Where(user => user.Id == x.ActorId)
                        .Select(user => user.DisplayName)
                        .FirstOrDefault(),
                    x.EventType,
                    x.EntityType,
                    x.EntityId,
                    x.PayloadJson,
                    x.IpAddress,
                    x.CreatedAtUtc))
                .ToListAsync(cancellationToken);

            return Results.Ok(new AuditLogListResponse(
                normalizedPage,
                normalizedPageSize,
                totalCount,
                logs));
        }).RequireAuthorization(AuthorizationPolicies.Administrator);

        return endpoints;
    }
}

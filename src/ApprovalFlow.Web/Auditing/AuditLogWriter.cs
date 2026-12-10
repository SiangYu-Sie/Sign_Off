using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Auditing;

internal static class AuditLogWriter
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public static async Task AddAsync(
        ApprovalFlowDbContext dbContext,
        HttpContext httpContext,
        string eventType,
        string entityType,
        string entityId,
        object? payload,
        DateTime occurredAtUtc,
        CancellationToken cancellationToken)
    {
        var actorId = httpContext.User.GetUserProfileId();

        var payloadJson = payload is null
            ? "{}"
            : JsonSerializer.Serialize(payload, JsonOptions);
        dbContext.AuditLogs.Add(new AuditLog(
            actorId,
            eventType,
            entityType,
            entityId,
            payloadJson,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            occurredAtUtc));
    }
}

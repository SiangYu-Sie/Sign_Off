using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class AttachmentScanAdminEndpoints
{
    public static IEndpointRouteBuilder MapAttachmentScanAdminEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/attachment-scans")
            .RequireAuthorization(AuthorizationPolicies.Administrator);

        group.MapGet("", async (
            string? status,
            int? page,
            int? pageSize,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            AttachmentScanStatus? parsedStatus = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<AttachmentScanStatus>(
                        status,
                        true,
                        out var value) || !Enum.IsDefined(value))
                {
                    return Results.ValidationProblem(
                        new Dictionary<string, string[]>
                        {
                            ["status"] = ["未知的附件掃描狀態。"]
                        },
                        statusCode: StatusCodes.Status422UnprocessableEntity);
                }

                parsedStatus = value;
            }

            var normalizedPage = Math.Max(page ?? 1, 1);
            var normalizedPageSize = Math.Clamp(pageSize ?? 20, 1, 100);
            var query = dbContext.Attachments.AsNoTracking();
            if (parsedStatus is not null)
            {
                query = query.Where(x => x.ScanStatus == parsedStatus);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var attachments = await query
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .ToListAsync(cancellationToken);
            return Results.Ok(new AttachmentScanListResponse(
                normalizedPage,
                normalizedPageSize,
                totalCount,
                attachments.Select(Map).ToList()));
        });

        group.MapPost("/{id:guid}/rescan", async (
            Guid id,
            HttpRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var attachment = await dbContext.Attachments.SingleOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);
            if (attachment is null)
            {
                return Results.NotFound();
            }

            var concurrency = ValidateIfMatch(request, attachment);
            if (concurrency is not null)
            {
                return concurrency;
            }

            if (attachment.ScanStatus is AttachmentScanStatus.Clean
                or AttachmentScanStatus.Scanning)
            {
                return Results.Conflict(new
                {
                    message = "乾淨或正在掃描的附件不可重新排程。"
                });
            }

            var previousStatus = attachment.ScanStatus.ToString();
            var previousAttemptCount = attachment.ScanAttemptCount;
            var now = DateTime.UtcNow;
            attachment.RetryScan(now);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "Attachment.RescanScheduled",
                nameof(Attachment),
                attachment.Id.ToString(),
                new
                {
                    attachment.RequestId,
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

            return Results.Ok(Map(attachment));
        });

        return endpoints;
    }

    private static IResult? ValidateIfMatch(
        HttpRequest request,
        Attachment attachment)
        => ConcurrencyResponses.ValidateVersion(request, attachment.RowVersion);

    private static AttachmentScanResponse Map(Attachment attachment) =>
        new(
            attachment.Id,
            attachment.RequestId,
            attachment.FileName,
            attachment.ContentType,
            attachment.Size,
            attachment.Sha256,
            attachment.ScanStatus.ToString(),
            attachment.ScanAttemptCount,
            attachment.NextScanAtUtc,
            attachment.ScannedAtUtc,
            attachment.ScanDetail,
            attachment.CreatedAtUtc,
            Convert.ToBase64String(attachment.RowVersion));
}

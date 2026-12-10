using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Application.Attachments;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class AttachmentEndpoints
{
    private static readonly IReadOnlyDictionary<string, string> AllowedContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png"
        };

    public static IEndpointRouteBuilder MapAttachmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/requests").RequireAuthorization();

        group.MapPost("/{id:guid}/attachments", async (
            Guid id,
            HttpRequest httpRequest,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            IAttachmentStorage storage,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return AccountNotProvisioned();
            }

            var request = await dbContext.FormRequests
                .Include(x => x.Attachments)
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (request is null)
            {
                return Results.NotFound();
            }

            if (request.ApplicantId != user.Id)
            {
                return Results.Forbid();
            }

            if (!request.IsEditable)
            {
                return Results.Conflict(new { message = "只有草稿或退回案件可以新增附件。" });
            }

            var concurrency = FormRequestEndpointHelpers.ValidateIfMatch(httpRequest, request);
            if (concurrency is not null)
            {
                return concurrency;
            }

            var maxFiles = configuration.GetValue("Attachments:MaxFilesPerRequest", 10);
            if (request.Attachments.Count >= maxFiles)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "file",
                    $"每張表單最多可上傳 {maxFiles} 個附件。");
            }

            if (!httpRequest.HasFormContentType)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "file",
                    "請使用 multipart/form-data 上傳附件。");
            }

            var form = await httpRequest.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
            {
                return FormRequestEndpointHelpers.ValidationProblem("file", "請選擇要上傳的檔案。");
            }

            var maxSize = configuration.GetValue("Attachments:MaxFileSizeBytes", 10_485_760L);
            if (file.Length > maxSize)
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "file",
                    $"附件不可超過 {maxSize / 1024 / 1024} MB。");
            }

            var extension = Path.GetExtension(file.FileName);
            if (!AllowedContentTypes.TryGetValue(extension, out var expectedContentType))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "file",
                    "只允許 PDF、JPG、JPEG 與 PNG 檔案。");
            }

            if (!string.Equals(file.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "file",
                    "檔案副檔名與 Content-Type 不一致。");
            }

            await using var content = file.OpenReadStream();
            var stored = await storage.SaveAsync(content, file.FileName, cancellationToken);
            var attachment = new Attachment(
                request.Id,
                Path.GetFileName(file.FileName),
                expectedContentType,
                stored.Size,
                stored.StorageKey,
                stored.Sha256,
                DateTime.UtcNow);

            try
            {
                dbContext.Attachments.Add(attachment);
                request.Touch(DateTime.UtcNow);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                await storage.DeleteAsync(stored.StorageKey, cancellationToken);
                throw;
            }

            return Results.Created(
                $"/api/requests/{request.Id}/attachments/{attachment.Id}",
                FormRequestEndpointHelpers.MapAttachment(attachment));
        });

        group.MapGet("/{requestId:guid}/attachments/{attachmentId:guid}", async (
            Guid requestId,
            Guid attachmentId,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            IAttachmentStorage storage,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return AccountNotProvisioned();
            }

            var attachment = await dbContext.Attachments
                .AsNoTracking()
                .Include(x => x.Request)
                .SingleOrDefaultAsync(
                    x => x.Id == attachmentId && x.RequestId == requestId,
                    cancellationToken);
            if (attachment is null)
            {
                return Results.NotFound();
            }

            if (!await FormRequestEndpointHelpers.CanReadAsync(
                    attachment.Request,
                    user,
                    httpContext,
                    dbContext,
                    cancellationToken))
            {
                return Results.Forbid();
            }

            if (attachment.ScanStatus != AttachmentScanStatus.Clean)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status423Locked,
                    title: "附件尚未通過安全掃描",
                    detail: "附件必須確認安全後才可下載。");
            }

            var stream = await storage.OpenReadAsync(attachment.StorageKey, cancellationToken);
            return stream is null
                ? Results.Problem(
                    statusCode: StatusCodes.Status410Gone,
                    title: "附件檔案不存在")
                : Results.File(stream, attachment.ContentType, attachment.FileName);
        });

        group.MapDelete("/{requestId:guid}/attachments/{attachmentId:guid}", async (
            Guid requestId,
            Guid attachmentId,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            IAttachmentStorage storage,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (user is null)
            {
                return AccountNotProvisioned();
            }

            var attachment = await dbContext.Attachments
                .Include(x => x.Request)
                .SingleOrDefaultAsync(
                    x => x.Id == attachmentId && x.RequestId == requestId,
                    cancellationToken);
            if (attachment is null)
            {
                return Results.NotFound();
            }

            if (attachment.Request.ApplicantId != user.Id)
            {
                return Results.Forbid();
            }

            if (!attachment.Request.IsEditable)
            {
                return Results.Conflict(new { message = "只有草稿或退回案件可以刪除附件。" });
            }

            if (attachment.ScanStatus == AttachmentScanStatus.Scanning)
            {
                return Results.Conflict(new
                {
                    message = "附件正在安全掃描，請稍後再刪除。"
                });
            }

            var concurrency = FormRequestEndpointHelpers.ValidateIfMatch(
                httpContext.Request,
                attachment.Request);
            if (concurrency is not null)
            {
                return concurrency;
            }

            dbContext.Attachments.Remove(attachment);
            attachment.Request.Touch(DateTime.UtcNow);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ConcurrencyResponses.Conflict();
            }

            await storage.DeleteAsync(attachment.StorageKey, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未開通或已停用");
}

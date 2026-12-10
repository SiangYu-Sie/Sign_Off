using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class PurchaseRequestEndpoints
{
    public static IEndpointRouteBuilder MapPurchaseRequestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/purchase-requests").RequireAuthorization();

        group.MapPost("/", async (
            SavePurchaseDraftRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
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

            var request = new FormRequest(
                FormRequestEndpointHelpers.GenerateRequestNumber("PUR"),
                RequestType.Purchase,
                user.Id,
                user.OrganizationUnitId,
                DateTime.UtcNow);
            var purchase = new PurchaseRequest(request.Id);
            var validation = ApplyDraft(body, purchase, dbContext);
            if (validation is not null)
            {
                return validation;
            }
            var workflowValidation =
                await FormRequestEndpointHelpers.ValidateWorkflowSelectionAsync(
                    body.WorkflowDefinitionId,
                    RequestType.Purchase.ToString(),
                    dbContext,
                    cancellationToken);
            if (workflowValidation is not null)
            {
                return workflowValidation;
            }
            request.SelectWorkflow(body.WorkflowDefinitionId);

            dbContext.FormRequests.Add(request);
            dbContext.PurchaseRequests.Add(purchase);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Created(
                $"/api/purchase-requests/{request.Id}",
                Map(request, purchase, []));
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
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
                .AsNoTracking()
                .Include(x => x.PurchaseRequest).ThenInclude(x => x!.Items)
                .Include(x => x.Attachments)
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Purchase,
                    cancellationToken);
            if (request?.PurchaseRequest is null)
            {
                return Results.NotFound();
            }

            if (!await FormRequestEndpointHelpers.CanReadAsync(
                    request,
                    user,
                    httpContext,
                    dbContext,
                    cancellationToken))
            {
                return Results.Forbid();
            }

            return Results.Ok(Map(request, request.PurchaseRequest, request.Attachments));
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            SavePurchaseDraftRequest body,
            HttpRequest httpRequest,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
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
                .Include(x => x.PurchaseRequest).ThenInclude(x => x!.Items)
                .Include(x => x.Attachments)
                .SingleOrDefaultAsync(
                    x => x.Id == id && x.RequestType == RequestType.Purchase,
                    cancellationToken);
            if (request?.PurchaseRequest is null)
            {
                return Results.NotFound();
            }

            if (request.ApplicantId != user.Id)
            {
                return Results.Forbid();
            }

            if (!request.IsEditable)
            {
                return Results.Conflict(new { message = "只有草稿或退回案件可以修改。" });
            }

            var concurrency = FormRequestEndpointHelpers.ValidateIfMatch(httpRequest, request);
            if (concurrency is not null)
            {
                return concurrency;
            }

            var validation = ApplyDraft(body, request.PurchaseRequest, dbContext);
            if (validation is not null)
            {
                return validation;
            }
            var workflowValidation =
                await FormRequestEndpointHelpers.ValidateWorkflowSelectionAsync(
                    body.WorkflowDefinitionId,
                    RequestType.Purchase.ToString(),
                    dbContext,
                    cancellationToken);
            if (workflowValidation is not null)
            {
                return workflowValidation;
            }

            request.SelectWorkflow(body.WorkflowDefinitionId);
            request.Touch(DateTime.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Ok(Map(request, request.PurchaseRequest, request.Attachments));
        });

        return endpoints;
    }

    private static IResult? ApplyDraft(
        SavePurchaseDraftRequest body,
        PurchaseRequest purchase,
        ApprovalFlowDbContext dbContext)
    {
        purchase.Update(body.Purpose, body.RequiredDate, body.VendorName);

        if (body.Items is null)
        {
            return null;
        }

        dbContext.PurchaseItems.RemoveRange(purchase.Items);
        purchase.Items.Clear();

        var lineNo = 1;
        foreach (var item in body.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Name)
                || string.IsNullOrWhiteSpace(item.Specification)
                || string.IsNullOrWhiteSpace(item.Unit))
            {
                return FormRequestEndpointHelpers.ValidationProblem(
                    "items",
                    "每筆明細的品名、規格與單位皆為必填。");
            }

            try
            {
                purchase.Items.Add(new PurchaseItem(
                    purchase.FormRequestId,
                    lineNo++,
                    item.Name,
                    item.Specification,
                    item.Quantity,
                    item.Unit,
                    item.UnitPrice));
            }
            catch (DomainException exception)
            {
                return FormRequestEndpointHelpers.ValidationProblem("items", exception.Message);
            }
        }

        purchase.RecalculateTotal();
        return null;
    }

    private static PurchaseRequestResponse Map(
        FormRequest request,
        PurchaseRequest purchase,
        IEnumerable<Attachment> attachments) =>
        new(
            request.Id,
            request.RequestNo,
            request.Status.ToString(),
            request.CurrentVersion,
            purchase.Purpose,
            purchase.RequiredDate,
            purchase.VendorName,
            purchase.TotalAmount,
            request.SelectedWorkflowDefinitionId,
            purchase.Items
                .OrderBy(x => x.LineNo)
                .Select(x => new PurchaseItemResponse(
                    x.Id,
                    x.LineNo,
                    x.Name,
                    x.Specification,
                    x.Quantity,
                    x.Unit,
                    x.UnitPrice,
                    x.LineTotal))
                .ToList(),
            attachments.Select(FormRequestEndpointHelpers.MapAttachment).ToList(),
            FormRequestEndpointHelpers.EncodeRowVersion(request));

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未開通或已停用");
}

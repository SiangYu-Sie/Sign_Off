using System.Globalization;
using System.Text;
using ApprovalFlow.Application.Exports;
using ApprovalFlow.Application.Requests;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class MyRequestEndpoints
{
    private const int MaximumExportRows = 10_000;

    public static IEndpointRouteBuilder MapMyRequestEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/requests/mine", async (
            string? requestType,
            string? status,
            DateTimeOffset? createdFrom,
            DateTimeOffset? createdTo,
            string? keyword,
            int? page,
            int? pageSize,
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

            var filterResult = CreateFilter(
                requestType,
                status,
                createdFrom,
                createdTo,
                keyword,
                page,
                pageSize);
            if (filterResult.Error is not null)
            {
                return filterResult.Error;
            }

            var filter = filterResult.Query!;
            var query = ApplyFilters(
                dbContext.FormRequests
                    .AsNoTracking()
                    .Where(x => x.ApplicantId == user.Id),
                filter);
            var totalCount = await query.CountAsync(cancellationToken);
            var rows = await Project(query
                .OrderByDescending(x => x.UpdatedAtUtc)
                .ThenByDescending(x => x.Id)
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize))
                .ToListAsync(cancellationToken);

            return Results.Ok(new MyRequestListResponse(
                filter.Page,
                filter.PageSize,
                totalCount,
                rows.Select(Map).ToList()));
        }).RequireAuthorization();

        endpoints.MapGet("/api/requests/mine/export", async (
            string? requestType,
            string? status,
            DateTimeOffset? createdFrom,
            DateTimeOffset? createdTo,
            string? keyword,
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

            var filterResult = CreateFilter(
                requestType,
                status,
                createdFrom,
                createdTo,
                keyword,
                page: 1,
                pageSize: MaximumExportRows);
            if (filterResult.Error is not null)
            {
                return filterResult.Error;
            }

            var query = ApplyFilters(
                dbContext.FormRequests
                    .AsNoTracking()
                    .Where(x => x.ApplicantId == user.Id),
                filterResult.Query!);
            var totalCount = await query.CountAsync(cancellationToken);
            if (totalCount > MaximumExportRows)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status413PayloadTooLarge,
                    title: "匯出筆數超過上限",
                    detail: $"單次最多匯出 {MaximumExportRows:N0} 筆，請縮小篩選範圍。");
            }

            var rows = await Project(query
                .OrderByDescending(x => x.UpdatedAtUtc)
                .ThenByDescending(x => x.Id))
                .ToListAsync(cancellationToken);
            var csvRows = new List<IReadOnlyList<string?>>(rows.Count + 1)
            {
                new[]
                {
                    "申請單號",
                    "表單類型",
                    "狀態",
                    "版本",
                    "部門",
                    "內容摘要",
                    "請購總金額",
                    "建立時間（UTC）",
                    "更新時間（UTC）",
                    "送出時間（UTC）"
                }
            };
            csvRows.AddRange(rows.Select(ToCsvRow));

            var content = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(
                    CsvExportFormatter.Format(csvRows)))
                .ToArray();
            var fileName =
                $"approval-requests-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
            return Results.File(
                content,
                "text/csv; charset=utf-8",
                fileName);
        }).RequireAuthorization();

        return endpoints;
    }

    private static IQueryable<FormRequest> ApplyFilters(
        IQueryable<FormRequest> query,
        MyRequestQuery filter)
    {
        if (filter.RequestType is not null)
        {
            query = query.Where(x =>
                x.RequestType == filter.RequestType);
        }

        if (filter.Status is not null)
        {
            query = query.Where(x => x.Status == filter.Status);
        }

        if (filter.CreatedFromUtc is not null)
        {
            query = query.Where(x =>
                x.CreatedAtUtc >= filter.CreatedFromUtc);
        }

        if (filter.CreatedToUtc is not null)
        {
            query = query.Where(x =>
                x.CreatedAtUtc <= filter.CreatedToUtc);
        }

        if (filter.Keyword is not null)
        {
            var value = filter.Keyword;
            query = query.Where(x =>
                x.RequestNo.Contains(value)
                || (x.LeaveRequest != null
                    && x.LeaveRequest.Reason != null
                    && x.LeaveRequest.Reason.Contains(value))
                || (x.PurchaseRequest != null
                    && x.PurchaseRequest.Purpose != null
                    && x.PurchaseRequest.Purpose.Contains(value))
                || (x.PurchaseRequest != null
                    && x.PurchaseRequest.VendorName != null
                    && x.PurchaseRequest.VendorName.Contains(value))
                || (x.FormVersion != null
                    && x.FormVersion.Name.Contains(value))
                || (x.DynamicFormData != null
                    && x.DynamicFormData.ValuesJson.Contains(value)));
        }

        return query;
    }

    private static IQueryable<MyRequestRow> Project(
        IQueryable<FormRequest> query) =>
        query.Select(x => new MyRequestRow(
            x.Id,
            x.RequestNo,
            x.RequestType,
            x.Status,
            x.CurrentVersion,
            x.DepartmentId,
            x.Department.Name,
            x.RequestType == RequestType.Leave
                ? x.LeaveRequest!.Reason
                : x.RequestType == RequestType.Purchase
                    ? x.PurchaseRequest!.Purpose
                    : x.FormVersion!.Name,
            x.PurchaseRequest == null
                ? null
                : (decimal?)x.PurchaseRequest.TotalAmount,
            x.CreatedAtUtc,
            x.UpdatedAtUtc,
            x.SubmittedAtUtc,
            x.RowVersion));

    private static MyRequestSummaryResponse Map(MyRequestRow row) =>
        new(
            row.Id,
            row.RequestNo,
            row.RequestType.ToString(),
            row.Status.ToString(),
            row.CurrentVersion,
            row.DepartmentId,
            row.DepartmentName,
            row.Description,
            row.TotalAmount,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            row.SubmittedAtUtc,
            Convert.ToBase64String(row.RowVersion));

    private static IReadOnlyList<string?> ToCsvRow(MyRequestRow row) =>
        new string?[]
        {
            row.RequestNo,
            Display(row.RequestType),
            Display(row.Status),
            row.CurrentVersion.ToString(CultureInfo.InvariantCulture),
            row.DepartmentName,
            row.Description,
            row.TotalAmount?.ToString("0.00", CultureInfo.InvariantCulture),
            FormatUtc(row.CreatedAtUtc),
            FormatUtc(row.UpdatedAtUtc),
            row.SubmittedAtUtc is null
                ? null
                : FormatUtc(row.SubmittedAtUtc.Value)
        };

    private static string Display(RequestType requestType) =>
        requestType == RequestType.Dynamic
            ? "自訂表單"
            : requestType switch
        {
            RequestType.Leave => "請假",
            RequestType.Purchase => "請購",
            _ => requestType.ToString()
        };

    private static string Display(FormRequestStatus status) =>
        status switch
        {
            FormRequestStatus.Draft => "草稿",
            FormRequestStatus.InReview => "簽核中",
            FormRequestStatus.Returned => "退回",
            FormRequestStatus.Approved => "已核准",
            FormRequestStatus.Rejected => "已駁回",
            FormRequestStatus.Cancelled => "已撤回",
            _ => status.ToString()
        };

    private static string FormatUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc)
            .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static (MyRequestQuery? Query, IResult? Error) CreateFilter(
        string? requestType,
        string? status,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string? keyword,
        int? page,
        int? pageSize)
    {
        if (MyRequestQuery.TryCreate(
                requestType,
                status,
                createdFrom,
                createdTo,
                keyword,
                page,
                pageSize,
                out var filter,
                out var errorField,
                out var errorMessage))
        {
            return (filter, null);
        }

        return (
            null,
            Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    [errorField!] = [errorMessage!]
                },
                statusCode: StatusCodes.Status422UnprocessableEntity));
    }

    private static IResult AccountNotProvisioned() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "帳號尚未建立或已停用");

    private sealed record MyRequestRow(
        Guid Id,
        string RequestNo,
        RequestType RequestType,
        FormRequestStatus Status,
        int CurrentVersion,
        Guid DepartmentId,
        string DepartmentName,
        string? Description,
        decimal? TotalAmount,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        DateTime? SubmittedAtUtc,
        byte[] RowVersion);
}

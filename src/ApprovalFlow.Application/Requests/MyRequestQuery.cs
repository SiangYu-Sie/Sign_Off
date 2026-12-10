using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Requests;

public sealed record MyRequestQuery(
    RequestType? RequestType,
    FormRequestStatus? Status,
    DateTime? CreatedFromUtc,
    DateTime? CreatedToUtc,
    string? Keyword,
    int Page,
    int PageSize)
{
    public static bool TryCreate(
        string? requestType,
        string? status,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string? keyword,
        int? page,
        int? pageSize,
        out MyRequestQuery? query,
        out string? errorField,
        out string? errorMessage)
    {
        query = null;
        errorField = null;
        errorMessage = null;

        RequestType? parsedRequestType = null;
        if (!string.IsNullOrWhiteSpace(requestType))
        {
            var normalized = requestType.Trim();
            if (!Enum.GetNames<RequestType>().Any(name =>
                    string.Equals(
                        name,
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                || !Enum.TryParse<RequestType>(
                    normalized,
                    true,
                    out var value)
                || !Enum.IsDefined(value))
            {
                return Fail(
                    "requestType",
                    "未知的表單類型。",
                    out errorField,
                    out errorMessage);
            }

            parsedRequestType = value;
        }

        FormRequestStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim();
            if (!Enum.GetNames<FormRequestStatus>().Any(name =>
                    string.Equals(
                        name,
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                || !Enum.TryParse<FormRequestStatus>(
                    normalized,
                    true,
                    out var value)
                || !Enum.IsDefined(value))
            {
                return Fail(
                    "status",
                    "未知的申請狀態。",
                    out errorField,
                    out errorMessage);
            }

            parsedStatus = value;
        }

        var fromUtc = createdFrom?.UtcDateTime;
        var toUtc = createdTo?.UtcDateTime;
        if (fromUtc is not null && toUtc is not null && fromUtc > toUtc)
        {
            return Fail(
                "createdFrom",
                "建立時間起點不可晚於終點。",
                out errorField,
                out errorMessage);
        }

        var normalizedKeyword = string.IsNullOrWhiteSpace(keyword)
            ? null
            : keyword.Trim();
        if (normalizedKeyword?.Length > 100)
        {
            return Fail(
                "keyword",
                "關鍵字長度不可超過 100 個字元。",
                out errorField,
                out errorMessage);
        }

        query = new MyRequestQuery(
            parsedRequestType,
            parsedStatus,
            fromUtc,
            toUtc,
            normalizedKeyword,
            Math.Max(page ?? 1, 1),
            Math.Clamp(pageSize ?? 20, 1, 100));
        return true;
    }

    private static bool Fail(
        string field,
        string message,
        out string? errorField,
        out string? errorMessage)
    {
        errorField = field;
        errorMessage = message;
        return false;
    }
}

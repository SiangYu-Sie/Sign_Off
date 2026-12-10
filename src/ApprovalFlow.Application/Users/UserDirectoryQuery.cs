namespace ApprovalFlow.Application.Users;

public sealed record UserDirectoryQuery(string? Keyword, int Limit)
{
    public static bool TryCreate(
        string? keyword,
        int? limit,
        out UserDirectoryQuery? query,
        out string? errorMessage)
    {
        var normalized = string.IsNullOrWhiteSpace(keyword)
            ? null
            : keyword.Trim();
        if (normalized?.Length > 100)
        {
            query = null;
            errorMessage = "搜尋文字不可超過 100 個字元。";
            return false;
        }

        query = new UserDirectoryQuery(
            normalized,
            Math.Clamp(limit ?? 20, 1, 30));
        errorMessage = null;
        return true;
    }
}

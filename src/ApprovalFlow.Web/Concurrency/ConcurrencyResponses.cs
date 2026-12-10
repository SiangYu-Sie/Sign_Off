namespace ApprovalFlow.Web.Concurrency;

public static class ConcurrencyResponses
{
    public static IResult Conflict() => Results.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "資料已被更新",
        detail: "資料已由其他操作更新，本次操作未儲存。請重新載入最新資料，確認內容後再操作。",
        extensions: new Dictionary<string, object?>
        {
            ["code"] = "concurrency_conflict",
            ["reloadRequired"] = true
        });

    public static IResult? ValidateVersion(HttpRequest request, byte[] currentVersion)
    {
        if (!request.Headers.TryGetValue("If-Match", out var header))
            return Results.Problem(
                statusCode: StatusCodes.Status428PreconditionRequired,
                title: "缺少 If-Match",
                detail: "此操作必須提供目前的 RowVersion，請重新載入資料後再操作。",
                extensions: new Dictionary<string, object?> { ["code"] = "version_required" });

        try
        {
            if (header.Count != 1) throw new FormatException();
            var encoded = header.ToString().Trim();
            if (encoded.StartsWith('"') && encoded.EndsWith('"') && encoded.Length >= 2)
                encoded = encoded[1..^1];
            if (encoded.Any(char.IsWhiteSpace)) throw new FormatException();
            var supplied = Convert.FromBase64String(encoded);
            // Both providers expose eight-byte versions. Wildcards and weak ETags cannot identify a version.
            if (supplied.Length != 8) throw new FormatException();
            return supplied.SequenceEqual(currentVersion) ? null : Conflict();
        }
        catch (FormatException)
        {
            return Results.ValidationProblem(
                new Dictionary<string, string[]> { ["If-Match"] = ["請提供有效的 Base64 RowVersion（8 位元組）。"] },
                statusCode: StatusCodes.Status422UnprocessableEntity,
                extensions: new Dictionary<string, object?> { ["code"] = "invalid_version" });
        }
    }
}

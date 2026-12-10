using System.Security.Cryptography;
using System.Text.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Web.Endpoints;

internal static class ApprovalCommandReceipt
{
    public static string Hash(Guid taskId, ApprovalActionType action, string? comment, Guid? delegateUserId) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = 1, taskId, action, comment, delegateUserId
        })));

    public static IResult Replay(ApprovalAction existing, string commandHash)
    {
        if (existing.CommandHash is null || existing.ResultJson is null)
            return Results.Problem(statusCode: 409,
                title: "此操作沒有可回放的結果",
                detail: "此簽核紀錄建立於結果快照功能啟用前，請重新載入案件確認處理結果。",
                extensions: new Dictionary<string, object?> { ["code"] = "idempotency_legacy" });
        if (!string.Equals(existing.CommandHash, commandHash, StringComparison.Ordinal))
            return Results.Problem(statusCode: 409,
                title: "重試內容不一致",
                detail: "此操作識別碼已用於不同內容，請先確認原操作結果。",
                extensions: new Dictionary<string, object?> { ["code"] = "idempotency_conflict" });
        var snapshot = JsonSerializer.Deserialize<ApprovalCommandResponse>(existing.ResultJson)
            ?? throw new InvalidOperationException("Stored approval command result is invalid.");
        return Results.Ok(snapshot with { Replayed = true });
    }
}

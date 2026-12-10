using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class ApprovalAction
{
    private ApprovalAction() { }

    private ApprovalAction(
        Guid approvalTaskId,
        Guid actorId,
        Guid? principalId,
        ApprovalActionType actionType,
        string? comment,
        string idempotencyKey,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        ApprovalTaskId = approvalTaskId;
        ActorId = actorId;
        PrincipalId = principalId;
        ActionType = actionType;
        Comment = comment?.Trim();
        IdempotencyKey = idempotencyKey.Trim();
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }

    public Guid Id { get; private set; }
    public Guid ApprovalTaskId { get; private set; }
    public ApprovalTask ApprovalTask { get; private set; } = null!;
    public Guid ActorId { get; private set; }
    public UserProfile Actor { get; private set; } = null!;
    public Guid? PrincipalId { get; private set; }
    public UserProfile? Principal { get; private set; }
    public ApprovalActionType ActionType { get; private set; }
    public string? Comment { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public string? CommandHash { get; private set; }
    public string? ResultJson { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public void RecordCommandResult(string commandHash, string resultJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(resultJson);
        if (commandHash.Length != 64 || resultJson.Length > 4000)
            throw new ArgumentException("Invalid command receipt.");
        if (CommandHash is not null || ResultJson is not null)
            throw new InvalidOperationException("A command result cannot be replaced.");
        CommandHash = commandHash;
        ResultJson = resultJson;
    }

    internal static ApprovalAction Create(
        Guid approvalTaskId,
        Guid actorId,
        Guid? principalId,
        ApprovalActionType actionType,
        string? comment,
        string idempotencyKey,
        DateTime createdAtUtc) =>
        new(
            approvalTaskId,
            actorId,
            principalId,
            actionType,
            comment,
            idempotencyKey,
            createdAtUtc);
}

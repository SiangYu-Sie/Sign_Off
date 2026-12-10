namespace ApprovalFlow.Domain.Enums;

public enum ApprovalTaskStatus
{
    Pending = 1,
    Approved = 2,
    Returned = 3,
    Rejected = 4,
    Delegated = 5,
    Cancelled = 6,
    Waiting = 7
}

namespace ApprovalFlow.Application.Abstractions;

public interface IClock
{
    DateTime UtcNow { get; }
}

using ApprovalFlow.Application.Abstractions;

namespace ApprovalFlow.Infrastructure.Services;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

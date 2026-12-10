using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class AttendancePunchEventTests
{
    [Fact]
    public void StoresAnImmutableEventWithNormalizedKeyAndUtcTime()
    {
        var instant = new DateTime(2026, 11, 8, 2, 30, 0, DateTimeKind.Unspecified);
        var punch = new AttendancePunchEvent(Guid.NewGuid(), AttendancePunchType.ClockIn, "  key-123456  ", " Web ", instant);

        Assert.NotEqual(Guid.Empty, punch.Id);
        Assert.Equal("key-123456", punch.IdempotencyKey);
        Assert.Equal("Web", punch.Source);
        Assert.Equal(DateTimeKind.Utc, punch.OccurredAtUtc.Kind);
        Assert.Equal(instant, punch.OccurredAtUtc);
        Assert.Equal(AttendancePunchType.ClockIn, punch.Type);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void RejectsInvalidIdempotencyKeyLength(int length)
    {
        Assert.Throws<ArgumentException>(() => new AttendancePunchEvent(
            Guid.NewGuid(), AttendancePunchType.ClockIn, new string('k', length), "Web", DateTime.UtcNow));
    }
}

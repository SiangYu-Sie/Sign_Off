using ApprovalFlow.Application.Requests;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Application;

public sealed class MyRequestQueryTests
{
    [Fact]
    public void TryCreate_NormalizesFiltersAndUtcRange()
    {
        var result = MyRequestQuery.TryCreate(
            "purchase",
            "approved",
            new DateTimeOffset(2026, 7, 1, 8, 0, 0, TimeSpan.FromHours(8)),
            new DateTimeOffset(2026, 7, 31, 18, 0, 0, TimeSpan.FromHours(8)),
            "  laptop  ",
            2,
            50,
            out var query,
            out _,
            out _);

        Assert.True(result);
        Assert.NotNull(query);
        Assert.Equal(RequestType.Purchase, query.RequestType);
        Assert.Equal(FormRequestStatus.Approved, query.Status);
        Assert.Equal(
            new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
            query.CreatedFromUtc);
        Assert.Equal(
            new DateTime(2026, 7, 31, 10, 0, 0, DateTimeKind.Utc),
            query.CreatedToUtc);
        Assert.Equal("laptop", query.Keyword);
        Assert.Equal(2, query.Page);
        Assert.Equal(50, query.PageSize);
    }

    [Fact]
    public void TryCreate_ClampsPagination()
    {
        var result = MyRequestQuery.TryCreate(
            null,
            null,
            null,
            null,
            null,
            0,
            500,
            out var query,
            out _,
            out _);

        Assert.True(result);
        Assert.NotNull(query);
        Assert.Equal(1, query.Page);
        Assert.Equal(100, query.PageSize);
    }

    [Theory]
    [InlineData("Unknown", null, "requestType")]
    [InlineData("1", null, "requestType")]
    [InlineData(null, "Unknown", "status")]
    [InlineData(null, "1", "status")]
    public void TryCreate_RejectsUnknownEnum(
        string? requestType,
        string? status,
        string expectedField)
    {
        var result = MyRequestQuery.TryCreate(
            requestType,
            status,
            null,
            null,
            null,
            null,
            null,
            out var query,
            out var errorField,
            out _);

        Assert.False(result);
        Assert.Null(query);
        Assert.Equal(expectedField, errorField);
    }

    [Fact]
    public void TryCreate_RejectsReversedDateRange()
    {
        var result = MyRequestQuery.TryCreate(
            null,
            null,
            DateTimeOffset.Parse("2026-07-31T00:00:00Z"),
            DateTimeOffset.Parse("2026-07-01T00:00:00Z"),
            null,
            null,
            null,
            out _,
            out var errorField,
            out _);

        Assert.False(result);
        Assert.Equal("createdFrom", errorField);
    }

    [Fact]
    public void TryCreate_RejectsOversizedKeyword()
    {
        var result = MyRequestQuery.TryCreate(
            null,
            null,
            null,
            null,
            new string('x', 101),
            null,
            null,
            out _,
            out var errorField,
            out _);

        Assert.False(result);
        Assert.Equal("keyword", errorField);
    }
}

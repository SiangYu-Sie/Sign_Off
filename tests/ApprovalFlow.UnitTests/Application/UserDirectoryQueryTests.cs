using ApprovalFlow.Application.Users;

namespace ApprovalFlow.UnitTests.Application;

public sealed class UserDirectoryQueryTests
{
    [Fact]
    public void TryCreate_NormalizesKeywordAndLimit()
    {
        var result = UserDirectoryQuery.TryCreate(
            "  林雅婷  ",
            12,
            out var query,
            out _);

        Assert.True(result);
        Assert.NotNull(query);
        Assert.Equal("林雅婷", query.Keyword);
        Assert.Equal(12, query.Limit);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, 30)]
    public void TryCreate_ClampsLimit(int requested, int expected)
    {
        var result = UserDirectoryQuery.TryCreate(
            null,
            requested,
            out var query,
            out _);

        Assert.True(result);
        Assert.Equal(expected, query!.Limit);
    }

    [Fact]
    public void TryCreate_RejectsOversizedKeyword()
    {
        var result = UserDirectoryQuery.TryCreate(
            new string('x', 101),
            null,
            out var query,
            out var errorMessage);

        Assert.False(result);
        Assert.Null(query);
        Assert.NotNull(errorMessage);
    }
}

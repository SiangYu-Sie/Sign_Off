using ApprovalFlow.Application.Leave;

namespace ApprovalFlow.UnitTests.Application;

public sealed class BusinessHourCalculatorTests
{
    private static readonly TimeSpan TaipeiOffset = TimeSpan.FromHours(8);
    private readonly BusinessHourCalculator _calculator = new();

    [Fact]
    public void Calculate_FullWorkingDayExcludesLunch()
    {
        var start = new DateTimeOffset(2026, 7, 27, 9, 0, 0, TaipeiOffset);
        var end = new DateTimeOffset(2026, 7, 27, 18, 0, 0, TaipeiOffset);

        Assert.Equal(8m, _calculator.Calculate(start, end));
    }

    [Fact]
    public void Calculate_ExcludesWeekend()
    {
        var start = new DateTimeOffset(2026, 7, 24, 17, 0, 0, TaipeiOffset);
        var end = new DateTimeOffset(2026, 7, 27, 10, 0, 0, TaipeiOffset);

        Assert.Equal(2m, _calculator.Calculate(start, end));
    }

    [Fact]
    public void Calculate_ReturnsZeroForWeekendOnly()
    {
        var start = new DateTimeOffset(2026, 7, 25, 9, 0, 0, TaipeiOffset);
        var end = new DateTimeOffset(2026, 7, 26, 18, 0, 0, TaipeiOffset);

        Assert.Equal(0m, _calculator.Calculate(start, end));
    }
}

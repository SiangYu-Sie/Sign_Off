using ApprovalFlow.Application.Exports;

namespace ApprovalFlow.UnitTests.Application;

public sealed class CsvExportFormatterTests
{
    [Fact]
    public void EscapeCell_QuotesCommaQuoteAndLineBreak()
    {
        var result = CsvExportFormatter.EscapeCell(
            "採購,用途\r\n第二行\"急件\"");

        Assert.Equal(
            "\"採購,用途\r\n第二行\"\"急件\"\"\"",
            result);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+SUM(A1:A2)", "'+SUM(A1:A2)")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(A1:A2)", "'@SUM(A1:A2)")]
    [InlineData("  =1+1", "'  =1+1")]
    [InlineData("\t=1+1", "'\t=1+1")]
    public void EscapeCell_NeutralizesSpreadsheetFormula(
        string value,
        string expected)
    {
        Assert.Equal(expected, CsvExportFormatter.EscapeCell(value));
    }

    [Fact]
    public void EscapeCell_PreservesOrdinaryText()
    {
        Assert.Equal(
            "一般採購用途",
            CsvExportFormatter.EscapeCell("一般採購用途"));
    }

    [Fact]
    public void Format_UsesCrLfAndEmptyCellForNull()
    {
        IReadOnlyList<IReadOnlyList<string?>> rows =
        [
            new string?[] { "A", null },
            new string?[] { "B", "C" }
        ];

        Assert.Equal("A,\r\nB,C\r\n", CsvExportFormatter.Format(rows));
    }
}

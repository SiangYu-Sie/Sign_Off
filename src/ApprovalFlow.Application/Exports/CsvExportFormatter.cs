using System.Text;

namespace ApprovalFlow.Application.Exports;

public static class CsvExportFormatter
{
    public static string Format(IEnumerable<IReadOnlyList<string?>> rows)
    {
        var builder = new StringBuilder();
        foreach (var row in rows)
        {
            builder.AppendJoin(',', row.Select(EscapeCell));
            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    public static string EscapeCell(string? value)
    {
        var normalized = value ?? string.Empty;
        if (CouldBeSpreadsheetFormula(normalized))
        {
            normalized = $"'{normalized}";
        }

        return normalized.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{normalized.Replace("\"", "\"\"")}\""
            : normalized;
    }

    private static bool CouldBeSpreadsheetFormula(string value)
    {
        var trimmed = value.TrimStart();
        return trimmed.Length > 0
            && trimmed[0] is '=' or '+' or '-' or '@' or '\t' or '\r';
    }
}

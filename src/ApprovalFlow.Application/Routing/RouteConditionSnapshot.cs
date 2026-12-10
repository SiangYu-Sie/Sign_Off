using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.Application.Routing;

public static class RouteConditionSnapshot
{
    public static string Hash(WorkflowVersion version, IReadOnlyDictionary<string, object?> values)
    {
        var normalizedValues = new Dictionary<string, object?>(values, StringComparer.OrdinalIgnoreCase);
        var snapshot = version.Steps.SelectMany(x => x.Conditions).Select(x => x.FieldKey.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal)
            .Select(key => new { key, value = Canonical(normalizedValues.GetValueOrDefault(key)) }).ToList();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot))));
    }

    private static string? Canonical(object? value) => value switch
    {
        null => null,
        decimal number => "number:" + number.ToString("G29", CultureInfo.InvariantCulture),
        int number => "number:" + number.ToString(CultureInfo.InvariantCulture),
        DateOnly date => "date:" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime date => "datetime:" + date.ToString("O", CultureInfo.InvariantCulture),
        bool boolean => boolean ? "bool:true" : "bool:false",
        _ => "text:" + Convert.ToString(value, CultureInfo.InvariantCulture)
    };
}

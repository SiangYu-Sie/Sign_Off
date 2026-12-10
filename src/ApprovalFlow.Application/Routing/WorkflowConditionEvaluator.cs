using System.Globalization;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Routing;

public sealed class WorkflowConditionEvaluator
{
    public bool Evaluate(
        WorkflowRouteCondition condition,
        IReadOnlyDictionary<string, object?> values)
    {
        values.TryGetValue(condition.FieldKey, out var actual);
        return condition.Operator switch
        {
            WorkflowConditionOperator.IsEmpty => IsEmpty(actual),
            WorkflowConditionOperator.IsNotEmpty => !IsEmpty(actual),
            WorkflowConditionOperator.Contains => Contains(actual, condition.ComparisonValue),
            WorkflowConditionOperator.Equals => Compare(actual, condition.ComparisonValue) == 0,
            WorkflowConditionOperator.NotEquals => Compare(actual, condition.ComparisonValue) != 0,
            WorkflowConditionOperator.GreaterThan => Compare(actual, condition.ComparisonValue) > 0,
            WorkflowConditionOperator.GreaterThanOrEqual => Compare(actual, condition.ComparisonValue) >= 0,
            WorkflowConditionOperator.LessThan => Compare(actual, condition.ComparisonValue) < 0,
            WorkflowConditionOperator.LessThanOrEqual => Compare(actual, condition.ComparisonValue) <= 0,
            _ => false
        };
    }

    private static bool IsEmpty(object? value) =>
        value is null || value is string text && string.IsNullOrWhiteSpace(text);

    private static bool Contains(object? actual, string? expected) =>
        actual?.ToString()?.Contains(
            expected ?? string.Empty,
            StringComparison.OrdinalIgnoreCase) == true;

    private static int Compare(object? actual, string? expected)
    {
        if (actual is null)
        {
            return expected is null ? 0 : -1;
        }

        if (actual is decimal decimalValue
            && decimal.TryParse(
                expected,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var expectedDecimal))
        {
            return decimalValue.CompareTo(expectedDecimal);
        }

        if (actual is int integerValue
            && int.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedInteger))
        {
            return integerValue.CompareTo(expectedInteger);
        }

        if (actual is DateOnly dateValue
            && DateOnly.TryParse(expected, CultureInfo.InvariantCulture, out var expectedDate))
        {
            return dateValue.CompareTo(expectedDate);
        }

        if (actual is DateTime dateTimeValue
            && DateTime.TryParse(
                expected,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var expectedDateTime))
        {
            return dateTimeValue.CompareTo(expectedDateTime);
        }

        if (actual is bool booleanValue && bool.TryParse(expected, out var expectedBoolean))
        {
            return booleanValue.CompareTo(expectedBoolean);
        }

        return string.Compare(
            actual.ToString(),
            expected,
            StringComparison.OrdinalIgnoreCase);
    }
}

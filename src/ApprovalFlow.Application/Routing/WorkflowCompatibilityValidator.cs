using System.Globalization;
using System.Text.Json;
using ApprovalFlow.Application.DynamicForms;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.Routing;

public sealed record WorkflowConditionRule(string StepName, string FieldKey,
    WorkflowConditionOperator Operator, string? ComparisonValue);

public static class WorkflowCompatibilityValidator
{
    public static IReadOnlyList<WorkflowConditionRule> Conditions(WorkflowVersion version) =>
        version.Steps.OrderBy(x => x.Sequence).SelectMany(step => step.Conditions.Select(condition =>
            new WorkflowConditionRule(step.Name, condition.FieldKey, condition.Operator, condition.ComparisonValue))).ToList();

    public static IReadOnlyList<string> Validate(
        IEnumerable<WorkflowConditionRule> conditions,
        IReadOnlyList<WorkflowFieldDefinition> catalog,
        IReadOnlyCollection<FormField>? dynamicFields = null,
        IReadOnlyCollection<FormField>? previousFields = null)
    {
        var errors = new List<string>();
        foreach (var condition in conditions)
        {
            var prefix = $"關卡「{condition.StepName}」、欄位「{condition.FieldKey}」：";
            var field = catalog.FirstOrDefault(x => string.Equals(x.Key, condition.FieldKey, StringComparison.OrdinalIgnoreCase));
            if (field is null)
            {
                errors.Add(prefix + "欄位不存在或未開放供流程判斷。");
                continue;
            }
            var dynamicField = dynamicFields?.FirstOrDefault(x => string.Equals(x.Key, field.Key, StringComparison.OrdinalIgnoreCase));
            var previous = previousFields?.FirstOrDefault(x => string.Equals(x.Key, field.Key, StringComparison.OrdinalIgnoreCase));
            if (dynamicField is not null && previous is not null && dynamicField.FieldType != previous.FieldType)
                errors.Add(prefix + $"型別由 {previous.FieldType} 改為 {dynamicField.FieldType}，請改用相容的欄位或另一條流程。");
            if (!Enum.IsDefined(condition.Operator) || !field.Operators.Contains(condition.Operator.ToString()))
            {
                errors.Add(prefix + $"{field.DataType} 不支援運算子 {condition.Operator}。");
                continue;
            }
            if (condition.Operator is WorkflowConditionOperator.IsEmpty or WorkflowConditionOperator.IsNotEmpty) continue;
            var value = condition.ComparisonValue?.Trim();
            if (string.IsNullOrEmpty(value) || value.Length > 500)
            {
                errors.Add(prefix + "比較值必填，且不可超過 500 字元。");
                continue;
            }
            var message = ValidateValue(field.DataType, value);
            if (message is not null) errors.Add(prefix + message);
            if (dynamicField?.FieldType == FormFieldType.SingleChoice)
            {
                try
                {
                    var options = (JsonSerializer.Deserialize<List<string>>(dynamicField.OptionsJson ?? "[]") ?? [])
                        .Where(option => !string.IsNullOrWhiteSpace(option)).ToList();
                    var valid = condition.Operator == WorkflowConditionOperator.Contains
                        ? options.Any(option => option.Contains(value, StringComparison.OrdinalIgnoreCase))
                        : options.Contains(value, StringComparer.Ordinal);
                    if (!valid) errors.Add(prefix + "比較值不符合此版本的選項設定。");
                }
                catch (JsonException) { errors.Add(prefix + "選項設定無效。"); }
            }
        }
        return errors;
    }

    public static IReadOnlyList<WorkflowFieldDefinition> Fields(FormVersion version) =>
        version.Fields.Where(x => x.IsWorkflowReadable).OrderBy(x => x.Sequence)
            .Select(x => WorkflowFieldCatalog.FromDynamicField(x.Key, x.Label, x.FieldType.ToString())).ToList();

    private static string? ValidateValue(string type, string value) => type switch
    {
        "Number" => decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out _) ? null : "比較值須為有效數字，使用小數點且不含千分位。",
        "Date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? null : "比較值須為有效日期 yyyy-MM-dd。",
        "DateTime" => DynamicFormValueValidator.IsValidDateTime(value) ? null : "比較值須為 ISO 日期時間，例如 2026-10-22T09:30。",
        "YesNo" => bool.TryParse(value, out _) ? null : "比較值須為 true 或 false。",
        "ShortText" => value.Length <= DynamicFormValueValidator.ShortTextMaxLength ? null : "比較值不可超過 200 字元。",
        _ => null
    };
}

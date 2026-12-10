using System.Globalization;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Application.DynamicForms;

public static class DynamicFormValueValidator
{
    public const int ShortTextMaxLength = 200;
    public const int LongTextMaxLength = 4000;

    private static readonly string[] DateTimeFormats =
        ["yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];

    public static bool IsValidDateTime(string text) => TryParseDateTime(text, out _);

    public static bool TryParseDateTime(string? text, out DateTime value) => DateTime.TryParseExact(
        text, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value);

    public static Dictionary<string, string[]> Validate(
        IReadOnlyDictionary<string, object?>? values,
        IEnumerable<FormField> fieldSource,
        bool requireCompleted)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (values is null)
        {
            errors["values"] = ["請提供表單欄位資料。"];
            return errors;
        }

        // Use the persisted key exactly, as workflow conditions read the same JSON keys.
        var fields = fieldSource.ToDictionary(x => x.Key, StringComparer.Ordinal);
        if (values.Keys.Any(key => !fields.ContainsKey(key)))
            errors["values"] = ["包含不屬於此表單版本的欄位，請重新載入表單。"];

        foreach (var field in fields.Values)
        {
            var supplied = values.TryGetValue(field.Key, out var value);
            var element = value is JsonElement json ? json : JsonSerializer.SerializeToElement(value);
            var empty = !supplied || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                || (element.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(element.GetString()));
            if (empty)
            {
                // Blank text still has to respect its storage limit.
                if (element.ValueKind == JsonValueKind.String
                    && field.FieldType is FormFieldType.ShortText or FormFieldType.LongText
                    && ValidateFilledValue(field, element) is { } blankError)
                    errors[field.Key] = [$"{field.Label}：{blankError}"];
                else if (requireCompleted && field.IsRequired)
                    errors[field.Key] = [$"{field.Label}為必填欄位。"];
                continue;
            }

            var message = ValidateFilledValue(field, element);
            if (message is not null) errors[field.Key] = [$"{field.Label}：{message}"];
        }
        return errors;
    }

    private static string? ValidateFilledValue(FormField field, JsonElement value)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return field.FieldType switch
        {
            FormFieldType.ShortText => ValidateText(text, ShortTextMaxLength),
            FormFieldType.LongText => ValidateText(text, LongTextMaxLength),
            FormFieldType.Number => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _)
                ? null : "請填寫有效且未超出範圍的數字。",
            FormFieldType.Date => text is not null && DateOnly.TryParseExact(
                text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                ? null : "日期格式需為 yyyy-MM-dd，且須為有效日期。",
            FormFieldType.DateTime => text is not null && IsValidDateTime(text)
                ? null : "請填寫有效的日期與時間，例如 2026-10-21T09:30。",
            FormFieldType.YesNo => value.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? null : "請選擇是或否。",
            FormFieldType.SingleChoice => ValidateChoice(text, field.OptionsJson),
            _ => "此欄位類型不受支援，請聯絡管理員。"
        };
    }

    private static string? ValidateText(string? text, int maxLength) =>
        text is null ? "請填寫文字。"
            : text.Length > maxLength ? $"最多可填寫 {maxLength} 個字元。" : null;

    private static string? ValidateChoice(string? text, string? optionsJson)
    {
        try
        {
            var options = JsonSerializer.Deserialize<List<string>>(optionsJson ?? "[]");
            return text is not null && options?.Contains(text, StringComparer.Ordinal) == true
                ? null : "請選擇此表單版本提供的選項。";
        }
        catch (JsonException)
        {
            return "選項設定無效，請聯絡管理員。";
        }
    }
}

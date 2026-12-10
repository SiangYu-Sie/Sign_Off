using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class FormField
{
    private FormField() { }

    public FormField(
        Guid formVersionId,
        int sequence,
        string key,
        string label,
        FormFieldType fieldType,
        bool isRequired,
        bool isWorkflowReadable,
        string? helpText,
        string? optionsJson)
    {
        if (sequence < 1) throw new DomainException("Field sequence must be positive.");
        Id = Guid.NewGuid();
        FormVersionId = formVersionId;
        Sequence = sequence;
        Key = Require(key, nameof(key), 60).ToLowerInvariant();
        Label = Require(label, nameof(label), 120);
        FieldType = fieldType;
        IsRequired = isRequired;
        IsWorkflowReadable = isWorkflowReadable;
        HelpText = Normalize(helpText, 300);
        OptionsJson = Normalize(optionsJson, 4000);
    }

    public Guid Id { get; private set; }
    public Guid FormVersionId { get; private set; }
    public FormVersion FormVersion { get; private set; } = null!;
    public int Sequence { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public string Label { get; private set; } = string.Empty;
    public FormFieldType FieldType { get; private set; }
    public bool IsRequired { get; private set; }
    public bool IsWorkflowReadable { get; private set; }
    public string? HelpText { get; private set; }
    public string? OptionsJson { get; private set; }

    private static string Require(string value, string paramName, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"{paramName} cannot exceed {maxLength} characters.");
    }

    private static string? Normalize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Value cannot exceed {maxLength} characters.");
    }
}

using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class WorkflowDefinition
{
    private WorkflowDefinition() { }

    public WorkflowDefinition(
        string code,
        string name,
        string formType,
        string? description,
        bool isDefault,
        bool isSelectable,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        Code = Require(code, nameof(code), 40).ToUpperInvariant();
        Name = Require(name, nameof(name), 120);
        FormType = Require(formType, nameof(formType), 60);
        Description = Normalize(description, 500);
        IsDefault = isDefault;
        IsSelectable = isSelectable;
        IsActive = true;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string FormType { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsSelectable { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public ICollection<WorkflowVersion> Versions { get; private set; } = [];

    public void Update(
        string name,
        string? description,
        bool isDefault,
        bool isSelectable,
        DateTime updatedAtUtc)
    {
        Name = Require(name, nameof(name), 120);
        Description = Normalize(description, 500);
        IsDefault = isDefault;
        IsSelectable = isSelectable;
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

    public void Disable(DateTime updatedAtUtc)
    {
        IsActive = false;
        IsDefault = false;
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

    public void Enable(DateTime updatedAtUtc)
    {
        IsActive = true;
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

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
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Description cannot exceed {maxLength} characters.");
    }
}

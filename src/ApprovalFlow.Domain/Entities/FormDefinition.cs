using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class FormDefinition
{
    private FormDefinition() { }

    public FormDefinition(
        string code,
        string name,
        string? description,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        Code = Require(code, nameof(code), 40).ToUpperInvariant();
        Name = Require(name, nameof(name), 120);
        Description = Normalize(description, 500);
        IsActive = true;
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public ICollection<FormVersion> Versions { get; private set; } = [];

    public void ApplyPublishedVersion(FormVersion version, DateTime updatedAtUtc)
    {
        if (version.FormDefinitionId != Id || version.Status != Enums.FormVersionStatus.Published)
            throw new DomainException("Only a published version of this form can update its catalog.");
        Name = version.Name;
        Description = version.Description;
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

    public void Disable(DateTime updatedAtUtc)
    {
        IsActive = false;
        UpdatedAtUtc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
    }

    internal static string Require(string value, string paramName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{paramName} is required.");
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"{paramName} cannot exceed {maxLength} characters.");
    }

    internal static string? Normalize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.Trim();
        return normalized.Length <= maxLength
            ? normalized
            : throw new DomainException($"Description cannot exceed {maxLength} characters.");
    }
}

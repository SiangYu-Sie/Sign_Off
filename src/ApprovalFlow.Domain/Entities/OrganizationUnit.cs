namespace ApprovalFlow.Domain.Entities;

public sealed class OrganizationUnit
{
    private OrganizationUnit() { }

    public OrganizationUnit(string code, string name, Guid? parentId = null, Guid? managerId = null)
    {
        Id = Guid.NewGuid();
        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 100);
        ParentId = parentId;
        ManagerId = managerId;
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid? ParentId { get; private set; }
    public OrganizationUnit? Parent { get; private set; }
    public ICollection<OrganizationUnit> Children { get; private set; } = [];
    public Guid? ManagerId { get; private set; }
    public UserProfile? Manager { get; private set; }
    public bool StructureReviewRequired { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void SetStructureReviewRequired(bool value) => StructureReviewRequired = value;

    public void AssignManager(Guid? managerId) => ManagerId = managerId;

    public void Update(string code, string name, Guid? parentId, Guid? managerId)
    {
        if (parentId == Id)
        {
            throw new ArgumentException("An organization unit cannot be its own parent.", nameof(parentId));
        }

        Code = Require(code, nameof(code), 30);
        Name = Require(name, nameof(name), 100);
        ParentId = parentId;
        ManagerId = managerId;
    }

    private static string Require(string value, string name, int maxLength)
    {
        var normalized = value.Trim();
        ArgumentException.ThrowIfNullOrEmpty(normalized, name);
        return normalized.Length <= maxLength
            ? normalized
            : throw new ArgumentOutOfRangeException(name, $"Maximum length is {maxLength}.");
    }
}

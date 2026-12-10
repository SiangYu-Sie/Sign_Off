namespace ApprovalFlow.Application.PersonnelImport;

public sealed record PersonnelSourceRow(
    int SourceRow,
    string Department,
    string EmployeeNumber,
    string DisplayName,
    string Email,
    string Extension,
    string WorkLocation);

public sealed record OrganizationImportNode(
    string Code,
    string Name,
    string? ParentCode,
    IReadOnlyList<string> Aliases,
    bool ParentNeedsConfirmation = false);

public sealed record OrganizationImportMap(
    string SourceFile,
    bool CodesAreProposed,
    IReadOnlyList<OrganizationImportNode> Nodes);

public sealed record ExistingPersonnelAccount(
    Guid Id, string Email, string DisplayName, string DepartmentName, bool IsActive, string? EmployeeNumber = null);

public sealed record ExistingOrganization(Guid Id, string Code, string Name);

public sealed record PersonnelImportIssue(
    string Severity, string Code, string Message);

public sealed record PersonnelStagingRow(
    int SourceRow,
    string SourceDepartment,
    string? OrganizationCode,
    string? OrganizationName,
    string EmployeeNumber,
    string DisplayName,
    string Email,
    string Extension,
    string WorkLocation,
    string Change,
    Guid? ExistingAccountId,
    IReadOnlyList<PersonnelImportIssue> Issues);

public sealed record OrganizationPreviewRow(
    string Code,
    string Name,
    string? ParentCode,
    string? ParentName,
    int DirectMemberCount,
    string Status,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<PersonnelImportIssue> Issues);

public sealed record PersonnelImportPreview(
    int SchemaVersion,
    string SourceFile,
    string SourceSheet,
    string SourceSha256,
    string OrganizationSourceFile,
    string OrganizationSourceSha256,
    string OrganizationMapSha256,
    DateTime GeneratedAtUtc,
    bool DatabaseCompared,
    bool CodesAreProposed,
    int SkippedNonPersonnelRows,
    IReadOnlyList<PersonnelStagingRow> People,
    IReadOnlyList<OrganizationPreviewRow> Organizations,
    IReadOnlyList<PersonnelImportIssue> Issues);

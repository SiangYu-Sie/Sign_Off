namespace ApprovalFlow.Contracts;

public sealed record DirectoryUserResponse(
    Guid Id,
    string DisplayName,
    string Email,
    Guid OrganizationUnitId,
    string OrganizationUnitName);

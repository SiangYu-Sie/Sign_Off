namespace ApprovalFlow.Contracts;

public sealed record CreateOrganizationUnitRequest(
    string Code,
    string Name,
    Guid? ParentId,
    Guid? ManagerId,
    bool StructureReviewRequired = false);

public sealed record UpdateOrganizationUnitRequest(
    string Code,
    string Name,
    Guid? ParentId,
    Guid? ManagerId,
    bool? StructureReviewRequired = null,
    string? ReviewNote = null);

public sealed record SavePersonnelRequest(
    string EmployeeNumber,
    string Email,
    string DisplayName,
    Guid OrganizationUnitId,
    string? Extension,
    string? WorkLocation,
    bool PersonnelReviewRequired,
    string? ReviewNote = null);

public sealed record OrganizationUnitResponse(
    Guid Id,
    string Code,
    string Name,
    Guid? ParentId,
    Guid? ManagerId,
    string? ManagerName,
    bool StructureReviewRequired = false,
    string RowVersion = "");

public sealed record CreateUserRequest(
    string EntraObjectId,
    string Email,
    string DisplayName,
    Guid OrganizationUnitId,
    Guid? ManagerId);

public sealed record UpdateUserManagerRequest(Guid? ManagerId);

public sealed record UpdateUserOrganizationRequest(Guid OrganizationUnitId);

public sealed record UpdateUserStatusRequest(bool IsActive);

public sealed record DeactivateUserRequest(Guid? SuccessorUserId, string Reason, string PreviewHash);
public sealed record OffboardingReference(Guid Id, string Label, Guid? ApplicantId = null);
public sealed record OffboardingTaskResponse(Guid Id, Guid RequestId, string RequestNo, Guid ApplicantId,
    string StepName, string Status, int Round, bool CanHandOff);
public sealed record OffboardingPreviewResponse(Guid UserId, string DisplayName, bool IsActive,
    string RowVersion, string PreviewHash, IReadOnlyList<OffboardingTaskResponse> Tasks,
    IReadOnlyList<OffboardingReference> DirectReports, IReadOnlyList<OffboardingReference> Departments,
    IReadOnlyList<OffboardingReference> PublishedWorkflows, IReadOnlyList<OffboardingReference> UnfinishedWorkflows,
    bool HasInconsistentCases);

public sealed record BindUserIdentityRequest(string EntraObjectId);

public sealed record UserDirectoryResponse(
    Guid Id,
    string? EntraObjectId,
    string Email,
    string DisplayName,
    Guid OrganizationUnitId,
    string OrganizationUnitName,
    Guid? ManagerId,
    string? ManagerName,
    bool IsActive,
    string? EmployeeNumber = null,
    string? Extension = null,
    string? WorkLocation = null,
    bool PersonnelReviewRequired = false,
    string RowVersion = "",
    bool MustChangePassword = true,
    bool IsSystemAdministrator = false,
    bool IsOffboarded = false,
    bool IsHumanResources = false);

public sealed record CurrentUserResponse(
    Guid Id,
    string? EntraObjectId,
    string Email,
    string DisplayName,
    Guid OrganizationUnitId,
    string OrganizationUnitName,
    Guid? ManagerId,
    string? ManagerName,
    bool IsAdministrator = false,
    string? EmployeeNumber = null,
    bool IsHumanResources = false);

public sealed record UpdateHumanResourcesRoleRequest(bool IsHumanResources, string ChangeReason);

public sealed record LocalLoginRequest(string EmployeeNumber, string Password);

public sealed record FirstPasswordRequest(string NewPassword, string ConfirmPassword);

namespace ApprovalFlow.Domain.Entities;

public sealed class UserProfile
{
    private UserProfile() { }

    public UserProfile(
        string entraObjectId,
        string email,
        string displayName,
        Guid organizationUnitId,
        Guid? managerId = null)
    {
        Id = Guid.NewGuid();
        EntraObjectId = entraObjectId.Trim();
        Email = email.Trim().ToUpperInvariant();
        DisplayName = displayName.Trim();
        OrganizationUnitId = organizationUnitId;
        ManagerId = managerId;
        IsActive = true;
    }

    public Guid Id { get; private set; }
    public string? EntraObjectId { get; private set; }
    public string? EmployeeNumber { get; private set; }
    public string? Extension { get; private set; }
    public string? WorkLocation { get; private set; }
    public bool PersonnelReviewRequired { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public string? PasswordHash { get; private set; }
    public bool MustChangePassword { get; private set; } = true;
    public int FailedLoginCount { get; private set; }
    public DateTime? LocalLoginLockedUntilUtc { get; private set; }
    public bool IsSystemAdministrator { get; private set; }
    public bool IsHumanResources { get; private set; }
    public Guid AuthenticationVersion { get; private set; } = Guid.NewGuid();
    public string Email { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public Guid OrganizationUnitId { get; private set; }
    public OrganizationUnit OrganizationUnit { get; private set; } = null!;
    public Guid? ManagerId { get; private set; }
    public UserProfile? Manager { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsOffboarded { get; private set; }

    public void CompleteOffboarding()
    {
        Deactivate();
        IsOffboarded = true;
    }

    public void Deactivate()
    {
        IsActive = false;
        AuthenticationVersion = Guid.NewGuid();
    }
    public void Activate()
    {
        if ((EntraObjectId is null && EmployeeNumber is null) || PersonnelReviewRequired)
            throw new InvalidOperationException("需先確認人員資料，才能啟用。");
        IsActive = true;
        IsOffboarded = false;
    }

    public void BootstrapLocalAdministrator()
    {
        if (PersonnelReviewRequired || string.IsNullOrWhiteSpace(EmployeeNumber))
            throw new InvalidOperationException("需先確認員工資料，才能開通本機管理員。");
        IsActive = true;
        IsOffboarded = false;
        IsSystemAdministrator = true;
        AuthenticationVersion = Guid.NewGuid();
        PasswordHash = null;
        MustChangePassword = true;
        FailedLoginCount = 0;
        LocalLoginLockedUntilUtc = null;
    }

    public void UpdateHumanResourcesRole(bool isHumanResources)
    {
        if (isHumanResources && (!IsActive || IsOffboarded || PersonnelReviewRequired
            || MustChangePassword || PasswordHash is null))
            throw new InvalidOperationException("只有已啟用且完成首次登入的人員才能授予 HR 權限。");
        if (IsHumanResources == isHumanResources) return;
        IsHumanResources = isHumanResources;
        AuthenticationVersion = Guid.NewGuid();
    }

    public void SetLocalPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
        AuthenticationVersion = Guid.NewGuid();
        MustChangePassword = false;
        FailedLoginCount = 0;
        LocalLoginLockedUntilUtc = null;
    }

    public void RecordFailedLocalLogin(DateTime nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= 5)
            LocalLoginLockedUntilUtc = nowUtc.AddMinutes(15);
    }

    public void ResetFailedLocalLogin()
    {
        FailedLoginCount = 0;
        LocalLoginLockedUntilUtc = null;
    }

    public void ResetLocalPassword()
    {
        PasswordHash = null;
        AuthenticationVersion = Guid.NewGuid();
        MustChangePassword = true;
        ResetFailedLocalLogin();
    }

    public void AssignManager(Guid? managerId)
    {
        if (managerId == Id)
        {
            throw new ArgumentException("A user cannot be their own manager.", nameof(managerId));
        }

        ManagerId = managerId;
    }

    public void MoveToOrganization(Guid organizationUnitId) =>
        OrganizationUnitId = organizationUnitId;

    public void SynchronizeIdentity(string entraObjectId, string email, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entraObjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        if (EntraObjectId is null || !string.Equals(EntraObjectId, entraObjectId.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("登入不得建立或取代既有 Entra 身分綁定。");
        Email = email.Trim().ToUpperInvariant();
        DisplayName = displayName.Trim();
    }

    public static UserProfile CreateUnpaired(string employeeNumber, string email, string displayName,
        Guid organizationUnitId, string? extension, string? workLocation, bool requiresReview)
    {
        var user = new UserProfile
        {
            Id = Guid.NewGuid(), OrganizationUnitId = organizationUnitId,
            IsActive = false, EntraObjectId = null, MustChangePassword = true
        };
        user.UpdatePersonnel(employeeNumber, email, displayName, organizationUnitId, extension, workLocation, requiresReview);
        return user;
    }

    public void UpdatePersonnel(string employeeNumber, string email, string displayName,
        Guid organizationUnitId, string? extension, string? workLocation, bool requiresReview)
    {
        var number = Required(employeeNumber, 30);
        if (EmployeeNumber is not null && EmployeeNumber != number)
            throw new InvalidOperationException("員工編號已建立，不能由匯入變更。");
        EmployeeNumber = number;
        Email = Required(email, 256).ToUpperInvariant();
        DisplayName = Required(displayName, 100);
        OrganizationUnitId = organizationUnitId;
        Extension = Optional(extension, 30);
        WorkLocation = Optional(workLocation, 100);
        if (PersonnelReviewRequired != requiresReview) AuthenticationVersion = Guid.NewGuid();
        PersonnelReviewRequired = requiresReview;
    }

    public void BindIdentity(string objectId)
    {
        if (PersonnelReviewRequired) throw new InvalidOperationException("人員資料仍待確認，不能配對帳號。");
        if (!Guid.TryParse(objectId, out var parsed) || parsed == Guid.Empty)
            throw new ArgumentException("Entra Object ID 必須是非空 GUID。");
        if (EntraObjectId is not null) throw new InvalidOperationException("此人員已有帳號綁定，不能直接取代。");
        EntraObjectId = parsed.ToString();
    }

    public void UpdatePersonnelByAdministrator(string employeeNumber, string email, string displayName,
        Guid organizationUnitId, string? extension, string? workLocation, bool requiresReview)
    {
        var number = Required(employeeNumber, 30);
        if (EmployeeNumber != number)
        {
            if (!PersonnelReviewRequired || IsActive || IsSystemAdministrator || PasswordHash is not null || EntraObjectId is not null)
                throw new InvalidOperationException("只有待確認、未啟用且尚未建立登入身分的人員可更正員工編號。");
            EmployeeNumber = number;
            AuthenticationVersion = Guid.NewGuid();
            ResetFailedLocalLogin();
        }
        UpdatePersonnel(number, email, displayName, organizationUnitId, extension, workLocation, requiresReview);
    }

    private static string Required(string value, int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim();
        return normalized.Length <= maxLength ? normalized : throw new ArgumentException("人員欄位超過長度限制。");
    }

    private static string? Optional(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, maxLength);
}

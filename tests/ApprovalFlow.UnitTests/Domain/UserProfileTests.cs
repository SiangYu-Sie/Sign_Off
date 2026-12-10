using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class UserProfileTests
{
    [Fact]
    public void CredentialAndAccountChangesInvalidateOldAuthenticationVersions()
    {
        var user = UserProfile.CreateUnpaired("100001", "a@example.com", "同仁", Guid.NewGuid(), null, null, false);
        var initial = user.AuthenticationVersion;
        user.SetLocalPasswordHash("hash");
        Assert.NotEqual(initial, user.AuthenticationVersion);
        var loggedIn = user.AuthenticationVersion;
        user.ResetLocalPassword();
        Assert.NotEqual(loggedIn, user.AuthenticationVersion);
        user.SetLocalPasswordHash("new-hash");
        var replacementLogin = user.AuthenticationVersion;
        user.Activate(); user.Deactivate(); user.Activate();
        Assert.NotEqual(replacementLogin, user.AuthenticationVersion);
        var active = user.AuthenticationVersion;
        user.UpdatePersonnel("100001", "a@example.com", "同仁", user.OrganizationUnitId, null, null, true);
        Assert.NotEqual(active, user.AuthenticationVersion);
    }

    [Fact]
    public void UnchangedPersonnelImportPreservesAuthenticationVersion()
    {
        var user = UserProfile.CreateUnpaired("100001", "a@example.com", "同仁", Guid.NewGuid(), null, null, false);
        user.SetLocalPasswordHash("hash");
        var version = user.AuthenticationVersion;
        user.UpdatePersonnel("100001", "a@example.com", "同仁", user.OrganizationUnitId, null, null, false);
        Assert.Equal(version, user.AuthenticationVersion);
    }

    [Fact]
    public void SynchronizeIdentity_NormalizesEmailAndUpdatesClaims()
    {
        var user = new UserProfile(
            "same-oid",
            "old@example.com",
            "舊姓名",
            Guid.NewGuid());

        user.SynchronizeIdentity("same-oid", " User@Example.com ", "新姓名");

        Assert.Equal("same-oid", user.EntraObjectId);
        Assert.Equal("USER@EXAMPLE.COM", user.Email);
        Assert.Equal("新姓名", user.DisplayName);
    }

    [Fact]
    public void AssignManager_RejectsSelfReference()
    {
        var user = new UserProfile(
            "oid",
            "user@example.com",
            "使用者",
            Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => user.AssignManager(user.Id));
    }

    [Fact]
    public void ActivateAndDeactivate_ChangeAccountStatus()
    {
        var user = new UserProfile(
            "oid",
            "user@example.com",
            "使用者",
            Guid.NewGuid());

        user.Deactivate();
        Assert.False(user.IsActive);

        user.Activate();
        Assert.True(user.IsActive);
    }

    [Fact]
    public void ImportedPersonnel_StaysInactiveUntilExplicitlyActivatedForLocalLogin()
    {
        var user = UserProfile.CreateUnpaired("100001", "a@example.com", "同仁", Guid.NewGuid(), "KH", "桃園", false);
        Assert.Null(user.EntraObjectId);
        Assert.False(user.IsActive);
        Assert.Equal("100001", user.EmployeeNumber);
        user.Activate();
        Assert.True(user.IsActive);
        Assert.Throws<InvalidOperationException>(() => user.SynchronizeIdentity(Guid.NewGuid().ToString(), "a@example.com", "同仁"));
    }

    [Fact]
    public void ExplicitBinding_RequiresConfirmedDataAndDoesNotActivateAccount()
    {
        var user = UserProfile.CreateUnpaired("100001", "a@example.com", "同仁", Guid.NewGuid(), null, null, false);
        var objectId = Guid.NewGuid().ToString();
        user.BindIdentity(objectId);
        Assert.False(user.IsActive);
        user.Activate();
        Assert.True(user.IsActive);
        Assert.Throws<InvalidOperationException>(() => user.BindIdentity(Guid.NewGuid().ToString()));
        Assert.Throws<InvalidOperationException>(() => user.SynchronizeIdentity(Guid.NewGuid().ToString(), "a@example.com", "同仁"));
        var pending = UserProfile.CreateUnpaired("99008", "b@example.com", "待確認", Guid.NewGuid(), null, null, true);
        Assert.Throws<InvalidOperationException>(() => pending.BindIdentity(Guid.NewGuid().ToString()));
        Assert.Throws<InvalidOperationException>(() => pending.UpdatePersonnel("099008", "b@example.com", "待確認", Guid.NewGuid(), null, null, false));
    }

    [Fact]
    public void BootstrappedAdministratorMustSetPasswordBeforeNormalUse()
    {
        var user = UserProfile.CreateUnpaired("112011", "admin@example.com", "管理員", Guid.NewGuid(), null, null, false);

        user.BootstrapLocalAdministrator();

        Assert.True(user.IsActive);
        Assert.True(user.IsSystemAdministrator);
        Assert.Null(user.PasswordHash);
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public void SettingPasswordClearsFirstLoginAndLockoutState()
    {
        var user = UserProfile.CreateUnpaired("100001", "user@example.com", "同仁", Guid.NewGuid(), null, null, false);
        user.RecordFailedLocalLogin(DateTime.UtcNow);
        user.SetLocalPasswordHash("hashed-value");

        Assert.Equal("hashed-value", user.PasswordHash);
        Assert.False(user.MustChangePassword);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LocalLoginLockedUntilUtc);
    }

    [Fact]
    public void HumanResourcesRoleRequiresAnActiveReadyAccountAndRevokesExistingSessions()
    {
        var user = UserProfile.CreateUnpaired("100002", "hr@example.com", "人資", Guid.NewGuid(), null, null, false);
        Assert.Throws<InvalidOperationException>(() => user.UpdateHumanResourcesRole(true));
        user.Activate();
        var beforePassword = user.AuthenticationVersion;
        Assert.Throws<InvalidOperationException>(() => user.UpdateHumanResourcesRole(true));
        user.SetLocalPasswordHash("hash");
        var beforeGrant = user.AuthenticationVersion;

        user.UpdateHumanResourcesRole(true);

        Assert.True(user.IsHumanResources);
        Assert.NotEqual(beforeGrant, user.AuthenticationVersion);
        var beforeRevoke = user.AuthenticationVersion;
        user.UpdateHumanResourcesRole(false);
        Assert.False(user.IsHumanResources);
        Assert.NotEqual(beforeRevoke, user.AuthenticationVersion);
        Assert.NotEqual(beforePassword, beforeGrant);
    }
}

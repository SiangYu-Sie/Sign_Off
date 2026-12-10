using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Security;

public sealed class ProvisionedHumanResourcesRequirement : IAuthorizationRequirement;

public sealed class ProvisionedHumanResourcesHandler(ApprovalFlowDbContext db)
    : AuthorizationHandler<ProvisionedHumanResourcesRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        ProvisionedHumanResourcesRequirement requirement)
    {
        var userId = context.User.GetUserProfileId();
        if (userId is null) return;
        var hasRole = context.User.IsInRole(AuthorizationPolicies.AdministratorRole)
            || context.User.IsInRole(AuthorizationPolicies.HumanResourcesRole);
        if (hasRole && await db.Users.AsNoTracking().AnyAsync(x =>
            x.Id == userId && x.IsActive && !x.IsOffboarded && !x.PersonnelReviewRequired
                && !x.MustChangePassword && x.PasswordHash != null
                && (x.IsSystemAdministrator || x.IsHumanResources)))
            context.Succeed(requirement);
    }
}

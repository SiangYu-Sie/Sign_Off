using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Security;

public sealed class ProvisionedAdministratorRequirement : IAuthorizationRequirement;

public sealed class ProvisionedAdministratorHandler(ApprovalFlowDbContext db)
    : AuthorizationHandler<ProvisionedAdministratorRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        ProvisionedAdministratorRequirement requirement)
    {
        var userId = context.User.GetUserProfileId();
        if (userId is not null && await db.Users.AsNoTracking().AnyAsync(x =>
            x.Id == userId && x.IsActive && !x.PersonnelReviewRequired && x.IsSystemAdministrator
                && !x.MustChangePassword && x.PasswordHash != null))
            context.Succeed(requirement);
    }
}

using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal static class EndpointUserResolver
{
    public static async Task<UserProfile?> FindCurrentUserAsync(
        HttpContext httpContext,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var userId = httpContext.User.GetUserProfileId();
        if (userId is null)
        {
            return null;
        }

        return await dbContext.Users
            .Include(x => x.OrganizationUnit)
            .SingleOrDefaultAsync(
                x => x.Id == userId && x.IsActive && !x.PersonnelReviewRequired
                    && !x.MustChangePassword && x.PasswordHash != null,
                cancellationToken);
    }
}

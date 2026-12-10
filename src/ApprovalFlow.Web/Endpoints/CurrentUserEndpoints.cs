using ApprovalFlow.Contracts;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class CurrentUserEndpoints
{
    public static IEndpointRouteBuilder MapCurrentUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/me", async (
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.GetUserProfileId();
            if (userId is null) return Results.Unauthorized();
            var user = await dbContext.Users
                .Include(x => x.OrganizationUnit)
                .Include(x => x.Manager)
                .SingleOrDefaultAsync(
                    x => x.Id == userId,
                    cancellationToken);

            if (user is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "帳號尚未開通",
                    detail: "請聯絡系統管理員確認人員資料與帳號狀態。");
            }

            if (!user.IsActive || user.PersonnelReviewRequired || user.MustChangePassword || user.PasswordHash is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "帳號已停用");
            }

            return Results.Ok(new CurrentUserResponse(
                user.Id,
                user.EntraObjectId,
                user.Email,
                user.DisplayName,
                user.OrganizationUnitId,
                user.OrganizationUnit.Name,
                user.ManagerId,
                user.Manager?.DisplayName,
                user.IsSystemAdministrator,
                user.EmployeeNumber,
                user.IsHumanResources));
        }).RequireAuthorization();

        return endpoints;
    }
}

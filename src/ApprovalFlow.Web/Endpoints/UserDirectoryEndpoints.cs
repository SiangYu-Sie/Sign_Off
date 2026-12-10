using ApprovalFlow.Application.Users;
using ApprovalFlow.Contracts;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class UserDirectoryEndpoints
{
    public static IEndpointRouteBuilder MapUserDirectoryEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/users/directory", async (
            Guid? id,
            string? keyword,
            int? limit,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var currentUser = await EndpointUserResolver.FindCurrentUserAsync(
                httpContext,
                dbContext,
                cancellationToken);
            if (currentUser is null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "帳號尚未建立或已停用");
            }

            if (!UserDirectoryQuery.TryCreate(
                    keyword,
                    limit,
                    out var filter,
                    out var errorMessage))
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["keyword"] = [errorMessage!]
                    },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var query = dbContext.Users
                .AsNoTracking()
                .Where(x => x.IsActive && !x.PersonnelReviewRequired && x.Id != currentUser.Id);
            if (id is not null)
            {
                query = query.Where(x => x.Id == id);
            }
            else if (filter!.Keyword is not null)
            {
                var value = filter.Keyword;
                query = query.Where(x =>
                    x.DisplayName.Contains(value)
                    || x.Email.Contains(value)
                    || x.OrganizationUnit.Name.Contains(value));
            }

            var users = await query
                .OrderByDescending(x =>
                    x.OrganizationUnitId == currentUser.OrganizationUnitId)
                .ThenBy(x => x.DisplayName)
                .Take(filter!.Limit)
                .Select(x => new DirectoryUserResponse(
                    x.Id,
                    x.DisplayName,
                    x.Email,
                    x.OrganizationUnitId,
                    x.OrganizationUnit.Name))
                .ToListAsync(cancellationToken);

            return Results.Ok(users);
        }).RequireAuthorization();

        return endpoints;
    }
}

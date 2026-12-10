using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class PersonnelAdministrationEndpoints
{
    public static IEndpointRouteBuilder MapPersonnelAdministrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin").RequireAuthorization(AuthorizationPolicies.Administrator);
        group.AddEndpointFilter(async (context, next) =>
        {
            try { return await next(context); }
            catch (DbUpdateConcurrencyException)
            {
                return ConcurrencyResponses.Conflict();
            }
            catch (DbUpdateException)
            { return Results.Conflict(new { message = "資料存在重複或關聯衝突，請重新載入並確認。" }); }
            catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number == 1205)
            { return ConcurrencyResponses.Conflict(); }
        });
        PersonnelProfileEndpoints.MapProfiles(group);
        PersonnelOffboardingEndpoints.MapOffboarding(group);

        group.MapPut("/organization-units/{id:guid}/manager", async (Guid id, UpdateUserManagerRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var unit = await db.OrganizationUnits.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (unit is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, unit.RowVersion);
            if (versionError is not null) return versionError;
            if (body.ManagerId is not null && !await db.Users.AnyAsync(x => x.Id == body.ManagerId
                && !x.PersonnelReviewRequired && !x.IsOffboarded && (x.IsActive || x.EntraObjectId == null), cancellationToken))
                return Results.Problem(statusCode: 422, title: "主管不存在、已停用或人員資料尚待確認。");
            var previousManagerId = unit.ManagerId;
            unit.AssignManager(body.ManagerId);
            await AuditLogWriter.AddAsync(db, context, "OrganizationUnit.ManagerChanged", nameof(OrganizationUnit),
                unit.Id.ToString(), new { previousManagerId, currentManagerId = unit.ManagerId }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/users/{id:guid}/identity", async (Guid id, BindUserIdentityRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, user.RowVersion);
            if (versionError is not null) return versionError;
            if (!Guid.TryParse(body.EntraObjectId, out var objectId) || objectId == Guid.Empty)
                return Results.Problem(statusCode: 422, title: "請提供有效的 Entra Object ID。");
            var normalized = objectId.ToString();
            if (user.PersonnelReviewRequired || user.EntraObjectId is not null)
                return Results.Conflict(new { message = "人員資料待確認或已有身分綁定，不能直接配對。" });
            if (await db.Users.AnyAsync(x => x.EntraObjectId == normalized, cancellationToken))
                return Results.Conflict(new { message = "此 Entra Object ID 已綁定其他人員。" });
            user.BindIdentity(normalized);
            await AuditLogWriter.AddAsync(db, context, "UserProfile.IdentityBound", nameof(UserProfile),
                user.Id.ToString(), new { user.EntraObjectId, user.EmployeeNumber }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/users/{id:guid}/reset-password", async (Guid id, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, user.RowVersion);
            if (versionError is not null) return versionError;
            if (user.EmployeeNumber is null || user.PersonnelReviewRequired)
                return Results.Problem(statusCode: 422, title: "人員資料尚未確認，不能重設登入密碼。");
            user.ResetLocalPassword();
            await AuditLogWriter.AddAsync(db, context, "UserProfile.PasswordReset", nameof(UserProfile),
                user.Id.ToString(), new { user.EmployeeNumber }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapPut("/users/{id:guid}/human-resources-role", async (Guid id,
            UpdateHumanResourcesRoleRequest body, HttpContext context, ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, user.RowVersion);
            if (versionError is not null) return versionError;
            if (string.IsNullOrWhiteSpace(body.ChangeReason) || body.ChangeReason.Trim().Length > 500)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                { ["changeReason"] = ["變更原因必填且最多 500 個字元。"] },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            var previous = user.IsHumanResources;
            try { user.UpdateHumanResourcesRole(body.IsHumanResources); }
            catch (InvalidOperationException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["isHumanResources"] = [exception.Message] },
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            if (previous == user.IsHumanResources) return Results.NoContent();
            await AuditLogWriter.AddAsync(db, context, "UserProfile.HumanResourcesRoleChanged", nameof(UserProfile),
                user.Id.ToString(), new { previous, current = user.IsHumanResources, user.EmployeeNumber,
                    changeReason = body.ChangeReason.Trim() }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });
        return endpoints;
    }
}

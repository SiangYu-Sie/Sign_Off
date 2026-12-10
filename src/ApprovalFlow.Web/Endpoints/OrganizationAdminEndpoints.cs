using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class OrganizationAdminEndpoints
{
    public static IEndpointRouteBuilder MapOrganizationAdminEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin")
            .RequireAuthorization(AuthorizationPolicies.Administrator);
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
            { return Results.Conflict(new { message = "同時有其他管理操作，請重新載入後再試。" }); }
        });

        group.MapGet("/organization-units", async (
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var units = await dbContext.OrganizationUnits
                .AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new OrganizationUnitResponse(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.ParentId,
                    x.ManagerId,
                    x.Manager == null ? null : x.Manager.DisplayName,
                    x.StructureReviewRequired,
                    Convert.ToBase64String(x.RowVersion)))
                .ToListAsync(cancellationToken);

            return Results.Ok(units);
        });

        group.MapPost("/organization-units", async (
            CreateOrganizationUnitRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var error = await ValidateOrganizationUnitAsync(
                request.Code,
                request.Name,
                request.ParentId,
                request.ManagerId,
                null,
                dbContext,
                cancellationToken);
            if (error is not null)
            {
                return error;
            }

            var unit = new OrganizationUnit(
                request.Code,
                request.Name,
                request.ParentId,
                request.ManagerId);
            unit.SetStructureReviewRequired(request.StructureReviewRequired);
            dbContext.OrganizationUnits.Add(unit);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "OrganizationUnit.Created",
                nameof(OrganizationUnit),
                unit.Id.ToString(),
                new
                {
                    unit.Code,
                    unit.Name,
                    unit.ParentId,
                    unit.ManagerId,
                    unit.StructureReviewRequired
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/admin/organization-units/{unit.Id}",
                new OrganizationUnitResponse(
                    unit.Id,
                    unit.Code,
                    unit.Name,
                    unit.ParentId,
                    unit.ManagerId,
                    null, unit.StructureReviewRequired, Convert.ToBase64String(unit.RowVersion)));
        });

        group.MapPut("/organization-units/{id:guid}", async (
            Guid id,
            UpdateOrganizationUnitRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var unit = await dbContext.OrganizationUnits
                .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (unit is null)
            {
                return Results.NotFound();
            }
            var versionError = AdministrationVersion.Validate(httpContext.Request, unit.RowVersion);
            if (versionError is not null) return versionError;
            var reviewRequired = request.StructureReviewRequired ?? unit.StructureReviewRequired;
            if ((request.ReviewNote?.Trim().Length ?? 0) > 500)
                return ValidationProblem("reviewNote", "審核說明最多 500 字元。");
            if (reviewRequired != unit.StructureReviewRequired && string.IsNullOrWhiteSpace(request.ReviewNote))
                return ValidationProblem("reviewNote", "變更部門確認狀態時，請填寫行政歸屬的確認說明。");

            var error = await ValidateOrganizationUnitAsync(
                request.Code,
                request.Name,
                request.ParentId,
                request.ManagerId,
                id,
                dbContext,
                cancellationToken);
            if (error is not null)
            {
                return error;
            }

            var previous = new
            {
                unit.Code,
                unit.Name,
                unit.ParentId,
                unit.ManagerId,
                unit.StructureReviewRequired
            };
            unit.Update(request.Code, request.Name, request.ParentId, request.ManagerId);
            unit.SetStructureReviewRequired(reviewRequired);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "OrganizationUnit.Updated",
                nameof(OrganizationUnit),
                unit.Id.ToString(),
                new
                {
                    previous,
                    current = new
                    {
                        unit.Code,
                        unit.Name,
                        unit.ParentId,
                        unit.ManagerId,
                        unit.StructureReviewRequired
                    },
                    reviewNote = request.ReviewNote?.Trim()
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapGet("/users", async (
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var users = await dbContext.Users
                .AsNoTracking()
                .OrderBy(x => x.OrganizationUnit.Code)
                .ThenBy(x => x.DisplayName)
                .Select(x => new UserDirectoryResponse(
                    x.Id,
                    x.EntraObjectId,
                    x.Email,
                    x.DisplayName,
                    x.OrganizationUnitId,
                    x.OrganizationUnit.Name,
                    x.ManagerId,
                    x.Manager == null ? null : x.Manager.DisplayName,
                    x.IsActive,
                    x.EmployeeNumber,
                    x.Extension,
                    x.WorkLocation,
                    x.PersonnelReviewRequired,
                    Convert.ToBase64String(x.RowVersion),
                    x.PasswordHash == null || x.MustChangePassword,
                    x.IsSystemAdministrator, x.IsOffboarded, x.IsHumanResources))
                .ToListAsync(cancellationToken);

            return Results.Ok(users);
        });

        group.MapPost("/users", async (
            CreateUserRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.EntraObjectId)
                || string.IsNullOrWhiteSpace(request.Email)
                || string.IsNullOrWhiteSpace(request.DisplayName))
            {
                return ValidationProblem("entraObjectId", "Entra Object ID、Email 與姓名皆為必填。");
            }

            if (!await dbContext.OrganizationUnits.AnyAsync(
                    x => x.Id == request.OrganizationUnitId,
                    cancellationToken))
            {
                return ValidationProblem("organizationUnitId", "指定的部門不存在。");
            }

            if (request.ManagerId is not null
                && !await dbContext.Users.AnyAsync(
                    x => x.Id == request.ManagerId && x.IsActive,
                    cancellationToken))
            {
                return ValidationProblem("managerId", "指定的主管不存在或已停用。");
            }

            var normalizedEmail = request.Email.Trim().ToUpperInvariant();
            var duplicate = await dbContext.Users.AnyAsync(
                x => x.EntraObjectId == request.EntraObjectId.Trim()
                    || x.Email == normalizedEmail,
                cancellationToken);
            if (duplicate)
            {
                return Results.Conflict(new { message = "Entra Object ID 或 Email 已存在。" });
            }

            var user = new UserProfile(
                request.EntraObjectId,
                request.Email,
                request.DisplayName,
                request.OrganizationUnitId,
                request.ManagerId);
            dbContext.Users.Add(user);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "UserProfile.Created",
                nameof(UserProfile),
                user.Id.ToString(),
                new
                {
                    user.OrganizationUnitId,
                    user.ManagerId,
                    user.IsActive
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.Created($"/api/admin/users/{user.Id}", new { user.Id });
        });

        group.MapPut("/users/{id:guid}/manager", async (
            Guid id,
            UpdateUserManagerRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var user = await dbContext.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null)
            {
                return Results.NotFound();
            }

            var versionError = AdministrationVersion.Validate(httpContext.Request, user.RowVersion);
            if (versionError is not null) return versionError;

            if (request.ManagerId == id)
            {
                return ValidationProblem("managerId", "使用者不能是自己的主管。");
            }

            if (request.ManagerId is not null)
            {
                var managerExists = await dbContext.Users.AnyAsync(
                    x => x.Id == request.ManagerId && !x.PersonnelReviewRequired && !x.IsOffboarded
                        && (x.IsActive || x.EntraObjectId == null),
                    cancellationToken);
                if (!managerExists)
                {
                    return ValidationProblem("managerId", "指定的主管不存在或已停用。");
                }

                if (await WouldCreateManagerCycleAsync(
                        id,
                        request.ManagerId.Value,
                        dbContext,
                        cancellationToken))
                {
                    return ValidationProblem("managerId", "主管設定會形成循環關係。");
                }
            }

            var previousManagerId = user.ManagerId;
            user.AssignManager(request.ManagerId);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "UserProfile.ManagerChanged",
                nameof(UserProfile),
                user.Id.ToString(),
                new
                {
                    previousManagerId,
                    currentManagerId = user.ManagerId
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapPut("/users/{id:guid}/organization", async (
            Guid id,
            UpdateUserOrganizationRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var user = await dbContext.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null)
            {
                return Results.NotFound();
            }
            var versionError = AdministrationVersion.Validate(httpContext.Request, user.RowVersion);
            if (versionError is not null) return versionError;

            var targetUnit = await dbContext.OrganizationUnits.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == request.OrganizationUnitId, cancellationToken);
            if (targetUnit is null)
            {
                return ValidationProblem("organizationUnitId", "指定的部門不存在。");
            }
            if (targetUnit.StructureReviewRequired && !user.PersonnelReviewRequired)
                return ValidationProblem("organizationUnitId", "請先確認部門行政歸屬，或將人員保留為待確認。");

            var previousOrganizationUnitId = user.OrganizationUnitId;
            user.MoveToOrganization(request.OrganizationUnitId);
            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "UserProfile.OrganizationChanged",
                nameof(UserProfile),
                user.Id.ToString(),
                new
                {
                    previousOrganizationUnitId,
                    currentOrganizationUnitId = user.OrganizationUnitId
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapPut("/users/{id:guid}/status", async (
            Guid id,
            UpdateUserStatusRequest request,
            HttpContext httpContext,
            ApprovalFlowDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var user = await dbContext.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null)
            {
                return Results.NotFound();
            }

            var versionError = AdministrationVersion.Validate(httpContext.Request, user.RowVersion);
            if (versionError is not null) return versionError;
            var previousIsActive = user.IsActive;
              if (!request.IsActive && user.Id == httpContext.User.GetUserProfileId())
                return ValidationProblem("isActive", "不能停用目前正在操作的管理員帳號。");
              if (request.IsActive && (user.EmployeeNumber is null || user.PersonnelReviewRequired))
                  return ValidationProblem("isActive", "請先確認人員資料與員工編號，再啟用人員。");
            if (request.IsActive)
            {
                user.Activate();
            }
            else
            {
                return Results.Problem(statusCode: 409, title: "請先盤點待辦與主管引用，再使用停用與交接功能。",
                    extensions: new Dictionary<string, object?> { ["code"] = "deactivation_review_required" });
            }

            await AuditLogWriter.AddAsync(
                dbContext,
                httpContext,
                "UserProfile.StatusChanged",
                nameof(UserProfile),
                user.Id.ToString(),
                new
                {
                    previousIsActive,
                    currentIsActive = user.IsActive
                },
                DateTime.UtcNow,
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static async Task<IResult?> ValidateOrganizationUnitAsync(
        string code,
        string name,
        Guid? parentId,
        Guid? managerId,
        Guid? currentId,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return ValidationProblem("code", "部門代碼與名稱皆為必填。");
        }
        if (code.Trim().Length > 30 || name.Trim().Length > 100)
            return ValidationProblem("organizationUnit", "部門代碼最多 30 字元，名稱最多 100 字元。");

        var normalizedCode = code.Trim();
        if (await dbContext.OrganizationUnits.AnyAsync(
                x => x.Code == normalizedCode && x.Id != currentId,
                cancellationToken))
        {
            return Results.Conflict(new { message = "部門代碼已存在。" });
        }

        if (parentId is null)
        {
            return await ValidateDepartmentManagerAsync(managerId, dbContext, cancellationToken);
        }

        if (parentId == currentId)
        {
            return ValidationProblem("parentId", "部門不能是自己的上層部門。");
        }

        if (!await dbContext.OrganizationUnits.AnyAsync(
                x => x.Id == parentId,
                cancellationToken))
        {
            return ValidationProblem("parentId", "指定的上層部門不存在。");
        }

        if (await WouldCreateOrganizationCycleAsync(
                currentId ?? Guid.Empty,
                parentId.Value,
                dbContext,
                cancellationToken))
        {
            return ValidationProblem("parentId", "上層部門設定會形成循環關係。");
        }

        return await ValidateDepartmentManagerAsync(managerId, dbContext, cancellationToken);
    }

    private static async Task<IResult?> ValidateDepartmentManagerAsync(
        Guid? managerId,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (managerId is null)
        {
            return null;
        }

        return await dbContext.Users.AnyAsync(
            x => x.Id == managerId && !x.PersonnelReviewRequired && !x.IsOffboarded && (x.IsActive || x.EntraObjectId == null),
            cancellationToken)
            ? null
            : ValidationProblem("managerId", "指定的部門主管不存在或已停用。");
    }

    private static async Task<bool> WouldCreateOrganizationCycleAsync(
        Guid unitId,
        Guid candidateParentId,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var current = candidateParentId;
        var visited = new HashSet<Guid>();
        while (true)
        {
            if (current == unitId || !visited.Add(current))
            {
                return true;
            }

            var parent = await dbContext.OrganizationUnits
                .Where(x => x.Id == current)
                .Select(x => x.ParentId)
                .SingleAsync(cancellationToken);
            if (parent is null)
            {
                return false;
            }

            current = parent.Value;
        }
    }

    private static async Task<bool> WouldCreateManagerCycleAsync(
        Guid userId,
        Guid candidateManagerId,
        ApprovalFlowDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var current = candidateManagerId;
        var visited = new HashSet<Guid>();
        while (true)
        {
            if (current == userId || !visited.Add(current))
            {
                return true;
            }

            var manager = await dbContext.Users
                .Where(x => x.Id == current)
                .Select(x => x.ManagerId)
                .SingleAsync(cancellationToken);
            if (manager is null)
            {
                return false;
            }

            current = manager.Value;
        }
    }

    private static IResult ValidationProblem(string key, string message) =>
        Results.ValidationProblem(
            new Dictionary<string, string[]> { [key] = [message] },
            statusCode: StatusCodes.Status422UnprocessableEntity);
}

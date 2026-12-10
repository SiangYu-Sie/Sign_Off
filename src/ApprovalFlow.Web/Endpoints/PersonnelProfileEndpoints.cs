using System.Net.Mail;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

internal static class PersonnelProfileEndpoints
{
    public static void MapProfiles(RouteGroupBuilder group)
    {
        group.MapPost("/users/local", async (SavePersonnelRequest body, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var error = await ValidateAsync(body, null, db, cancellationToken);
            if (error is not null) return error;
            var user = UserProfile.CreateUnpaired(body.EmployeeNumber, body.Email, body.DisplayName,
                body.OrganizationUnitId, body.Extension, body.WorkLocation, body.PersonnelReviewRequired);
            db.Users.Add(user);
            await AuditLogWriter.AddAsync(db, context, "UserProfile.Created", nameof(UserProfile), user.Id.ToString(),
                new { user.EmployeeNumber, user.OrganizationUnitId, user.PersonnelReviewRequired, user.IsActive },
                DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Created($"/api/admin/users/{user.Id}", new { user.Id, rowVersion = Convert.ToBase64String(user.RowVersion) });
        });

        group.MapPut("/users/{id:guid}", async (Guid id, SavePersonnelRequest body, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (user is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, user.RowVersion);
            if (versionError is not null) return versionError;
            var error = await ValidateAsync(body, id, db, cancellationToken);
            if (error is not null) return error;
            if (user.Id == context.User.GetUserProfileId() && body.PersonnelReviewRequired)
                return Problem("personnelReviewRequired", "不能將目前操作的管理員設為資料待確認。");
            var numberChanged = user.EmployeeNumber != body.EmployeeNumber.Trim();
            var reviewChanged = user.PersonnelReviewRequired != body.PersonnelReviewRequired;
            if ((numberChanged || reviewChanged) && string.IsNullOrWhiteSpace(body.ReviewNote))
                return Problem("reviewNote", "變更確認狀態或更正員工編號時，請填寫審核說明。");
            var previous = Snapshot(user);
            try
            {
                user.UpdatePersonnelByAdministrator(body.EmployeeNumber, body.Email, body.DisplayName,
                    body.OrganizationUnitId, body.Extension, body.WorkLocation, body.PersonnelReviewRequired);
            }
            catch (InvalidOperationException exception) { return Problem("employeeNumber", exception.Message); }
            await AuditLogWriter.AddAsync(db, context, "UserProfile.Updated", nameof(UserProfile), user.Id.ToString(),
                new { previous, current = Snapshot(user), reviewNote = body.ReviewNote?.Trim() }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });
    }

    private static object Snapshot(UserProfile user) => new
    {
        user.EmployeeNumber, user.Email, user.DisplayName, user.OrganizationUnitId,
        user.Extension, user.WorkLocation, user.PersonnelReviewRequired
    };

    private static async Task<IResult?> ValidateAsync(SavePersonnelRequest body, Guid? currentId,
        ApprovalFlowDbContext db, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.EmployeeNumber) || body.EmployeeNumber.Trim().Length > 30)
            return Problem("employeeNumber", "員工編號必填且最多 30 字元；前導零會保留。");
        if (string.IsNullOrWhiteSpace(body.DisplayName) || body.DisplayName.Trim().Length > 100)
            return Problem("displayName", "姓名必填且最多 100 字元。");
        if (string.IsNullOrWhiteSpace(body.Email) || body.Email.Trim().Length > 256
            || !MailAddress.TryCreate(body.Email.Trim(), out var email)
            || !string.Equals(email.Address, body.Email.Trim(), StringComparison.OrdinalIgnoreCase))
            return Problem("email", "請填寫有效 Email，最多 256 字元。");
        if ((body.Extension?.Trim().Length ?? 0) > 30 || (body.WorkLocation?.Trim().Length ?? 0) > 100
            || (body.ReviewNote?.Trim().Length ?? 0) > 500)
            return Problem("personnel", "分機最多 30 字元、工作地點最多 100 字元、審核說明最多 500 字元。");
        var number = body.EmployeeNumber.Trim();
        if (await db.Users.AnyAsync(x => x.Id != currentId && x.EmployeeNumber == number, cancellationToken))
            return Results.Conflict(new { message = "員工編號已存在，請確認是否為同一位人員。" });
        var unit = await db.OrganizationUnits.AsNoTracking().SingleOrDefaultAsync(x => x.Id == body.OrganizationUnitId, cancellationToken);
        if (unit is null) return Problem("organizationUnitId", "指定的部門不存在。");
        if (!body.PersonnelReviewRequired && unit.StructureReviewRequired)
            return Problem("organizationUnitId", "此部門行政歸屬尚待確認，請先完成部門確認，或將人員保留為待確認。");
        return null;
    }

    private static IResult Problem(string key, string message) => Results.ValidationProblem(
        new Dictionary<string, string[]> { [key] = [message] }, statusCode: StatusCodes.Status422UnprocessableEntity);
}

using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ApprovalFlow.Web.Security;

namespace ApprovalFlow.Web.Concurrency;

// Coordinate all API writers that can create, alter or retire personnel references.
// The session lock spans each endpoint's own transaction, including its validation reads.
internal sealed class PersonnelAssignmentMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ApprovalFlowDbContext db)
    {
        var path = context.Request.Path;
        var writesAssignments = !HttpMethods.IsGet(context.Request.Method)
            && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method)
            && (path.StartsWithSegments("/api/admin/users")
                || path.StartsWithSegments("/api/admin/organization-units")
                || path.StartsWithSegments("/api/admin/workflows")
                || path.StartsWithSegments("/api/admin/scheduled-proxies")
                || path.StartsWithSegments("/api/tasks")
                || path.StartsWithSegments("/api/requests"));
        if (!writesAssignments || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        if (db.Database.IsSqlite())
        {
            if (await ValidateActorAsync(context, db)) await next(context);
            return;
        }
        await db.Database.OpenConnectionAsync(context.RequestAborted);
        try
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync("""
                    DECLARE @result int;
                    EXEC @result = sys.sp_getapplock @Resource=N'ApprovalFlow:PersonnelAssignments',
                        @LockMode=N'Exclusive', @LockOwner=N'Session', @LockTimeout=10000;
                    IF @result < 0 THROW 51002, 'Personnel assignments are busy.', 1;
                    """, context.RequestAborted);
            }
            catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number == 51002)
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(new { code = "concurrency_conflict",
                    title = "人員指派正在更新，請重新載入後再操作。" }, context.RequestAborted);
                return;
            }
            // The request may have waited while another administrator revoked its session.
            if (!await ValidateActorAsync(context, db)) return;
            await next(context);
        }
        finally
        {
            try
            {
                // Cancellation can arrive after SQL acquired the lock but before Execute completes.
                // Inspect ownership even on failure so a pooled session cannot retain the lock.
                if (db.Database.GetDbConnection().State == System.Data.ConnectionState.Open)
                    await db.Database.ExecuteSqlRawAsync("""
                        IF APPLOCK_MODE(N'public', N'ApprovalFlow:PersonnelAssignments', N'Session') <> N'NoLock'
                            EXEC sys.sp_releaseapplock @Resource=N'ApprovalFlow:PersonnelAssignments', @LockOwner=N'Session';
                        """, CancellationToken.None);
            }
            finally { await db.Database.CloseConnectionAsync(); }
        }
    }
    private static async Task<bool> ValidateActorAsync(HttpContext context, ApprovalFlowDbContext db)
    {
        var actorId = context.User.GetUserProfileId();
        var versionText = context.User.FindFirst(LocalAccountSessionMiddleware.VersionClaim)?.Value;
        if (Guid.TryParse(versionText, out var version) && await db.Users.AsNoTracking().AnyAsync(x => x.Id == actorId && x.IsActive
            && !x.PersonnelReviewRequired && !x.MustChangePassword && x.PasswordHash != null
            && (!context.Request.Path.StartsWithSegments("/api/admin") || x.IsSystemAdministrator)
            && x.AuthenticationVersion == version, context.RequestAborted)) return true;
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { title = "登入狀態已失效，請重新登入。" }, context.RequestAborted);
        return false;
    }
}

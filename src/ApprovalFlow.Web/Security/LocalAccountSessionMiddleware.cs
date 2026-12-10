using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Security;

public sealed class LocalAccountSessionMiddleware(RequestDelegate next)
{
    public const string VersionClaim = "approvalflow:authentication-version";

    public async Task InvokeAsync(HttpContext context, ApprovalFlowDbContext db)
    {
        if (!context.Request.Path.StartsWithSegments("/api") || context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var userId = context.User.GetUserProfileId();
        var path = context.Request.Path.Value!.TrimEnd('/');
        var account = await db.Users.AsNoTracking().Where(x => x.Id == userId)
            .Select(x => new { x.IsActive, x.PersonnelReviewRequired, x.AuthenticationVersion,
                NeedsPassword = x.MustChangePassword || x.PasswordHash == null })
            .SingleOrDefaultAsync(context.RequestAborted);
        var setupOnly = context.User.HasClaim("approvalflow", "password-change-required");
        if (account is null || !account.IsActive || account.PersonnelReviewRequired
            || !Guid.TryParse(context.User.FindFirst(VersionClaim)?.Value, out var version)
            || account.AuthenticationVersion != version || account.NeedsPassword != setupOnly)
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            context.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
            if (new[] { "/api/auth/csrf", "/api/auth/session", "/api/auth/login", "/api/auth/logout" }
                .Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { title = "登入狀態已失效，請重新登入。" });
            return;
        }

        var allowedDuringSetup = new[] { "/api/auth/change-password", "/api/auth/logout", "/api/auth/session", "/api/auth/csrf" }
            .Contains(path, StringComparer.OrdinalIgnoreCase);
        if (setupOnly && !allowedDuringSetup)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { title = "請先設定首次登入密碼。" });
            return;
        }
        await next(context);
    }
}

using System.Security.Claims;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class LocalAuthenticationEndpoints
{
    public static IEndpointRouteBuilder MapLocalAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth");

        group.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { token = tokens.RequestToken });
        }).AllowAnonymous();

        group.MapGet("/session", (HttpContext context) =>
        {
            var userId = context.User.GetUserProfileId();
            return Results.Ok(new
            {
                authenticated = userId is not null,
                requiresPasswordChange = context.User.HasClaim("approvalflow", "password-change-required")
            });
        }).AllowAnonymous();

        group.MapPost("/login", async (
            LocalLoginRequest request,
            HttpContext context,
            ApprovalFlowDbContext db,
            IPasswordHasher<UserProfile> passwordHasher,
            CancellationToken cancellationToken) =>
        {
            var employeeNumber = request.EmployeeNumber?.Trim();
            var user = string.IsNullOrWhiteSpace(employeeNumber) ? null : await db.Users
                .SingleOrDefaultAsync(x => x.EmployeeNumber == employeeNumber, cancellationToken);
            if (user is null || !user.IsActive || user.PersonnelReviewRequired
                || user.LocalLoginLockedUntilUtc > DateTime.UtcNow)
                return Results.Unauthorized();

            var firstLogin = user.PasswordHash is null;
            if (firstLogin)
            {
                if (!string.IsNullOrEmpty(request.Password))
                {
                    user.RecordFailedLocalLogin(DateTime.UtcNow);
                    await db.SaveChangesAsync(cancellationToken);
                    return Results.Unauthorized();
                }
            }
            else
            {
                var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash!, request.Password ?? string.Empty);
                if (verification == PasswordVerificationResult.Failed)
                {
                    user.RecordFailedLocalLogin(DateTime.UtcNow);
                    await db.SaveChangesAsync(cancellationToken);
                    return Results.Unauthorized();
                }
                if (verification == PasswordVerificationResult.SuccessRehashNeeded)
                    user.SetLocalPasswordHash(passwordHasher.HashPassword(user, request.Password ?? string.Empty));
            }

            user.ResetFailedLocalLogin();
            await db.SaveChangesAsync(cancellationToken);
            await IssueCookieAsync(context, user, firstLogin);
            return Results.Ok(new { requiresPasswordChange = firstLogin || user.MustChangePassword });
        }).AllowAnonymous().RequireRateLimiting("local-login");

        group.MapPost("/change-password", async (
            FirstPasswordRequest request,
            HttpContext context,
            ApprovalFlowDbContext db,
            IPasswordHasher<UserProfile> passwordHasher,
            CancellationToken cancellationToken) =>
        {
            if (!context.User.HasClaim("approvalflow", "password-change-required"))
                return Results.Forbid();
            var userId = context.User.GetUserProfileId();
            var user = userId is null ? null : await db.Users.SingleOrDefaultAsync(
                x => x.Id == userId && x.IsActive && !x.PersonnelReviewRequired, cancellationToken);
            if (user is null) return Results.Unauthorized();
            if (!user.MustChangePassword && user.PasswordHash is not null)
                return Results.Conflict(new { message = "首次登入密碼已設定，請重新登入。" });
            var password = request.NewPassword ?? string.Empty;
            if (password.Length < 12 || password.Length > 128
                || string.Equals(password, user.EmployeeNumber, StringComparison.OrdinalIgnoreCase))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["newPassword"] = ["密碼需為 12 至 128 個字元，且不能與員工編號相同。"]
                });
            if (!string.Equals(password, request.ConfirmPassword, StringComparison.Ordinal))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["confirmPassword"] = ["兩次輸入的密碼不一致。"]
                });

            user.SetLocalPasswordHash(passwordHasher.HashPassword(user, password));
            await AuditLogWriter.AddAsync(db, context, "UserProfile.InitialPasswordSet", nameof(UserProfile),
                user.Id.ToString(), new { user.EmployeeNumber }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await IssueCookieAsync(context, user, isFirstLogin: false);
            return Results.Ok(new { requiresPasswordChange = false });
        }).RequireAuthorization();

        group.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        }).AllowAnonymous();

        return endpoints;
    }

    private static async Task IssueCookieAsync(HttpContext context, UserProfile user, bool isFirstLogin)
    {
        var claims = new List<Claim>
        {
            new(LocalAccountSessionMiddleware.VersionClaim, user.AuthenticationVersion.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email)
        };
        if (user.IsSystemAdministrator) claims.Add(new Claim(ClaimTypes.Role, AuthorizationPolicies.AdministratorRole));
        if (user.IsHumanResources) claims.Add(new Claim(ClaimTypes.Role, AuthorizationPolicies.HumanResourcesRole));
        if (isFirstLogin || user.MustChangePassword) claims.Add(new Claim("approvalflow", "password-change-required"));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme,
            ClaimTypes.Name, ClaimTypes.Role);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = !isFirstLogin,
                ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(isFirstLogin ? 15 : 480)
            });
    }
}

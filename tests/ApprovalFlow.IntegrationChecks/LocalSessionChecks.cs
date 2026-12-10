using System.Net;
using System.Net.Http.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Endpoints;
using ApprovalFlow.Web.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class LocalSessionChecks
{
    public static async Task RunAsync(DbContextOptions<ApprovalFlowDbContext> options, Guid departmentId)
    {
        await using var db = new ApprovalFlowDbContext(options);
        var user = UserProfile.CreateUnpaired("SESSION-1", "session@example.com", "登入測試", departmentId, null, null, false);
        user.Activate(); db.Users.Add(user); await db.SaveChangesAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddDbContext<ApprovalFlowDbContext>(o => o.UseSqlServer(db.Database.GetConnectionString()));
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddScoped<IPasswordHasher<UserProfile>, PasswordHasher<UserProfile>>();
        builder.Services.AddAntiforgery();
        builder.Services.AddRateLimiter(o => o.AddFixedWindowLimiter("local-login", x =>
        { x.PermitLimit = 100; x.Window = TimeSpan.FromMinutes(1); }));
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseRouting(); app.UseRateLimiter(); app.UseAuthentication();
        app.UseMiddleware<LocalAccountSessionMiddleware>(); app.UseAuthorization();
        app.MapLocalAuthenticationEndpoints(); app.MapCurrentUserEndpoints();
        await app.StartAsync();
        HttpClient Client() => new(new HttpClientHandler { CookieContainer = new CookieContainer() })
            { BaseAddress = new Uri(app.Urls.Single()) };
        const string firstPassword = "Session-password-001";
        const string secondPassword = "Session-password-002";
        async Task Login(HttpClient client, string password) =>
            Check((await client.PostAsJsonAsync("/api/auth/login", new { employeeNumber = user.EmployeeNumber, password })).IsSuccessStatusCode, "Cookie login");
        async Task SetPassword(HttpClient client, string password) =>
            Check((await client.PostAsJsonAsync("/api/auth/change-password", new { newPassword = password, confirmPassword = password })).IsSuccessStatusCode, "Cookie first-password setup");
        using var original = Client(); using var staleSetup = Client(); using var replacement = Client();
        await Login(original, ""); await Login(staleSetup, "");
        Check((await original.GetAsync("/api/me")).StatusCode == HttpStatusCode.Forbidden, "Setup cookie cannot access application");
        await SetPassword(original, firstPassword);
        Check((await original.GetAsync("/api/me")).IsSuccessStatusCode, "Configured cookie can access application");
        Check((await staleSetup.PostAsJsonAsync("/api/auth/change-password", new
        { newPassword = secondPassword, confirmPassword = secondPassword })).StatusCode == HttpStatusCode.Unauthorized,
            "Old setup cookie cannot overwrite a configured password");

        await db.Entry(user).ReloadAsync(); user.ResetLocalPassword(); await db.SaveChangesAsync();
        await Login(replacement, ""); await SetPassword(replacement, secondPassword);
        Check((await original.GetAsync("/api/me")).StatusCode == HttpStatusCode.Unauthorized,
            "Password reset permanently invalidates old cookie even after a new password is set");
        Check((await replacement.GetAsync("/api/me")).IsSuccessStatusCode, "Replacement cookie works");
        await db.Entry(user).ReloadAsync(); user.Deactivate(); user.Activate(); await db.SaveChangesAsync();
        Check((await replacement.GetAsync("/api/auth/csrf")).IsSuccessStatusCode, "Expired cookie can obtain anonymous CSRF token");
        var anonymousSession = await replacement.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/auth/session");
        Check(!anonymousSession.GetProperty("authenticated").GetBoolean(), "Expired cookie becomes anonymous for sign-in page");
        Check((await replacement.GetAsync("/api/me")).StatusCode == HttpStatusCode.Unauthorized,
            "Reactivation does not revive old cookies");
        using var reviewed = Client(); await Login(reviewed, secondPassword);
        await db.Entry(user).ReloadAsync();
        user.UpdatePersonnel(user.EmployeeNumber!, user.Email, user.DisplayName, departmentId, null, null, true);
        await db.SaveChangesAsync();
        Check((await reviewed.GetAsync("/api/me")).StatusCode == HttpStatusCode.Unauthorized, "Pending personnel loses cookie access");
        using var denied = Client();
        Check((await denied.PostAsJsonAsync("/api/auth/login", new { employeeNumber = user.EmployeeNumber, password = secondPassword })).StatusCode == HttpStatusCode.Unauthorized,
            "Pending personnel cannot log in");
        await app.StopAsync();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"FAIL: {message}");
    }
}

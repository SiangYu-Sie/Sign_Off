using ApprovalFlow.Application.Abstractions;
using ApprovalFlow.Application.Leave;
using ApprovalFlow.Application.Routing;
using ApprovalFlow.Contracts;
using ApprovalFlow.Infrastructure;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Endpoints;
using ApprovalFlow.Web.Attachments;
using ApprovalFlow.Web.Notifications;
using ApprovalFlow.Web.Security;
using ApprovalFlow.Web.Concurrency;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using ApprovalFlow.Web.Deployment;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsProduction())
{
    var errors = ProductionConfiguration.Errors(builder.Configuration, builder.Environment.ContentRootPath);
    if (errors.Count != 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
    if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This production deployment profile requires Windows IIS and DPAPI.");
    var keyPath = builder.Configuration["DataProtection:KeyPath"]!;
    Directory.CreateDirectory(keyPath);
    builder.Services.AddDataProtection().SetApplicationName("ApprovalFlow.Production")
        .PersistKeysToFileSystem(new DirectoryInfo(keyPath)).ProtectKeysWithDpapi(protectToLocalMachine: true);
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyExceptionHandler>();
builder.Services.AddHealthChecks();
builder.Services.Configure<AntivirusOptions>(
    builder.Configuration.GetSection(AntivirusOptions.SectionName));
builder.Services.AddSingleton<
    ApprovalFlow.Infrastructure.Services.DevelopmentAntivirusScanner>();
builder.Services.AddSingleton<
    ApprovalFlow.Application.Attachments.IAntivirusScanner,
    ConfiguredAntivirusScanner>();
builder.Services.AddHostedService<AttachmentScanWorker>();
builder.Services.Configure<GraphEmailOptions>(
    builder.Configuration.GetSection(GraphEmailOptions.SectionName));
builder.Services.AddHttpClient();
builder.Services.AddSingleton<
    ApprovalFlow.Application.Notifications.IEmailSender,
    GraphEmailSender>();
builder.Services.AddHostedService<EmailNotificationWorker>();
builder.Services.AddScoped<ApprovalReminderScheduler>();
builder.Services.AddHostedService<ApprovalReminderWorker>();
builder.Services.AddSingleton<ApprovalRouteResolver>();
builder.Services.AddSingleton<BusinessHourCalculator>();
builder.Services.AddScoped<IPasswordHasher<ApprovalFlow.Domain.Entities.UserProfile>,
    PasswordHasher<ApprovalFlow.Domain.Entities.UserProfile>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "ApprovalFlow.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "ApprovalFlow.Csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("local-login", limiter =>
    {
        limiter.PermitLimit = 15;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
});
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ProvisionedAdministratorHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ProvisionedHumanResourcesHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthorizationPolicies.Administrator, policy =>
        policy.RequireRole(AuthorizationPolicies.AdministratorRole)
            .AddRequirements(new ProvisionedAdministratorRequirement()))
    .AddPolicy(AuthorizationPolicies.HumanResources, policy =>
        policy.RequireRole(AuthorizationPolicies.HumanResourcesRole, AuthorizationPolicies.AdministratorRole)
            .AddRequirements(new ProvisionedHumanResourcesRequirement()));

var databaseProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var useSqlite = databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);
if (useSqlite && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("SQLite is supported only for local Development.");
var connectionString = builder.Configuration.GetConnectionString(useSqlite ? "ApprovalFlowSqlite" : "ApprovalFlow")
    ?? throw new InvalidOperationException("The selected database connection string is required.");
if (useSqlite) connectionString = SqliteDevelopmentDatabase.ConnectionString(connectionString, builder.Environment.ContentRootPath);
var attachmentRootPath = builder.Configuration["Attachments:RootPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "attachments");
if (useSqlite) attachmentRootPath = builder.Configuration["Database:SqliteAttachmentsPath"]
    ?? Path.Combine(Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DataSource)!, "sqlite-attachments");
builder.Services.AddInfrastructure(connectionString, attachmentRootPath, databaseProvider);

var app = builder.Build();
var pkcs = typeof(System.Security.Cryptography.Pkcs.SignedCms).Assembly;
var pkcsVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(pkcs.Location).ProductVersion;
if (!Version.TryParse(pkcsVersion?.Split('+')[0], out var loadedVersion) || loadedVersion < new Version(10, 0, 13))
    throw new InvalidOperationException("The application must load System.Security.Cryptography.Pkcs 10.0.13 or newer.");
app.Logger.LogInformation("Loaded patched PKCS {Version} from {Path}.", pkcsVersion, pkcs.Location);
if (useSqlite && builder.Environment.IsDevelopment()) await SqliteDevelopmentDatabase.InitializeAsync(app.Services);
await AttendanceFormCatalogInitializer.InitializeAsync(app.Services);

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<LocalAccountSessionMiddleware>();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        if (!HttpMethods.IsGet(context.Request.Method)
            && !HttpMethods.IsHead(context.Request.Method)
            && !HttpMethods.IsOptions(context.Request.Method)
            && !HttpMethods.IsTrace(context.Request.Method))
        {
            try
            {
                await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { title = "要求驗證已失效，請重新載入頁面後重試。" });
                return;
            }
        }
    }
    await next();
});
app.UseAuthorization();
app.UseMiddleware<SqliteWriteMiddleware>();
app.UseMiddleware<ApprovalFlow.Web.Concurrency.PersonnelAssignmentMiddleware>();

app.MapHealthChecks("/health/live");

app.MapGet("/health/ready", async (
    ApprovalFlowDbContext dbContext,
    CancellationToken cancellationToken) =>
{
    var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { status = "ready", databaseProvider = dbContext.Database.IsSqlite() ? "SQLite" : "SQL Server" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/api/system/info", (
    IClock clock,
    IHostEnvironment environment) =>
{
    var version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown";
    return Results.Ok(new SystemInfoResponse(
        "ApprovalFlow",
        version,
        environment.EnvironmentName,
        clock.UtcNow));
});

app.MapGet("/api/request-types", () =>
    Results.Ok(new[]
    {
        new { code = "Leave", displayName = "請假申請" },
        new { code = "Purchase", displayName = "請購申請" },
        new { code = "Dynamic", displayName = "自訂表單" }
    })).RequireAuthorization();

app.MapCurrentUserEndpoints();
app.MapLocalAuthenticationEndpoints();
app.MapUserDirectoryEndpoints();
app.MapWorkflowEndpoints();
app.MapFormDesignerEndpoints();
app.MapOrganizationAdminEndpoints();
app.MapPersonnelAdministrationEndpoints();
app.MapLeaveRequestEndpoints();
app.MapAttendanceEndpoints();
app.MapAttendanceAdministrationEndpoints();
app.MapPurchaseRequestEndpoints();
app.MapDynamicFormRequestEndpoints();
app.MapAttachmentEndpoints();
app.MapSubmitRequestEndpoints();
app.MapRequestLifecycleEndpoints();
app.MapMyRequestEndpoints();
app.MapApprovalTaskEndpoints();
app.MapRequestTimelineEndpoints();
app.MapEmailNotificationAdminEndpoints();
app.MapAttachmentScanAdminEndpoints();
app.MapAuditLogAdminEndpoints();
app.MapApprovalTimingEndpoints();
app.MapScheduledProxyEndpoints();
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;

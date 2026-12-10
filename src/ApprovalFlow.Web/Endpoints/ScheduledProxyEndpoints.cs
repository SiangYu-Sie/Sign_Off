using ApprovalFlow.Application.Routing;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class ScheduledProxyEndpoints
{
    public static IEndpointRouteBuilder MapScheduledProxyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/scheduled-proxies").RequireAuthorization(AuthorizationPolicies.Administrator);
        group.MapGet("", async (int? page, int? pageSize, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            var number = Math.Max(1, page ?? 1); var size = Math.Clamp(pageSize ?? 20, 1, 100);
            var total = await db.ScheduledApprovalProxies.CountAsync(token);
            var entries = await db.ScheduledApprovalProxies.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                .Skip((number - 1) * size).Take(size).ToListAsync(token);
            var ids = entries.SelectMany(x => new[] { x.PrincipalId, x.ProxyId }).Distinct().ToList();
            var names = await db.Users.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, token);
            return Results.Ok(new ScheduledProxyListResponse(number, size, total, entries.Select(x => Map(x, names)).ToList()));
        });
        group.MapPost("", async (CreateScheduledProxyRequest body, HttpContext context, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            try
            {
                var entry = new ScheduledApprovalProxy(body.PrincipalId, body.ProxyId, body.StartDate, body.EndDate, body.Reason, DateTime.UtcNow);
                await using var transaction = await db.Database.BeginTransactionAsync(token);
                if (!await LockAsync(db, token)) return ConcurrencyResponses.Conflict();
                var ids = new[] { entry.PrincipalId, entry.ProxyId };
                var people = await db.Users.Where(x => ids.Contains(x.Id) && x.IsActive && !x.PersonnelReviewRequired && !x.IsOffboarded).ToListAsync(token);
                if (people.Count != 2) return FormRequestEndpointHelpers.ValidationProblem("people", "原簽核人與代理人均須為有效且資料已確認的人員。");
                ScheduledProxyRules.Validate(entry, await db.ScheduledApprovalProxies.Where(x => x.CancelledAtUtc == null).ToListAsync(token));
                db.ScheduledApprovalProxies.Add(entry);
                await AuditLogWriter.AddAsync(db, context, "ScheduledApprovalProxy.Created", nameof(ScheduledApprovalProxy), entry.Id.ToString(),
                    new { entry.PrincipalId, entry.ProxyId, entry.StartDate, entry.EndDate, entry.Reason }, DateTime.UtcNow, token);
                await db.SaveChangesAsync(token); await transaction.CommitAsync(token);
                return Results.Created($"/api/admin/scheduled-proxies/{entry.Id}", Map(entry, people.ToDictionary(x => x.Id, x => x.DisplayName)));
            }
            catch (DomainException exception) { return FormRequestEndpointHelpers.ValidationProblem("proxy", exception.Message); }
        });
        group.MapPost("/{id:guid}/cancel", async (Guid id, CancelScheduledProxyRequest body, HttpContext context, ApprovalFlowDbContext db, CancellationToken token) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            if (!await LockAsync(db, token)) return ConcurrencyResponses.Conflict();
            var entry = await db.ScheduledApprovalProxies.SingleOrDefaultAsync(x => x.Id == id, token);
            if (entry is null) return Results.NotFound();
            var error = ConcurrencyResponses.ValidateVersion(context.Request, entry.RowVersion);
            if (error is not null) return error;
            try { entry.Cancel(body.Reason, DateTime.UtcNow); }
            catch (DomainException exception) { return FormRequestEndpointHelpers.ValidationProblem("reason", exception.Message); }
            await AuditLogWriter.AddAsync(db, context, "ScheduledApprovalProxy.Cancelled", nameof(ScheduledApprovalProxy), entry.Id.ToString(),
                new { entry.PrincipalId, entry.ProxyId, entry.CancellationReason }, DateTime.UtcNow, token);
            await db.SaveChangesAsync(token); await transaction.CommitAsync(token);
            return Results.NoContent();
        });
        return endpoints;
    }
    private static async Task<bool> LockAsync(ApprovalFlowDbContext db, CancellationToken token)
    {
        if (db.Database.IsSqlite()) return true;
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource=N'ApprovalFlow:ScheduledProxies', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000;
                IF @result < 0 THROW 51002, 'Scheduled proxies are busy.', 1;
                """, token);
            return true;
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number == 51002) { return false; }
    }
    private static ScheduledProxyResponse Map(ScheduledApprovalProxy entry, Dictionary<Guid, string> names)
    {
        var today = ScheduledProxyRules.TaipeiDate(DateTime.UtcNow);
        return new(entry.Id, entry.PrincipalId, names[entry.PrincipalId], entry.ProxyId, names[entry.ProxyId], entry.StartDate, entry.EndDate,
            entry.Reason, entry.CancelledAtUtc is not null ? "Cancelled" : today < entry.StartDate ? "Scheduled" : today > entry.EndDate ? "Expired" : "Active",
            entry.CancellationReason, Convert.ToBase64String(entry.RowVersion));
    }
}

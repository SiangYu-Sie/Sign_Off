using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class ScheduledProxyAssignment
{
    public static async Task<UserProfile> ApplyAsync(ApprovalTask task, FormRequest request, UserProfile original,
        DateTime now, ApprovalFlowDbContext db, HttpContext context, CancellationToken token)
    {
        var today = ScheduledProxyRules.TaipeiDate(now);
        var setting = await db.ScheduledApprovalProxies.AsNoTracking().SingleOrDefaultAsync(x => x.PrincipalId == original.Id
            && x.CancelledAtUtc == null && x.StartDate <= today && x.EndDate >= today, token);
        if (setting is null) return original;
        var proxy = await db.Users.SingleOrDefaultAsync(x => x.Id == setting.ProxyId, token);
        var decision = setting.ProxyId == request.ApplicantId ? "ApplicantSkipped"
            : proxy is null || !proxy.IsActive || proxy.PersonnelReviewRequired || proxy.IsOffboarded ? "UnavailableSkipped" : "Applied";
        task.RecordScheduledProxy(setting.Id, original.Id, decision == "Applied" ? proxy : null, decision);
        await AuditLogWriter.AddAsync(db, context, "ApprovalTask.ScheduledProxyEvaluated", nameof(ApprovalTask), task.Id.ToString(),
            new { requestId = request.Id, settingId = setting.Id, originalUserId = original.Id, setting.ProxyId, decision }, now, token);
        return decision == "Applied" ? proxy! : original;
    }
}

using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Scheduling;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Concurrency;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ApprovalFlow.Web.Notifications;

namespace ApprovalFlow.Web.Endpoints;

public static class ApprovalTimingEndpoints
{
    public static IEndpointRouteBuilder MapApprovalTimingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/approval-timing").RequireAuthorization(AuthorizationPolicies.Administrator);
        group.MapGet("", async (ApprovalFlowDbContext db, IOptions<GraphEmailOptions> email, CancellationToken token) =>
            Results.Ok(Map(await db.ApprovalTimingSettings.AsNoTracking().SingleAsync(token), email.Value.Enabled)));
        group.MapPut("", async (UpdateApprovalTimingRequest body, HttpContext context, ApprovalFlowDbContext db, IOptions<GraphEmailOptions> email, CancellationToken token) =>
        {
            var settings = await db.ApprovalTimingSettings.SingleAsync(token);
            var error = ConcurrencyResponses.ValidateVersion(context.Request, settings.RowVersion);
            if (error is not null) return error;
            if (string.IsNullOrWhiteSpace(body.ChangeReason) || body.ChangeReason.Trim().Length > 500)
                return FormRequestEndpointHelpers.ValidationProblem("changeReason", "請填寫 500 字元以內的變更原因。");
            try
            {
                var policy = new ApprovalTimingPolicy(body.DeadlineDays, body.UseWorkingDays, body.WorkingDays!,
                    body.DateOverrides?.Select(x => x is null ? null! : new WorkingDateOverride(x.Date, x.IsWorkingDay, x.Reason)).ToArray()!,
                    body.RemindersEnabled, body.ReminderIntervalHours, body.EscalationsEnabled).Validated();
                var previous = ApprovalTimingPolicy.FromJson(settings.PolicyJson);
                settings.Update(policy, DateTime.UtcNow);
                await AuditLogWriter.AddAsync(db, context, "ApprovalTimingSettings.Updated", nameof(ApprovalTimingSettings), "1",
                    new { previous, current = policy, reason = body.ChangeReason.Trim() }, DateTime.UtcNow, token);
                await db.SaveChangesAsync(token);
                return Results.Ok(Map(settings, email.Value.Enabled));
            }
            catch (DomainException exception) { return FormRequestEndpointHelpers.ValidationProblem("timing", exception.Message); }
        });
        return endpoints;
    }

    private static ApprovalTimingSettingsResponse Map(ApprovalTimingSettings settings, bool emailEnabled)
    {
        var policy = ApprovalTimingPolicy.FromJson(settings.PolicyJson);
        return new(policy.DeadlineDays, policy.UseWorkingDays, policy.WorkingDays,
            policy.DateOverrides.Select(x => new WorkingDateOverrideInput(x.Date, x.IsWorkingDay, x.Reason)).ToArray(),
            policy.RemindersEnabled, policy.ReminderIntervalHours, Convert.ToBase64String(settings.RowVersion),
            DateTime.SpecifyKind(settings.UpdatedAtUtc, DateTimeKind.Utc), EmailDeliveryEnabled: emailEnabled, EscalationsEnabled: policy.EscalationsEnabled);
    }
}

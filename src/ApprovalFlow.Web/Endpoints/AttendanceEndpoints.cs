using System.Text.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class AttendanceEndpoints
{
    private const string Source = "Web";
    private static readonly TimeZoneInfo TaipeiTimeZone = ResolveTaipeiTimeZone();

    public static IEndpointRouteBuilder MapAttendanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/attendance").RequireAuthorization();

        group.MapGet("/me", async (
            [FromQuery] DateOnly? fromDate,
            [FromQuery] DateOnly? toDate,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(httpContext, db, cancellationToken);
            if (user is null) return Results.Unauthorized();

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TaipeiTimeZone));
            var from = fromDate ?? today.AddDays(-30);
            var to = toDate ?? today;
            if (from > to || to > today || to.DayNumber - from.DayNumber > 30)
                return ValidationProblem("dateRange", "日期範圍須在今天以前，且最長為 31 天。");

            var startUtc = TaipeiMidnightUtc(from);
            var endUtc = TaipeiMidnightUtc(to.AddDays(1));
            var events = await db.AttendancePunchEvents.AsNoTracking()
                .Where(x => x.UserId == user.Id && x.OccurredAtUtc >= startUtc && x.OccurredAtUtc < endUtc)
                .OrderByDescending(x => x.OccurredAtUtc)
                .Select(x => new AttendancePunchEventResponse(
                    x.Id, x.Type.ToString(), x.OccurredAtUtc, x.Source, false))
                .ToListAsync(cancellationToken);
            var latestType = await db.AttendancePunchEvents.AsNoTracking()
                .Where(x => x.UserId == user.Id)
                .OrderByDescending(x => x.OccurredAtUtc)
                .Select(x => (AttendancePunchType?)x.Type)
                .FirstOrDefaultAsync(cancellationToken);

            return Results.Ok(new AttendanceOverviewResponse(
                from,
                to,
                latestType == AttendancePunchType.ClockIn ? AttendancePunchType.ClockOut.ToString() : AttendancePunchType.ClockIn.ToString(),
                events));
        });

        group.MapPost("/punches", async (
            RecordAttendancePunchRequest body,
            HttpContext httpContext,
            ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await EndpointUserResolver.FindCurrentUserAsync(httpContext, db, cancellationToken);
            if (user is null) return Results.Unauthorized();

            var idempotencyKey = httpContext.Request.Headers["Idempotency-Key"].ToString().Trim();
            if (idempotencyKey.Length is < 8 or > 100)
                return ValidationProblem("idempotencyKey", "Idempotency-Key 必須為 8 到 100 個字元。");
            if (!Enum.TryParse<AttendancePunchType>(body.Type, true, out var type) || !Enum.IsDefined(type))
                return ValidationProblem("type", "打卡類型必須是 ClockIn 或 ClockOut。");

            var existing = await db.AttendancePunchEvents.AsNoTracking()
                .SingleOrDefaultAsync(x => x.UserId == user.Id && x.IdempotencyKey == idempotencyKey, cancellationToken);
            if (existing is not null) return ReplayOrConflict(existing, type);

            var occurredAtUtc = DateTime.UtcNow;
            var punch = new AttendancePunchEvent(user.Id, type, idempotencyKey, Source, occurredAtUtc);
            db.AttendancePunchEvents.Add(punch);
            db.AuditLogs.Add(new AuditLog(
                user.Id,
                "AttendancePunchRecorded",
                nameof(AttendancePunchEvent),
                punch.Id.ToString(),
                JsonSerializer.Serialize(new { type = type.ToString(), source = Source }),
                httpContext.Connection.RemoteIpAddress?.ToString(),
                occurredAtUtc));

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                existing = await db.AttendancePunchEvents.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.UserId == user.Id && x.IdempotencyKey == idempotencyKey, cancellationToken);
                if (existing is null) throw;
                return ReplayOrConflict(existing, type);
            }

            return Results.Created($"/api/attendance/punches/{punch.Id}", Map(punch, replayed: false));
        });

        return endpoints;
    }

    private static IResult ReplayOrConflict(AttendancePunchEvent existing, AttendancePunchType type) =>
        existing.Type == type
            ? Results.Ok(Map(existing, replayed: true))
            : Results.Conflict(new { code = "idempotency_conflict", message = "此 Idempotency-Key 已用於不同的打卡類型。" });

    private static AttendancePunchEventResponse Map(AttendancePunchEvent punch, bool replayed) =>
        new(punch.Id, punch.Type.ToString(), punch.OccurredAtUtc, punch.Source, replayed);

    private static IResult ValidationProblem(string key, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [message] },
            statusCode: StatusCodes.Status422UnprocessableEntity);

    private static DateTime TaipeiMidnightUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TaipeiTimeZone);

    private static TimeZoneInfo ResolveTaipeiTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"); }
    }
}

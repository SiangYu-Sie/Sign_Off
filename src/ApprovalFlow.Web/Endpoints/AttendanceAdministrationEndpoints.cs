using System.Globalization;
using System.Text;
using ApprovalFlow.Application.Exports;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Web.Auditing;
using ApprovalFlow.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Endpoints;

public static class AttendanceAdministrationEndpoints
{
    private static readonly TimeZoneInfo TaipeiTimeZone = ResolveTaipeiTimeZone();

    public static IEndpointRouteBuilder MapAttendanceAdministrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/hr/attendance").RequireAuthorization(AuthorizationPolicies.HumanResources);

        group.MapGet("/employees", async (string? keyword, ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            var query = db.Users.AsNoTracking().Where(x => x.IsActive && !x.IsOffboarded
                && !x.PersonnelReviewRequired && x.EmployeeNumber != null);
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var value = keyword.Trim();
                if (value.Length > 100) return Problem("keyword", "搜尋文字最多 100 個字元。");
                query = query.Where(x => x.EmployeeNumber!.Contains(value) || x.DisplayName.Contains(value)
                    || x.OrganizationUnit.Name.Contains(value));
            }
            var employees = await query.OrderBy(x => x.EmployeeNumber).Take(100)
                .Select(x => new AttendanceHrEmployeeResponse(x.Id, x.EmployeeNumber!, x.DisplayName,
                    x.OrganizationUnit.Name, x.Manager == null ? null : x.Manager.DisplayName))
                .ToListAsync(cancellationToken);
            return Results.Ok(employees);
        });

        group.MapGet("/shifts", async (ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var shifts = await db.AttendanceShiftTemplates.AsNoTracking()
                .OrderBy(x => x.Code).ThenByDescending(x => x.Revision)
                .Select(x => ShiftResponse(x)).ToListAsync(cancellationToken);
            return Results.Ok(shifts);
        });

        group.MapPost("/shifts", async (SaveAttendanceShiftRequest body, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            if (!ValidReason(body.ChangeReason)) return Problem("changeReason", "變更原因必填且最多 500 個字元。");
            if (string.IsNullOrWhiteSpace(body.Code)) return Problem("code", "班別代碼必填且最多 30 個字元。");
            if (!TryTime(body.StartTime, out var startTime) || !TryTime(body.EndTime, out var endTime))
                return Problem("time", "固定班時間請使用 HH:mm；彈性班請留空。");
            if (!body.IsFlexible && (startTime is null || endTime is null || body.BreakMinutes is null))
                return Problem("shift", "固定班須設定上下班時間及休息分鐘。");
            if (body.IsFlexible && (startTime is not null || endTime is not null || body.BreakMinutes is not null || body.IsOvernight))
                return Problem("shift", "彈性工時規則尚未配置；請留空固定時段及休息分鐘，且不可指定跨夜。");
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var code = body.Code.Trim().ToUpperInvariant();
            if (await db.AttendanceShiftTemplates.AnyAsync(x => x.Code == code
                && (body.EffectiveTo == null || x.EffectiveFrom <= body.EffectiveTo)
                && (x.EffectiveTo == null || x.EffectiveTo >= body.EffectiveFrom), cancellationToken))
                return Results.Conflict(new { code = "shift_period_overlap", message = "同一班別代碼的生效期間不可重疊。" });
            var revision = (await db.AttendanceShiftTemplates.Where(x => x.Code == code)
                .MaxAsync(x => (int?)x.Revision, cancellationToken) ?? 0) + 1;
            AttendanceShiftTemplate shift;
            try
            {
                shift = new AttendanceShiftTemplate(code, revision, body.Name, startTime, endTime,
                    body.BreakMinutes, body.IsFlexible, body.IsOvernight, body.EffectiveFrom,
                    body.EffectiveTo, body.Notes);
            }
            catch (DomainException exception) { return Problem("shift", exception.Message); }
            db.AttendanceShiftTemplates.Add(shift);
            await AuditLogWriter.AddAsync(db, context, "AttendanceShiftTemplate.Created",
                nameof(AttendanceShiftTemplate), shift.Id.ToString(), new
                {
                    shift.Code, shift.Revision, shift.Name, shift.StartTime, shift.EndTime,
                    shift.BreakMinutes, shift.IsFlexible, shift.IsOvernight,
                    shift.EffectiveFrom, shift.EffectiveTo, changeReason = body.ChangeReason.Trim()
                }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Created($"/api/hr/attendance/shifts/{shift.Id}", ShiftResponse(shift));
        });

        group.MapPut("/shifts/{id:guid}/effective-period", async (Guid id,
            UpdateAttendanceShiftPeriodRequest body, HttpContext context, ApprovalFlowDbContext db,
            CancellationToken cancellationToken) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var shift = await db.AttendanceShiftTemplates.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (shift is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, shift.RowVersion);
            if (versionError is not null) return versionError;
            if (!ValidReason(body.ChangeReason)) return Problem("changeReason", "變更原因必填且最多 500 個字元。");
            if (body.EffectiveTo is not null && body.EffectiveTo < shift.EffectiveFrom)
                return Problem("effectiveTo", "班別結束生效日不可早於開始日。");
            var hasOutOfPeriodAssignment = await db.AttendanceScheduleAssignments.AnyAsync(x =>
                x.ShiftTemplateId == id && !x.IsCancelled && body.EffectiveTo != null
                && (x.EffectiveFrom > body.EffectiveTo || x.EffectiveTo == null || x.EffectiveTo > body.EffectiveTo), cancellationToken);
            if (hasOutOfPeriodAssignment)
                return Results.Conflict(new { code = "shift_in_use", message = "仍有排班超出此班別的生效期間，請先調整或取消排班。" });
            if (await db.AttendanceShiftTemplates.AnyAsync(x => x.Id != id && x.Code == shift.Code
                && (body.EffectiveTo == null || x.EffectiveFrom <= body.EffectiveTo)
                && (x.EffectiveTo == null || x.EffectiveTo >= shift.EffectiveFrom), cancellationToken))
                return Results.Conflict(new { code = "shift_period_overlap", message = "同一班別代碼的生效期間不可重疊。" });
            var previous = shift.EffectiveTo;
            try { shift.SetEffectiveTo(body.EffectiveTo); }
            catch (DomainException exception) { return Problem("effectiveTo", exception.Message); }
            await AuditLogWriter.AddAsync(db, context, "AttendanceShiftTemplate.PeriodChanged",
                nameof(AttendanceShiftTemplate), shift.Id.ToString(), new
                { previousEffectiveTo = previous, shift.EffectiveTo, changeReason = body.ChangeReason.Trim() },
                DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.NoContent();
        });

        group.MapGet("/schedules", async (DateOnly? fromDate, DateOnly? toDate, Guid? employeeId,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TaipeiTimeZone));
            var from = fromDate ?? today;
            var to = toDate ?? today.AddDays(30);
            if (to < from || to.DayNumber - from.DayNumber > 365)
                return Problem("dateRange", "排班查詢日期須由小至大，範圍最多 366 日。");
            var query = db.AttendanceScheduleAssignments.AsNoTracking().Where(x =>
                x.EffectiveFrom <= to && (x.EffectiveTo == null || x.EffectiveTo >= from));
            if (employeeId is not null) query = query.Where(x => x.EmployeeId == employeeId);
            var assignments = await query.Include(x => x.Employee).ThenInclude(x => x.OrganizationUnit)
                .Include(x => x.ShiftTemplate).OrderBy(x => x.Employee.EmployeeNumber)
                .ThenBy(x => x.EffectiveFrom).ToListAsync(cancellationToken);
            return Results.Ok(assignments.Select(ScheduleResponse));
        });

        group.MapGet("/exceptions", async (DateOnly? fromDate, DateOnly? toDate, string? keyword,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var result = await LoadExceptionsAsync(fromDate, toDate, keyword, db, cancellationToken);
            return result.Error ?? Results.Ok(result.Rows);
        });

        group.MapGet("/exceptions/export", async (DateOnly? fromDate, DateOnly? toDate, string? keyword,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var result = await LoadExceptionsAsync(fromDate, toDate, keyword, db, cancellationToken);
            if (result.Error is not null) return result.Error;
            var rows = new List<IReadOnlyList<string?>>
            {
                new string?[] { "員工編號", "員工姓名", "部門", "日期", "上班打卡筆數", "下班打卡筆數", "異常", "第一筆打卡（台北）", "最後一筆打卡（台北）", "打卡來源" }
            };
            rows.AddRange(result.Rows.Select(x => (IReadOnlyList<string?>)new string?[]
            {
                x.EmployeeNumber, x.EmployeeName, x.DepartmentName, x.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                x.ClockInCount.ToString(CultureInfo.InvariantCulture), x.ClockOutCount.ToString(CultureInfo.InvariantCulture),
                x.Issue, x.FirstEventAtTaipei, x.LastEventAtTaipei, x.Sources
            }));
            var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(CsvExportFormatter.Format(rows))).ToArray();
            return Results.File(content, "text/csv; charset=utf-8",
                $"attendance-exceptions-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
        });

        group.MapGet("/punches/export", async (DateOnly? fromDate, DateOnly? toDate, string? keyword,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TaipeiTimeZone));
            var from = fromDate ?? today.AddDays(-30);
            var to = toDate ?? today;
            if (from > to || to > today || to.DayNumber - from.DayNumber > 92)
                return Problem("dateRange", "匯出日期須在今天以前，範圍最多 93 天。");
            if (keyword?.Trim().Length > 100) return Problem("keyword", "搜尋文字最多 100 個字元。");
            var query = db.AttendancePunchEvents.AsNoTracking().Include(x => x.User)
                .ThenInclude(x => x.OrganizationUnit)
                .Where(x => x.OccurredAtUtc >= TaipeiMidnightUtc(from)
                    && x.OccurredAtUtc < TaipeiMidnightUtc(to.AddDays(1)));
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var value = keyword.Trim();
                query = query.Where(x => x.User.EmployeeNumber!.Contains(value)
                    || x.User.DisplayName.Contains(value) || x.User.OrganizationUnit.Name.Contains(value));
            }
            var events = await query.OrderBy(x => x.OccurredAtUtc).Take(50_001).ToListAsync(cancellationToken);
            if (events.Count > 50_000)
                return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge,
                    title: "匯出筆數超過上限", detail: "單次最多匯出 50,000 筆，請縮小日期或員工範圍。");
            var rows = new List<IReadOnlyList<string?>>
            {
                new string?[] { "打卡事件編號", "員工編號", "員工姓名", "部門", "日期", "打卡時間（台北）", "類型", "來源" }
            };
            rows.AddRange(events.Select(x => (IReadOnlyList<string?>)new string?[]
            {
                x.Id.ToString("D"), x.User.EmployeeNumber, x.User.DisplayName, x.User.OrganizationUnit.Name,
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(x.OccurredAtUtc, TaipeiTimeZone)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                FormatTaipei(x.OccurredAtUtc), x.Type == AttendancePunchType.ClockIn ? "上班打卡" : "下班打卡", x.Source
            }));
            var content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(CsvExportFormatter.Format(rows))).ToArray();
            return Results.File(content, "text/csv; charset=utf-8",
                $"attendance-punches-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
        });

        group.MapPost("/schedules", async (SaveAttendanceScheduleRequest body, HttpContext context,
            ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            if (!ValidReason(body.ChangeReason)) return Problem("changeReason", "排班原因必填且最多 500 個字元。");
            if (body.EffectiveTo is not null && body.EffectiveTo < body.EffectiveFrom)
                return Problem("effectiveTo", "排班結束日不可早於開始日。");
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var employee = await db.Users.SingleOrDefaultAsync(x => x.Id == body.EmployeeId && x.IsActive
                && !x.IsOffboarded && !x.PersonnelReviewRequired && x.EmployeeNumber != null, cancellationToken);
            if (employee is null) return Problem("employeeId", "只能為已啟用且資料確認完成的人員排班。");
            var shift = await db.AttendanceShiftTemplates.SingleOrDefaultAsync(x => x.Id == body.ShiftTemplateId, cancellationToken);
            if (shift is null) return Problem("shiftTemplateId", "指定班別不存在。");
            if (!WithinShiftPeriod(body.EffectiveFrom, body.EffectiveTo, shift))
                return Problem("effectiveFrom", "排班期間須完全位於班別生效期間內。");
            if (await HasAssignmentOverlap(db, employee.Id, body.EffectiveFrom, body.EffectiveTo, null, cancellationToken))
                return Results.Conflict(new { code = "schedule_period_overlap", message = "此員工在排班期間已有其他班別，請先取消或調整原排班。" });
            var now = DateTime.UtcNow;
            AttendanceScheduleAssignment assignment;
            try
            {
                assignment = new AttendanceScheduleAssignment(employee.Id, shift.Id, body.EffectiveFrom,
                    body.EffectiveTo, context.User.GetUserProfileId()!.Value, body.Notes, now);
            }
            catch (DomainException exception) { return Problem("schedule", exception.Message); }
            db.AttendanceScheduleAssignments.Add(assignment);
            await AuditLogWriter.AddAsync(db, context, "AttendanceScheduleAssignment.Created",
                nameof(AttendanceScheduleAssignment), assignment.Id.ToString(), new
                {
                    assignment.EmployeeId, employee.EmployeeNumber, assignment.ShiftTemplateId,
                    shift.Code, shift.Revision, assignment.EffectiveFrom, assignment.EffectiveTo,
                    changeReason = body.ChangeReason.Trim()
                }, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Created($"/api/hr/attendance/schedules/{assignment.Id}",
                await LoadScheduleResponse(db, assignment.Id, cancellationToken));
        });

        group.MapPut("/schedules/{id:guid}", async (Guid id, UpdateAttendanceScheduleRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var assignment = await db.AttendanceScheduleAssignments.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assignment is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, assignment.RowVersion);
            if (versionError is not null) return versionError;
            if (assignment.IsCancelled) return Results.Conflict(new { message = "已取消的排班不可修改。" });
            if (!ValidReason(body.ChangeReason)) return Problem("changeReason", "變更原因必填且最多 500 個字元。");
            if (body.EffectiveTo is not null && body.EffectiveTo < body.EffectiveFrom)
                return Problem("effectiveTo", "排班結束日不可早於開始日。");
            var shift = await db.AttendanceShiftTemplates.SingleOrDefaultAsync(x => x.Id == body.ShiftTemplateId, cancellationToken);
            if (shift is null || !WithinShiftPeriod(body.EffectiveFrom, body.EffectiveTo, shift))
                return Problem("shiftTemplateId", "指定班別不存在，或班別生效期間未涵蓋整段排班期間。");
            if (await HasAssignmentOverlap(db, assignment.EmployeeId, body.EffectiveFrom, body.EffectiveTo, id, cancellationToken))
                return Results.Conflict(new { code = "schedule_period_overlap", message = "此員工在排班期間已有其他班別。" });
            var previous = new { assignment.ShiftTemplateId, assignment.EffectiveFrom, assignment.EffectiveTo, assignment.Notes };
            try
            {
                assignment.ChangeShiftTemplate(shift.Id);
                assignment.UpdatePeriod(body.EffectiveFrom, body.EffectiveTo, body.Notes);
            }
            catch (DomainException exception) { return Problem("schedule", exception.Message); }
            await AuditLogWriter.AddAsync(db, context, "AttendanceScheduleAssignment.Updated",
                nameof(AttendanceScheduleAssignment), assignment.Id.ToString(), new
                {
                    previous, current = new { assignment.ShiftTemplateId, assignment.EffectiveFrom, assignment.EffectiveTo, assignment.Notes },
                    changeReason = body.ChangeReason.Trim()
                }, DateTime.UtcNow, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Ok(await LoadScheduleResponse(db, assignment.Id, cancellationToken));
        });

        group.MapPost("/schedules/{id:guid}/cancel", async (Guid id, CancelAttendanceScheduleRequest body,
            HttpContext context, ApprovalFlowDbContext db, CancellationToken cancellationToken) =>
        {
            var assignment = await db.AttendanceScheduleAssignments.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assignment is null) return Results.NotFound();
            var versionError = AdministrationVersion.Validate(context.Request, assignment.RowVersion);
            if (versionError is not null) return versionError;
            var now = DateTime.UtcNow;
            try { assignment.Cancel(body.ChangeReason, now); }
            catch (DomainException exception) { return Problem("changeReason", exception.Message); }
            await AuditLogWriter.AddAsync(db, context, "AttendanceScheduleAssignment.Cancelled",
                nameof(AttendanceScheduleAssignment), assignment.Id.ToString(), new
                {
                    assignment.EmployeeId, assignment.ShiftTemplateId, assignment.EffectiveFrom,
                    assignment.EffectiveTo, reason = assignment.CancellationReason
                }, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static bool TryTime(string? text, out TimeOnly? result)
    {
        result = null;
        if (text is null) return true;
        if (!TimeOnly.TryParseExact(text, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var value)) return false;
        result = value;
        return true;
    }

    private static async Task<(List<AttendanceExceptionRow> Rows, IResult? Error)> LoadExceptionsAsync(
        DateOnly? fromDate, DateOnly? toDate, string? keyword, ApprovalFlowDbContext db,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TaipeiTimeZone));
        var from = fromDate ?? today.AddDays(-30);
        var to = toDate ?? today;
        if (from > to || to > today || to.DayNumber - from.DayNumber > 92)
            return ([], Problem("dateRange", "異常查詢日期須在今天以前，範圍最多 93 天。"));
        if (keyword?.Trim().Length > 100)
            return ([], Problem("keyword", "搜尋文字最多 100 個字元。"));

        var queryStart = from > DateOnly.MinValue ? from.AddDays(-1) : from;
        var queryEnd = to.AddDays(2);
        var query = db.AttendancePunchEvents.AsNoTracking()
            .Include(x => x.User).ThenInclude(x => x.OrganizationUnit)
            .Where(x => x.OccurredAtUtc >= TaipeiMidnightUtc(queryStart)
                && x.OccurredAtUtc < TaipeiMidnightUtc(queryEnd));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            query = query.Where(x => x.User.EmployeeNumber!.Contains(value)
                || x.User.DisplayName.Contains(value) || x.User.OrganizationUnit.Name.Contains(value));
        }
        var events = await query.OrderBy(x => x.OccurredAtUtc).Take(50_001).ToListAsync(cancellationToken);
        if (events.Count > 50_000)
            return ([], Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "查詢結果過大", detail: "請縮小日期範圍或員工篩選條件。"));

        var daily = new Dictionary<(Guid UserId, DateOnly Date), PunchDayTally>();
        foreach (var day in events.GroupBy(x => (x.UserId, Date: DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(x.OccurredAtUtc, TaipeiTimeZone)))))
        {
            var entries = day.OrderBy(x => x.OccurredAtUtc).ToList();
            var clockInCount = entries.Count(x => x.Type == AttendancePunchType.ClockIn);
            var clockOutCount = entries.Count(x => x.Type == AttendancePunchType.ClockOut);
            var unmatchedIn = 0;
            var unmatchedOut = 0;
            foreach (var entry in entries)
            {
                if (entry.Type == AttendancePunchType.ClockIn)
                {
                    if (unmatchedOut > 0) unmatchedOut--; else unmatchedIn++;
                }
                else
                {
                    if (unmatchedIn > 0) unmatchedIn--; else unmatchedOut++;
                }
            }
            var employee = entries[0].User;
            daily[day.Key] = new PunchDayTally(day.Key.UserId, employee, day.Key.Date,
                clockInCount, clockOutCount, unmatchedIn, unmatchedOut,
                FormatTaipei(entries[0].OccurredAtUtc), FormatTaipei(entries[^1].OccurredAtUtc),
                string.Join("、", entries.Select(x => x.Source).Distinct(StringComparer.Ordinal)));
        }

        var employeeIds = daily.Keys.Select(x => x.UserId).Distinct().ToArray();
        var schedules = await db.AttendanceScheduleAssignments.AsNoTracking().Include(x => x.ShiftTemplate)
            .Where(x => !x.IsCancelled && employeeIds.Contains(x.EmployeeId)
                && x.ShiftTemplate.IsOvernight && x.EffectiveFrom < queryEnd
                && (x.EffectiveTo == null || x.EffectiveTo >= queryStart))
            .ToListAsync(cancellationToken);
        var overnightDates = new HashSet<(Guid UserId, DateOnly Date)>();
        foreach (var schedule in schedules)
        {
            var start = schedule.EffectiveFrom > queryStart ? schedule.EffectiveFrom : queryStart;
            var end = schedule.EffectiveTo is { } effectiveTo && effectiveTo < to.AddDays(1)
                ? effectiveTo : to.AddDays(1);
            for (var date = start; date <= end; date = date.AddDays(1))
                overnightDates.Add((schedule.EmployeeId, date));
        }
        foreach (var pair in daily.ToArray())
        {
            if (pair.Value.UnmatchedIn == 0 || !overnightDates.Contains(pair.Key)) continue;
            var nextKey = (pair.Key.UserId, pair.Key.Date.AddDays(1));
            if (!daily.TryGetValue(nextKey, out var next) || next.UnmatchedOut == 0) continue;
            var crossDayPairs = Math.Min(pair.Value.UnmatchedIn, next.UnmatchedOut);
            pair.Value.UnmatchedIn -= crossDayPairs;
            next.UnmatchedOut -= crossDayPairs;
        }

        var rows = daily.Values.Where(x => x.Date >= from && x.Date <= to
                && (x.UnmatchedIn > 0 || x.UnmatchedOut > 0))
            .Select(x => new AttendanceExceptionRow(x.Employee.EmployeeNumber ?? "", x.Employee.DisplayName,
                x.Employee.OrganizationUnit.Name, x.Date, x.ClockInCount, x.ClockOutCount,
                x.UnmatchedIn > 0 && x.UnmatchedOut > 0 ? "上下班打卡筆數不相符"
                    : x.UnmatchedIn > 0 ? "缺少下班打卡" : "缺少上班打卡",
                x.FirstEventAtTaipei, x.LastEventAtTaipei, x.Sources));
        return (rows.OrderBy(x => x.Date).ThenBy(x => x.DepartmentName, StringComparer.Ordinal)
            .ThenBy(x => x.EmployeeNumber, StringComparer.Ordinal).ToList(), null);
    }

    private static DateTime TaipeiMidnightUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TaipeiTimeZone);

    private static string FormatTaipei(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TaipeiTimeZone)
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private sealed record AttendanceExceptionRow(string EmployeeNumber, string EmployeeName,
        string DepartmentName, DateOnly Date, int ClockInCount, int ClockOutCount, string Issue,
        string FirstEventAtTaipei, string LastEventAtTaipei, string Sources);

    private sealed class PunchDayTally(Guid userId, UserProfile employee, DateOnly date,
        int clockInCount, int clockOutCount, int unmatchedIn, int unmatchedOut,
        string firstEventAtTaipei, string lastEventAtTaipei, string sources)
    {
        public Guid UserId { get; } = userId;
        public UserProfile Employee { get; } = employee;
        public DateOnly Date { get; } = date;
        public int ClockInCount { get; } = clockInCount;
        public int ClockOutCount { get; } = clockOutCount;
        public int UnmatchedIn { get; set; } = unmatchedIn;
        public int UnmatchedOut { get; set; } = unmatchedOut;
        public string FirstEventAtTaipei { get; } = firstEventAtTaipei;
        public string LastEventAtTaipei { get; } = lastEventAtTaipei;
        public string Sources { get; } = sources;
    }

    private static bool WithinShiftPeriod(DateOnly from, DateOnly? to, AttendanceShiftTemplate shift) =>
        from >= shift.EffectiveFrom && (shift.EffectiveTo is null || (to is not null && to <= shift.EffectiveTo));

    private static Task<bool> HasAssignmentOverlap(ApprovalFlowDbContext db, Guid employeeId,
        DateOnly from, DateOnly? to, Guid? exceptId, CancellationToken cancellationToken) =>
        db.AttendanceScheduleAssignments.AnyAsync(x => x.EmployeeId == employeeId && !x.IsCancelled
            && x.Id != exceptId && (to == null || x.EffectiveFrom <= to)
            && (x.EffectiveTo == null || x.EffectiveTo >= from), cancellationToken);

    private static async Task<AttendanceScheduleResponse> LoadScheduleResponse(ApprovalFlowDbContext db,
        Guid id, CancellationToken cancellationToken)
    {
        var assignment = await db.AttendanceScheduleAssignments.AsNoTracking()
            .Include(x => x.Employee).ThenInclude(x => x.OrganizationUnit)
            .Include(x => x.ShiftTemplate).SingleAsync(x => x.Id == id, cancellationToken);
        return ScheduleResponse(assignment);
    }

    private static AttendanceShiftResponse ShiftResponse(AttendanceShiftTemplate shift) => new(
        shift.Id, shift.Code, shift.Revision, shift.Name, shift.StartTime?.ToString("HH:mm"),
        shift.EndTime?.ToString("HH:mm"), shift.BreakMinutes, shift.IsFlexible, shift.IsOvernight,
        shift.EffectiveFrom, shift.EffectiveTo, shift.Notes, Convert.ToBase64String(shift.RowVersion));

    private static AttendanceScheduleResponse ScheduleResponse(AttendanceScheduleAssignment assignment) => new(
        assignment.Id, assignment.EmployeeId, assignment.Employee.EmployeeNumber!, assignment.Employee.DisplayName,
        assignment.Employee.OrganizationUnit.Name, assignment.ShiftTemplateId, assignment.ShiftTemplate.Code,
        assignment.ShiftTemplate.Revision, assignment.ShiftTemplate.Name, assignment.EffectiveFrom,
        assignment.EffectiveTo, assignment.Notes, assignment.IsCancelled, assignment.CancellationReason,
        Convert.ToBase64String(assignment.RowVersion));

    private static bool ValidReason(string? reason) => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length <= 500;

    private static TimeZoneInfo ResolveTaipeiTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei"); }
    }

    private static IResult Problem(string key, string message) => Results.ValidationProblem(
        new Dictionary<string, string[]> { [key] = [message] }, statusCode: StatusCodes.Status422UnprocessableEntity);
}

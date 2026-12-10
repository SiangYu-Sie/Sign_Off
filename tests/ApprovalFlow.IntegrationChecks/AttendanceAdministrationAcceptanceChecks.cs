using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class AttendanceAdministrationAcceptanceChecks
{
    public static async Task RunAsync(Uri baseAddress, ApprovalFlowDbContext db, Guid organizationUnitId, Guid adminId)
    {
        var employee = UserProfile.CreateUnpaired("SCHEDULE-001", "schedule-001@example.invalid", "排班測試同仁",
            organizationUnitId, null, null, false);
        employee.Activate(); employee.SetLocalPasswordHash("test-only"); db.Users.Add(employee);
        await db.SaveChangesAsync();

        using var employeeClient = Client(baseAddress, "user", employee.Id);
        Assert((await employeeClient.GetAsync("/api/hr/attendance/shifts")).StatusCode == HttpStatusCode.Forbidden,
            "Ordinary employees cannot read HR attendance administration APIs");

        using var adminClient = Client(baseAddress, "admin", adminId);
        var profile = await db.Users.AsNoTracking().SingleAsync(x => x.Id == employee.Id);
        using var grant = new HttpRequestMessage(HttpMethod.Put, $"/api/admin/users/{employee.Id}/human-resources-role")
        {
            Content = JsonContent.Create(new { isHumanResources = true, changeReason = "HR 排班測試授權" })
        };
        grant.Headers.TryAddWithoutValidation("If-Match", $"\"{Convert.ToBase64String(profile.RowVersion)}\"");
        Assert((await adminClient.SendAsync(grant)).StatusCode == HttpStatusCode.NoContent,
            "Administrator can grant HR attendance access");
        var promoted = await db.Users.AsNoTracking().SingleAsync(x => x.Id == employee.Id);
        Assert(promoted.IsHumanResources && promoted.AuthenticationVersion != profile.AuthenticationVersion,
            "HR role grant revokes pre-existing sessions");

        using var hrClient = Client(baseAddress, "hr", employee.Id);
        Assert((await hrClient.GetAsync("/api/hr/attendance/shifts")).StatusCode == HttpStatusCode.OK,
            "Provisioned HR can use attendance administration APIs");
        var staff = await hrClient.GetFromJsonAsync<JsonElement>("/api/hr/attendance/employees");
        Assert(staff.EnumerateArray().Any(x => x.GetProperty("id").GetGuid() == employee.Id),
            "HR can select active confirmed employees");

        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        var end = start.AddDays(30);
        var shiftResponse = await hrClient.PostAsJsonAsync("/api/hr/attendance/shifts", new
        {
            code = "DAY", name = "日班", startTime = "09:00", endTime = "18:00", breakMinutes = 60,
            isFlexible = false, isOvernight = false, effectiveFrom = start, effectiveTo = end,
            notes = "", changeReason = "建立排班驗收班別"
        });
        Assert(shiftResponse.StatusCode == HttpStatusCode.Created, "HR can create an effective-dated shift template");
        var shift = await shiftResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert(shift.GetProperty("revision").GetInt32() == 1, "First shift version starts at revision one");
        var overlappingShift = await hrClient.PostAsJsonAsync("/api/hr/attendance/shifts", new
        {
            code = "DAY", name = "重疊版", startTime = "10:00", endTime = "19:00", breakMinutes = 60,
            isFlexible = false, isOvernight = false, effectiveFrom = end.AddDays(-1), effectiveTo = end.AddDays(10),
            changeReason = "重疊期間驗收"
        });
        Assert(overlappingShift.StatusCode == HttpStatusCode.Conflict, "Shift versions cannot have overlapping effective periods");
        var flexible = await hrClient.PostAsJsonAsync("/api/hr/attendance/shifts", new
        {
            code = "FLEX", name = "彈性班待設定", startTime = (string?)null, endTime = (string?)null,
            breakMinutes = (int?)null, isFlexible = true, isOvernight = false,
            effectiveFrom = start, effectiveTo = (DateOnly?)null, changeReason = "保存彈性班設定狀態"
        });
        Assert(flexible.StatusCode == HttpStatusCode.Created, "Flexible shifts can be saved without inventing hour rules");

        var assignmentResponse = await hrClient.PostAsJsonAsync("/api/hr/attendance/schedules", new
        {
            employeeId = employee.Id, shiftTemplateId = shift.GetProperty("id").GetGuid(),
            effectiveFrom = start, effectiveTo = start.AddDays(9), notes = "", changeReason = "指定日班"
        });
        Assert(assignmentResponse.StatusCode == HttpStatusCode.Created, "HR can assign a shift to an employee");
        var assignment = await assignmentResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert(assignment.GetProperty("employeeId").GetGuid() == employee.Id
            && assignment.GetProperty("shiftRevision").GetInt32() == 1, "Assignment records employee and immutable shift revision");
        var duplicate = await hrClient.PostAsJsonAsync("/api/hr/attendance/schedules", new
        {
            employeeId = employee.Id, shiftTemplateId = shift.GetProperty("id").GetGuid(),
            effectiveFrom = start.AddDays(5), effectiveTo = start.AddDays(12), changeReason = "故意重疊"
        });
        Assert(duplicate.StatusCode == HttpStatusCode.Conflict, "One employee cannot receive overlapping active shifts");

        using var edit = new HttpRequestMessage(HttpMethod.Put,
            $"/api/hr/attendance/shifts/{shift.GetProperty("id").GetGuid()}/effective-period")
        {
            Content = JsonContent.Create(new { effectiveTo = start.AddDays(4), changeReason = "超出排班結束日" })
        };
        edit.Headers.TryAddWithoutValidation("If-Match", $"\"{shift.GetProperty("rowVersion").GetString()}\"");
        Assert((await hrClient.SendAsync(edit)).StatusCode == HttpStatusCode.Conflict,
            "A shift period cannot be shortened past an existing assignment");

        using var cancel = new HttpRequestMessage(HttpMethod.Post,
            $"/api/hr/attendance/schedules/{assignment.GetProperty("id").GetGuid()}/cancel")
        {
            Content = JsonContent.Create(new { changeReason = "測試結束取消" })
        };
        cancel.Headers.TryAddWithoutValidation("If-Match", $"\"{assignment.GetProperty("rowVersion").GetString()}\"");
        Assert((await hrClient.SendAsync(cancel)).StatusCode == HttpStatusCode.NoContent,
            "HR can cancel a schedule with a reason and optimistic version");
        Assert(await db.AuditLogs.CountAsync(x => x.EventType.StartsWith("AttendanceScheduleAssignment.")) >= 2,
            "Schedule creation and cancellation produce audit records");
        Console.WriteLine("PASS: attendance HR permissions, shift revisions, flexible-policy placeholders, schedule overlap, cancellation and audit.");
    }

    private static HttpClient Client(Uri baseAddress, string role, Guid userId)
    {
        var client = new HttpClient { BaseAddress = baseAddress };
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        return client;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Attendance administration acceptance failed: " + message);
    }
}

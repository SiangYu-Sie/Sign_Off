using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class AttendanceAcceptanceChecks
{
    public static async Task RunAsync(Uri baseAddress, ApprovalFlowDbContext db, Guid organizationUnitId, Guid employeeId)
    {
        var peer = new UserProfile(Guid.NewGuid().ToString(), "attendance-peer@example.invalid", "打卡測試同仁", organizationUnitId);
        peer.SetLocalPasswordHash("integration-test-only");
        db.Users.Add(peer);
        await db.SaveChangesAsync();

        using var client = new HttpClient { BaseAddress = baseAddress };
        Assert((await client.GetAsync("/api/attendance/me")).StatusCode == HttpStatusCode.Unauthorized,
            "Attendance is inaccessible anonymously");

        client.DefaultRequestHeaders.Add("X-Test-Role", "user");
        client.DefaultRequestHeaders.Add("X-Test-UserId", employeeId.ToString());
        var initial = await client.GetFromJsonAsync<JsonElement>("/api/attendance/me");
        Assert(initial.GetProperty("events").GetArrayLength() == 0, "Employee starts with an empty punch list");

        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var future = await client.GetAsync($"/api/attendance/me?fromDate={tomorrow:yyyy-MM-dd}&toDate={tomorrow:yyyy-MM-dd}");
        Assert(future.StatusCode == (HttpStatusCode)422, "Future attendance dates are rejected");

        using (var missingKey = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
               { Content = JsonContent.Create(new { type = "ClockIn" }) })
            Assert((await client.SendAsync(missingKey)).StatusCode == (HttpStatusCode)422, "Punch requires an idempotency key");

        using (var invalidType = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
               { Content = JsonContent.Create(new { type = "DeleteAll" }) })
        {
            invalidType.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid-type-key");
            Assert((await client.SendAsync(invalidType)).StatusCode == (HttpStatusCode)422, "Unknown punch types are rejected");
        }

        const string clockInKey = "attendance-clock-in-001";
        var before = DateTime.UtcNow.AddMinutes(-1);
        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
        {
            Content = JsonContent.Create(new { type = "ClockIn", occurredAtUtc = before.AddYears(-10) })
        };
        firstRequest.Headers.TryAddWithoutValidation("Idempotency-Key", clockInKey);
        var createdResponse = await client.SendAsync(firstRequest);
        Assert(createdResponse.StatusCode == HttpStatusCode.Created, "Valid punch is recorded");
        var created = await createdResponse.Content.ReadFromJsonAsync<JsonElement>();
        var eventId = created.GetProperty("id").GetGuid();
        var occurredAt = created.GetProperty("occurredAtUtc").GetDateTime();
        Assert(occurredAt >= before && occurredAt <= DateTime.UtcNow.AddSeconds(5), "Server supplies the punch time");
        Assert(created.GetProperty("source").GetString() == "Web" && !created.GetProperty("replayed").GetBoolean(),
            "Punch records the Web source and original response");

        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
            { Content = JsonContent.Create(new { type = "ClockIn" }) };
        replayRequest.Headers.TryAddWithoutValidation("Idempotency-Key", clockInKey);
        var replayResponse = await client.SendAsync(replayRequest);
        Assert(replayResponse.StatusCode == HttpStatusCode.OK, "Same punch retry returns its original result");
        var replay = await replayResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert(replay.GetProperty("id").GetGuid() == eventId && replay.GetProperty("replayed").GetBoolean(),
            "Idempotent retry does not create another event");

        using var keyConflict = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
            { Content = JsonContent.Create(new { type = "ClockOut" }) };
        keyConflict.Headers.TryAddWithoutValidation("Idempotency-Key", clockInKey);
        Assert((await client.SendAsync(keyConflict)).StatusCode == HttpStatusCode.Conflict,
            "Same key cannot be reused for another event type");

        using var clockOutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/attendance/punches")
            { Content = JsonContent.Create(new { type = "ClockOut" }) };
        clockOutRequest.Headers.TryAddWithoutValidation("Idempotency-Key", "attendance-clock-out-001");
        Assert((await client.SendAsync(clockOutRequest)).StatusCode == HttpStatusCode.Created,
            "Clock-out is recorded independently");

        var list = await client.GetFromJsonAsync<JsonElement>("/api/attendance/me");
        Assert(list.GetProperty("events").GetArrayLength() == 2, "Employee can read both punch events");
        var eventCount = await db.AttendancePunchEvents.CountAsync();
        var auditCount = await db.AuditLogs.CountAsync(x => x.EventType == "AttendancePunchRecorded");
        Assert(eventCount == 2 && auditCount == 2, "Punch event and audit are committed once per unique key");

        client.DefaultRequestHeaders.Remove("X-Test-UserId");
        client.DefaultRequestHeaders.Add("X-Test-UserId", peer.Id.ToString());
        var peerList = await client.GetFromJsonAsync<JsonElement>("/api/attendance/me?userId=" + employeeId);
        Assert(peerList.GetProperty("events").GetArrayLength() == 0,
            "Employee endpoint always scopes data to the authenticated user");
        Console.WriteLine("PASS: attendance Web punch API, server time, idempotency, audit, date validation and employee-only access.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Attendance acceptance failed: " + message);
    }
}

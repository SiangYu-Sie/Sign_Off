using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Contracts;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApprovalFlow.IntegrationChecks;

// These checks run only against Program's disposable ApprovalFlow_Check_<guid> database.
internal sealed partial class AcceptanceChecks(Uri address, ApprovalFlowDbContext db, Guid adminId,
    Guid departmentId, AcceptanceFault fault)
{
    private int assertions;
    private HttpClient Client(Guid id, bool admin = false)
    {
        var client = new HttpClient { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Test-UserId", id.ToString());
        client.DefaultRequestHeaders.Add("X-Test-Role", admin ? "admin" : "user");
        return client;
    }

    public static async Task RunAsync(Uri address, ApprovalFlowDbContext db, Guid adminId,
        Guid departmentId, AcceptanceFault fault)
    {
        var checks = new AcceptanceChecks(address, db, adminId, departmentId, fault);
        await checks.VersionsAsync();
        await checks.ResubmissionAsync();
        await checks.AdministrationAsync();
        await checks.LifecycleAsync();
        await checks.TimingAsync();
        await checks.RemindersAsync();
        await checks.ProxiesAsync();
        Console.WriteLine($"PASS: C01-C04 / D01-D08 acceptance: {checks.assertions} assertions.");
    }

    private void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException($"FAIL acceptance: {name}");
        assertions++;
    }

    private async Task<JsonElement> Send(HttpClient client, HttpMethod method, string path,
        object? body = null, string? version = null, int expected = 200, string? key = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", $"\"{version}\"");
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        using var response = await client.SendAsync(request);
        var content = await response.Content.ReadAsStringAsync();
        Check((int)response.StatusCode == expected, $"{method} {path}: expected {expected}, got {(int)response.StatusCode}: {content}");
        return string.IsNullOrWhiteSpace(content) ? default : JsonSerializer.Deserialize<JsonElement>(content);
    }

    private Task<JsonElement> Get(HttpClient client, string path) => Send(client, HttpMethod.Get, path);
    private static Guid Id(JsonElement item) => item.GetProperty("id").GetGuid();
    private static string Version(JsonElement item) => item.GetProperty("rowVersion").GetString()!;
    private async Task<JsonElement> Definition(HttpClient client, string kind, Guid id) =>
        (await Get(client, $"/api/admin/{kind}")).EnumerateArray().Single(x => Id(x) == id);
    private async Task<string> RequestVersion(Guid id) => Convert.ToBase64String(
        (await db.FormRequests.AsNoTracking().SingleAsync(x => x.Id == id)).RowVersion);
    private async Task<UserProfile> Person(string number)
    {
        var user = UserProfile.CreateUnpaired(number, $"{number}@example.com", number, departmentId, null, null, false);
        user.Activate(); user.SetLocalPasswordHash("test-host-only"); db.Users.Add(user);
        await db.SaveChangesAsync(); db.ChangeTracker.Clear(); return user;
    }

    private static FormFieldInput[] Fields(string type = "Number", string key = "amount") =>
        [new(key, "金額", type, false, true, null, null), new("note", "備註", "ShortText", false, false, null, null)];
    private static object FormBody(string name, FormFieldInput[] fields, params Guid[] workflows) =>
        new { name, description = name + "說明", fields, workflowDefinitionIds = workflows,
            defaultWorkflowDefinitionId = workflows.Select(x => (Guid?)x).FirstOrDefault() };
    private async Task<JsonElement> CreateForm(HttpClient admin, string code)
    {
        var form = await Send(admin, HttpMethod.Post, "/api/admin/forms", new
        { code, name = "原始表單", description = "原始說明", fields = Fields() }, expected: 201);
        return await Publish(admin, "forms", form, Id(form.GetProperty("versions")[0]));
    }
    private Task<JsonElement> Publish(HttpClient admin, string kind, JsonElement definition, Guid versionId,
        int expected = 200) => Send(admin, HttpMethod.Post,
            $"/api/admin/{kind}/{Id(definition)}/versions/{versionId}/publish", version: Version(definition), expected: expected);
    private async Task<JsonElement> FormVersion(HttpClient admin, Guid id, object body)
    {
        var definition = await Definition(admin, "forms", id);
        return await Send(admin, HttpMethod.Post, $"/api/admin/forms/{id}/versions", body, Version(definition), 201);
    }
    private async Task<JsonElement> CreateWorkflow(HttpClient admin, string code, string formType,
        WorkflowStepInput[] steps)
    {
        var flow = await Send(admin, HttpMethod.Post, "/api/admin/workflows", new
        { code, name = code, formType, isDefault = false, isSelectable = true, steps }, expected: 201);
        return await Publish(admin, "workflows", flow, Id(flow.GetProperty("versions")[0]));
    }
    private static WorkflowStepInput Step(string name, Guid user, params WorkflowConditionInput[] conditions) =>
        new(name, "SpecificUser", user, conditions);
    private async Task<JsonElement> Draft(HttpClient applicant, Guid form, Guid flow, Guid? formVersion = null,
        decimal amount = 10, string note = "初始") =>
        await Send(applicant, HttpMethod.Post, "/api/dynamic-requests", new
        { formDefinitionId = form, workflowDefinitionId = flow, formVersionId = formVersion,
            values = new { amount, note } }, expected: 201);
    private async Task<JsonElement> Bind(HttpClient admin, Guid form, Guid flow, string name = "原始表單")
    {
        var version = await FormVersion(admin, form, FormBody(name, Fields(), flow));
        return await Publish(admin, "forms", await Definition(admin, "forms", form), Id(version));
    }

    private async Task VersionsAsync()
    {
        using var admin = Client(adminId, true);
        var applicant = await Person("AC-C01"); var approver = await Person("AC-C01-M");
        using var client = Client(applicant.Id);
        var form = await CreateForm(admin, "AC-VERSIONS"); var formId = Id(form);
        var flow = await CreateWorkflow(admin, "AC-VERSIONS", "AC-VERSIONS", [Step("核准", approver.Id)]);
        var flowId = Id(flow);
        form = await Bind(admin, formId, flowId);
        var oldVersionId = Id(form.GetProperty("versions").EnumerateArray().Single(x => x.GetProperty("status").GetString() == "Published"));
        var draft = await Draft(client, formId, flowId, oldVersionId);
        var path = $"/api/admin/forms/{formId}/versions";
        var body = FormBody("新版名稱", Fields(), flowId);
        await Send(admin, HttpMethod.Post, path, body, expected: 428);
        await Send(admin, HttpMethod.Post, path, body, "bad", 422);
        var oldRowVersion = Version(form);
        var draftVersion = await FormVersion(admin, formId, body);
        var current = (await Get(client, "/api/forms/available")).EnumerateArray().Single(x => Id(x) == formId);
        Check(current.GetProperty("name").GetString() == "原始表單", "C01 unpublished draft leaves catalog intact");
        await Send(admin, HttpMethod.Post, path, body, oldRowVersion, 409);
        await Publish(admin, "forms", form, Id(draftVersion), 409);
        form = await Publish(admin, "forms", await Definition(admin, "forms", formId), Id(draftVersion));
        var original = await Get(client, $"/api/dynamic-requests/{Id(draft)}");
        Check(original.GetProperty("formName").GetString() == "原始表單"
            && original.GetProperty("description").GetString() == "原始表單說明"
            && original.GetProperty("formVersionId").GetGuid() == oldVersionId, "C01 historical draft metadata isolated");
        await Send(client, HttpMethod.Post, "/api/dynamic-requests", new
        { formDefinitionId = formId, formVersionId = oldVersionId, values = new { amount = 1 } }, expected: 409);
        var mine = await Get(client, "/api/requests/mine?keyword=" + Uri.EscapeDataString("原始表單"));
        Check(mine.GetProperty("totalCount").GetInt32() == 1, "C01 search uses locked name");

        // Two real HTTP writers use the same ETag. Exactly one version may be committed.
        using var competingAdmin = Client(adminId, true);
        var results = await Task.WhenAll(
            RawStatus(admin, path, body, Version(form)), RawStatus(competingAdmin, path, body, Version(form)));
        Check(results.Order().SequenceEqual(new[] { 201, 409 }), "C02 competing version writes have one winner");
        form = await Definition(admin, "forms", formId);
        var unpublished = form.GetProperty("versions").EnumerateArray().Single(x => x.GetProperty("status").GetString() == "Draft");
        var before = await db.AuditLogs.CountAsync();
        fault.EventType = "FormVersion.Published";
        await Publish(admin, "forms", form, Id(unpublished), 500);
        var afterFailure = await Definition(admin, "forms", formId);
        Check(Version(afterFailure) == Version(form) && await db.AuditLogs.CountAsync() == before,
            "C02 failure rolls back aggregate version and audit");
        Check(afterFailure.GetProperty("versions").EnumerateArray().Single(x => x.GetProperty("status").GetString() == "Published").GetProperty("id").GetGuid()
            == Id(draftVersion), "C02 failure restores former published version");
        var publishPath = $"/api/admin/forms/{formId}/versions/{Id(unpublished)}/publish";
        var publishResults = await Task.WhenAll(RawStatus(admin, publishPath, null, Version(afterFailure)),
            RawStatus(competingAdmin, publishPath, null, Version(afterFailure)));
        Check(publishResults.Order().SequenceEqual(new[] { 200, 409 }), "C02 competing publications have one winner");
        Check(await db.FormVersions.CountAsync(x => x.FormDefinitionId == formId && x.Status == FormVersionStatus.Published) == 1,
            "C02 exactly one published version remains");

        // C03 rejects a missing referenced field or an altered data type before publication.
        var conditional = await CreateWorkflow(admin, "AC-CONDITIONS", "AC-VERSIONS",
            [Step("有條件", approver.Id, new WorkflowConditionInput("amount", "GreaterThan", "5"))]);
        await Bind(admin, formId, Id(conditional));
        foreach (var fields in new[] { Fields(key: "other"), Fields(type: "ShortText") })
        {
            var candidate = await FormVersion(admin, formId, FormBody("不相容", fields, Id(conditional)));
            var rejection = await Publish(admin, "forms", await Definition(admin, "forms", formId), Id(candidate), 422);
            Check(rejection.GetProperty("code").GetString() == "workflow_incompatible", "C03 structured compatibility error");
        }
        // An old unsubmitted request still references amount after the new form switches to a different field.
        var legacyDraft = await Draft(client, formId, Id(conditional));
        var newer = await FormVersion(admin, formId, FormBody("其他欄位", Fields(key: "other"), flowId));
        await Publish(admin, "forms", await Definition(admin, "forms", formId), Id(newer));
        var flowBody = new { name = "引用新欄位", isDefault = false, isSelectable = true,
            steps = new[] { Step("核准", approver.Id, new WorkflowConditionInput("other", "GreaterThan", "0")) } };
        var cv = await Send(admin, HttpMethod.Post, $"/api/admin/workflows/{Id(conditional)}/versions", flowBody,
            Version(await Definition(admin, "workflows", Id(conditional))), 201);
        var oldDraftProtection = await Publish(admin, "workflows", await Definition(admin, "workflows", Id(conditional)), Id(cv), 422);
        Check(oldDraftProtection.GetProperty("code").GetString() == "workflow_incompatible", "C03 workflow protects unsubmitted old form version");
        await Send(client, HttpMethod.Post, $"/api/requests/{Id(legacyDraft)}/submit", version: Version(legacyDraft));
        Check(await db.ApprovalTasks.AnyAsync(x => x.WorkflowInstance.RequestId == Id(legacyDraft)), "C03 rejected publication preserves usable old workflow");
        Console.WriteLine("PASS acceptance: C01/C02/C03 version isolation, simultaneous edits, publication rollback and compatibility.");
    }

    private static async Task<int> RawStatus(HttpClient client, string path, object? body, string version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("If-Match", $"\"{version}\"");
        using var response = await client.SendAsync(request); return (int)response.StatusCode;
    }
}

internal sealed class AcceptanceFault : SaveChangesInterceptor
{
    public string? EventType { get; set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (EventType is not null && data.Context!.ChangeTracker.Entries<AuditLog>()
            .Any(x => x.State == EntityState.Added && x.Entity.EventType == EventType))
        {
            EventType = null;
            throw new InvalidOperationException("Injected acceptance transaction failure.");
        }
        return ValueTask.FromResult(result);
    }
}

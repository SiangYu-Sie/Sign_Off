using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.IntegrationChecks;

internal static class DynamicFormChecks
{
    public static async Task RunAsync(HttpClient client, ApprovalFlowDbContext db, Guid approverId, RequestConcurrencyRace race)
    {
        var now = DateTime.UtcNow;
        var definition = new FormDefinition("CHECK-FIELDS", "欄位驗證", null, now);
        var version = new FormVersion(definition.Id, 1, now, definition.Name, definition.Description);
        FormFieldType[] types = [FormFieldType.ShortText, FormFieldType.LongText, FormFieldType.Number,
            FormFieldType.Date, FormFieldType.DateTime, FormFieldType.YesNo, FormFieldType.SingleChoice];
        for (var i = 0; i < types.Length; i++)
            version.Fields.Add(new FormField(version.Id, i + 1, $"field{i}", $"欄位{i}", types[i], true,
                false, null, types[i] == FormFieldType.SingleChoice ? "[\"甲\",\"乙\"]" : null));
        version.Publish(now);
        var workflow = new WorkflowDefinition("CHECK-FIELDS", "欄位驗證流程", definition.Code, null, true, true, now);
        var workflowVersion = new WorkflowVersion(workflow.Id, 1, now);
        workflowVersion.Steps.Add(new WorkflowStep(workflowVersion.Id, 1, "主管核准", WorkflowAssigneeType.SpecificUser, approverId));
        workflowVersion.Publish(now);
        db.FormDefinitions.Add(definition);
        db.FormVersions.Add(version);
        db.WorkflowDefinitions.Add(workflow);
        db.WorkflowVersions.Add(workflowVersion);
        db.FormWorkflowBindings.Add(new FormWorkflowBinding(version, workflow, true, true));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        object Body(Dictionary<string, object?>? values) => new { formDefinitionId = definition.Id, values };
        var initialCount = await db.FormRequests.CountAsync();
        using var invalidCreate = await client.PostAsJsonAsync("/api/dynamic-requests/", Body(new() { ["field2"] = "invalid" }));
        await ExpectFieldError(invalidCreate, "field2");
        Check(await db.FormRequests.CountAsync() == initialCount, "Invalid draft creates no request");
        using var nullValues = await client.PostAsJsonAsync("/api/dynamic-requests/", Body(null));
        await ExpectFieldError(nullValues, "values");

        using var create = await client.PostAsJsonAsync("/api/dynamic-requests/", Body(new()));
        Check(create.StatusCode == HttpStatusCode.Created, "Incomplete draft can be saved");
        var draft = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = draft.GetProperty("id").GetGuid();
        var rowVersion = draft.GetProperty("rowVersion").GetString()!;
        async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body)
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body);
            request.Headers.TryAddWithoutValidation("If-Match", $"\"{rowVersion}\"");
            return await client.SendAsync(request);
        }

        using var incompleteSubmit = await Send(HttpMethod.Post, $"/api/requests/{id}/submit", null);
        await ExpectFieldError(incompleteSubmit, "field0");
        using var invalidUpdate = await Send(HttpMethod.Put, $"/api/dynamic-requests/{id}", Body(new() { ["field6"] = "丙" }));
        await ExpectFieldError(invalidUpdate, "field6");
        Check((await db.DynamicFormData.AsNoTracking().SingleAsync(x => x.FormRequestId == id)).ValuesJson == "{}",
            "Rejected update preserves saved values");

        Dictionary<string, object?> valid = new()
        {
            ["field0"] = "測試", ["field1"] = "多行說明\n第二行", ["field2"] = 0,
            ["field3"] = "2028-02-29", ["field4"] = "2026-10-21T09:30", ["field5"] = false, ["field6"] = "甲"
        };
        using var update = await Send(HttpMethod.Put, $"/api/dynamic-requests/{id}", Body(valid));
        Check(update.IsSuccessStatusCode, "Valid fields including zero and false can be saved");
        draft = await update.Content.ReadFromJsonAsync<JsonElement>();
        rowVersion = draft.GetProperty("rowVersion").GetString()!;

        // Older drafts may predate validation. Submission must recheck persisted values.
        var data = await db.DynamicFormData.SingleAsync(x => x.FormRequestId == id);
        data.Update(JsonSerializer.Serialize(new Dictionary<string, object?>(valid) { ["field2"] = "invalid" }));
        await db.SaveChangesAsync();
        using var invalidSubmit = await Send(HttpMethod.Post, $"/api/requests/{id}/submit", null);
        await ExpectFieldError(invalidSubmit, "field2");
        Check((await db.FormRequests.AsNoTracking().SingleAsync(x => x.Id == id)).Status == FormRequestStatus.Draft,
            "Rejected submission preserves draft state");
        Check(!await db.WorkflowInstances.AnyAsync(x => x.RequestId == id), "Rejected submission creates no workflow");
        data.Update(JsonSerializer.Serialize(valid));
        await db.SaveChangesAsync();
        using var submit = await Send(HttpMethod.Post, $"/api/requests/{id}/submit", null);
        Check(submit.IsSuccessStatusCode, "Valid dynamic form can be submitted");
        Check(await db.ApprovalTasks.AnyAsync(x => x.WorkflowInstance.RequestId == id && x.AssigneeId == approverId),
            "Valid submission creates the expected approval task");

        using var raceDraft = await client.PostAsJsonAsync("/api/dynamic-requests/", Body(valid));
        Check(raceDraft.IsSuccessStatusCode, "Create draft for concurrent operations");
        draft = await raceDraft.Content.ReadFromJsonAsync<JsonElement>();
        id = draft.GetProperty("id").GetGuid();
        rowVersion = draft.GetProperty("rowVersion").GetString()!;
        using var missingVersion = await client.PutAsJsonAsync($"/api/dynamic-requests/{id}", Body(valid));
        await ExpectCode(missingVersion, 428, "version_required");
        foreach (var malformed in new[] { "", "not-base64", "*", "W/\"" + rowVersion + "\"", "\"\"", "AQ==" })
        {
            using var invalidVersion = new HttpRequestMessage(HttpMethod.Put, $"/api/dynamic-requests/{id}")
                { Content = JsonContent.Create(Body(valid)) };
            invalidVersion.Headers.TryAddWithoutValidation("If-Match", malformed);
            using var response = await client.SendAsync(invalidVersion);
            await ExpectCode(response, 422, "invalid_version");
        }

        race.Arm(id);
        using var updateRace = await Send(HttpMethod.Put, $"/api/dynamic-requests/{id}",
            Body(new(valid) { ["field0"] = "本次未成功的內容" }));
        await ExpectCode(updateRace, 409, "concurrency_conflict");
        Check(race.TriggerCount == 1, "Update really lost a SQL Server race");
        draft = await client.GetFromJsonAsync<JsonElement>($"/api/dynamic-requests/{id}");
        Check(draft.GetProperty("values").GetProperty("field0").GetString() == "另一位使用者的內容",
            "Failed update does not overwrite winning data");
        using var staleVersion = await Send(HttpMethod.Put, $"/api/dynamic-requests/{id}", Body(valid));
        await ExpectCode(staleVersion, 409, "concurrency_conflict");

        rowVersion = draft.GetProperty("rowVersion").GetString()!;
        race.Arm(id);
        using var submitRace = await Send(HttpMethod.Post, $"/api/requests/{id}/submit", null);
        await ExpectCode(submitRace, 409, "concurrency_conflict");
        Check(race.TriggerCount == 2, "Submission really lost a SQL Server race");
        Check((await db.FormRequests.AsNoTracking().SingleAsync(x => x.Id == id)).Status == FormRequestStatus.Draft,
            "Concurrent submission leaves request as draft");
        Check(!await db.WorkflowInstances.AnyAsync(x => x.RequestId == id), "Concurrent submission rolls back workflow");
        Check(!await db.ApprovalTasks.AnyAsync(x => x.WorkflowInstance.RequestId == id), "Concurrent submission rolls back tasks");
        Check(!await db.EmailNotifications.AnyAsync(x => x.RequestId == id), "Concurrent submission rolls back notifications");
        draft = await client.GetFromJsonAsync<JsonElement>($"/api/dynamic-requests/{id}");
        rowVersion = draft.GetProperty("rowVersion").GetString()!;
        using var retriedSubmit = await Send(HttpMethod.Post, $"/api/requests/{id}/submit", null);
        Check(retriedSubmit.IsSuccessStatusCode, "User can reload and submit after reviewing the winning data");
    }

    private static async Task ExpectCode(HttpResponseMessage response, int status, string code)
    {
        Check((int)response.StatusCode == status, $"{code} returns {status}");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Check(problem.GetProperty("code").GetString() == code, $"Unified {code} response");
        if (status == 409)
        {
            Check(problem.GetProperty("reloadRequired").GetBoolean(), "Conflict requires reload");
            Check(problem.GetProperty("detail").GetString()!.Contains("重新載入"), "Conflict explains recovery");
        }
    }

    private static async Task ExpectFieldError(HttpResponseMessage response, string field)
    {
        Check((int)response.StatusCode == 422, $"Invalid {field} returns 422");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Check(problem.GetProperty("errors").TryGetProperty(field, out _), $"Error identifies {field}");
    }

    private static void Check(bool passed, string name)
    {
        if (!passed) throw new InvalidOperationException($"FAIL: {name}");
    }
}

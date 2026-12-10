using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Deployment;

public static class AttendanceFormCatalogInitializer
{
    private static readonly (string Code, string Name, string Description, (string Key, string Label, FormFieldType Type, string? Help, string? Options)[] Fields)[] Catalog =
    [
        ("ATTENDANCE-OVERTIME", "加班申請", "填寫預計加班時段與工作內容，由直屬主管簽核。", [
            ("startat", "預計開始時間", FormFieldType.DateTime, "請依台灣時間填寫。", null),
            ("endat", "預計結束時間", FormFieldType.DateTime, "請依台灣時間填寫。", null),
            ("reason", "工作內容與原因", FormFieldType.LongText, "核准僅代表同意申請，不代表實際出勤或核算時數。", null)
        ]),
        ("ATTENDANCE-TRAVEL", "出差申請", "填寫出差期間、地點與目的，由直屬主管簽核。", [
            ("startdate", "開始日期", FormFieldType.Date, null, null),
            ("enddate", "結束日期", FormFieldType.Date, null, null),
            ("destination", "出差地點", FormFieldType.ShortText, null, null),
            ("purpose", "出差目的與工作內容", FormFieldType.LongText, null, null)
        ]),
        ("ATTENDANCE-PUNCH-CORRECTION", "漏打卡／出勤更正", "申請補登一筆漏打卡紀錄；核准後新增更正事件，原始打卡不會被覆寫。", [
            ("occurredat", "應記錄時間", FormFieldType.DateTime, "請依台灣時間填寫。", null),
            ("punchtype", "打卡類型", FormFieldType.SingleChoice, null, JsonSerializer.Serialize(new[] { "ClockIn", "ClockOut" })),
            ("reason", "更正原因", FormFieldType.LongText, null, null)
        ])
    ];

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken token = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApprovalFlowDbContext>();
        if (!await db.Database.CanConnectAsync(token)) return;

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token);
        foreach (var item in Catalog)
        {
            var existingForm = await db.FormDefinitions.AnyAsync(x => x.Code == item.Code, token);
            var workflowCode = $"{item.Code}-MANAGER";
            var existingWorkflow = await db.WorkflowDefinitions.AnyAsync(x => x.Code == workflowCode, token);
            if (existingForm && existingWorkflow) continue;
            if (existingForm || existingWorkflow)
                throw new InvalidOperationException($"Attendance form catalog entry '{item.Code}' is incomplete; repair it before startup.");

            var now = DateTime.UtcNow;
            var workflow = new WorkflowDefinition(
                workflowCode, $"{item.Name}主管簽核", item.Code,
                "由申請人的直屬主管簽核。", true, true, now);
            var workflowVersion = new WorkflowVersion(workflow.Id, 1, now);
            workflowVersion.Steps.Add(new WorkflowStep(
                workflowVersion.Id, 1, "直屬主管", WorkflowAssigneeType.DirectManager, null));
            workflowVersion.Publish(now);
            workflow.Versions.Add(workflowVersion);

            var form = new FormDefinition(item.Code, item.Name, item.Description, now);
            var version = new FormVersion(form.Id, 1, now, item.Name, item.Description);
            for (var index = 0; index < item.Fields.Length; index++)
            {
                var field = item.Fields[index];
                version.Fields.Add(new FormField(version.Id, index + 1, field.Key, field.Label,
                    field.Type, true, false, field.Help, field.Options));
            }
            version.WorkflowBindings.Add(new FormWorkflowBinding(version, workflow, true, true));
            version.Publish(now);
            form.ApplyPublishedVersion(version, now);

            db.WorkflowDefinitions.Add(workflow);
            db.WorkflowVersions.Add(workflowVersion);
            db.FormDefinitions.Add(form);
            db.FormVersions.Add(version);
        }

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }
}

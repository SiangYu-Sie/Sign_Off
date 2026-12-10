using System.Net;
using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.Application.Notifications;

public static class EmailNotificationTemplates
{
    public static EmailNotification Overdue(FormRequest request, ApprovalTask task, UserProfile recipient,
        long sequence, DateTime now, bool escalation = false)
    {
        var due = new DateTimeOffset(DateTime.SpecifyKind(task.DueAtUtc!.Value, DateTimeKind.Utc))
            .ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm '台北時間'");
        var notification = new EmailNotification(request.Id, recipient.Id, recipient.Email,
            escalation ? "ApprovalEscalated" : "ApprovalOverdue",
            $"[{(escalation ? "逾期升級" : "逾期催簽")}] {request.RequestNo}",
            $"<p>案件編號：{Encode(request.RequestNo)}</p><p>逾期關卡：{Encode(task.StepName)}</p>"
                + $"<p>到期時間：{Encode(due)}</p><p>此為逾期通知，不會變更案件閱讀或簽核權限。</p>", now);
        notification.LinkApprovalReminder(task.Id, sequence);
        return notification;
    }
    public static EmailNotification AwaitingApproval(
        FormRequest request,
        UserProfile approver,
        DateTime createdAtUtc,
        bool delegated = false) =>
        Create(
            request,
            approver,
            delegated ? "ApprovalDelegated" : "ApprovalRequested",
            delegated
                ? $"[待簽核] {request.RequestNo} 已轉簽給您"
                : $"[待簽核] {request.RequestNo} 等待您的處理",
            delegated
                ? "此申請已轉簽給您，請登入系統查看內容並處理。"
                : "您有一筆新的簽核待辦，請登入系統查看內容並處理。",
            createdAtUtc);

    public static EmailNotification Returned(
        FormRequest request,
        UserProfile applicant,
        string reason,
        DateTime createdAtUtc) =>
        Create(
            request,
            applicant,
            "RequestReturned",
            $"[退回補件] {request.RequestNo}",
            $"申請已退回，原因：{Encode(reason)}。請修改後重新送出。",
            createdAtUtc);

    public static EmailNotification Rejected(
        FormRequest request,
        UserProfile applicant,
        string reason,
        DateTime createdAtUtc) =>
        Create(
            request,
            applicant,
            "RequestRejected",
            $"[已駁回] {request.RequestNo}",
            $"申請已駁回，原因：{Encode(reason)}。",
            createdAtUtc);

    public static EmailNotification Approved(
        FormRequest request,
        UserProfile applicant,
        DateTime createdAtUtc) =>
        Create(
            request,
            applicant,
            "RequestApproved",
            $"[已核准] {request.RequestNo}",
            "您的申請已完成所有簽核關卡並核准。",
            createdAtUtc);

    public static EmailNotification Withdrawn(FormRequest request, UserProfile recipient, string reason, DateTime now) =>
        Create(request, recipient, "RequestWithdrawn", $"[已撤回] {request.RequestNo}",
            $"申請人已撤回此案件，原因：{Encode(reason)}。本案已結束，原簽核工作不再需要處理。", now);

    private static EmailNotification Create(
        FormRequest request,
        UserProfile recipient,
        string templateKey,
        string subject,
        string message,
        DateTime createdAtUtc)
    {
        var body = $"""
            <!doctype html>
            <html lang="zh-Hant">
            <body style="font-family:'Microsoft JhengHei',sans-serif;color:#14233b;line-height:1.7">
              <h2 style="color:#173f72">ApprovalFlow 表單簽核通知</h2>
              <p>{Encode(recipient.DisplayName)} 您好：</p>
              <p>{message}</p>
              <table style="border-collapse:collapse">
                <tr><th style="text-align:left;padding:6px 14px 6px 0">申請單號</th><td>{Encode(request.RequestNo)}</td></tr>
                <tr><th style="text-align:left;padding:6px 14px 6px 0">表單類型</th><td>{Encode(request.RequestType.ToString())}</td></tr>
                <tr><th style="text-align:left;padding:6px 14px 6px 0">目前狀態</th><td>{Encode(request.Status.ToString())}</td></tr>
              </table>
              <p style="color:#607089;font-size:13px">此信件由系統自動寄出，請勿直接回覆。</p>
            </body>
            </html>
            """;
        return new EmailNotification(
            request.Id,
            recipient.Id,
            recipient.Email,
            templateKey,
            subject,
            body,
            createdAtUtc);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}

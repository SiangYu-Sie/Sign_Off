namespace ApprovalFlow.Application.Notifications;

public interface IEmailSender
{
    Task SendAsync(
        string recipientEmail,
        string subject,
        string bodyHtml,
        CancellationToken cancellationToken);
}

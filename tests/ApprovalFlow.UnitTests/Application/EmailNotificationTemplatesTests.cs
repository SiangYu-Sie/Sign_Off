using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Application;

public sealed class EmailNotificationTemplatesTests
{
    [Fact]
    public void ReturnedTemplate_EncodesUserControlledContent()
    {
        var user = new UserProfile(
            Guid.NewGuid().ToString(),
            "user@example.com",
            "<主管>",
            Guid.NewGuid());
        var request = new FormRequest(
            "LEV-20260725-TEST",
            RequestType.Leave,
            user.Id,
            user.OrganizationUnitId,
            DateTime.UtcNow);

        var notification = EmailNotificationTemplates.Returned(
            request,
            user,
            "<script>alert(1)</script>",
            DateTime.UtcNow);

        Assert.DoesNotContain("<script>", notification.BodyHtml);
        Assert.Contains("&lt;script&gt;", notification.BodyHtml);
        Assert.Equal("USER@EXAMPLE.COM", notification.RecipientEmail);
        Assert.Equal("RequestReturned", notification.TemplateKey);
    }
}

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ApprovalFlow.Application.Notifications;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.Web.Notifications;

public sealed class GraphEmailSender(
    IHttpClientFactory httpClientFactory,
    IOptions<GraphEmailOptions> options) : IEmailSender
{
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _accessToken;
    private DateTime _accessTokenExpiresAtUtc;

    public async Task SendAsync(
        string recipientEmail,
        string subject,
        string bodyHtml,
        CancellationToken cancellationToken)
    {
        options.Value.EnsureConfigured();
        var token = await GetAccessTokenAsync(cancellationToken);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://graph.microsoft.com/v1.0/users/{Uri.EscapeDataString(options.Value.SenderUserId)}/sendMail");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                message = new
                {
                    subject,
                    body = new
                    {
                        contentType = "HTML",
                        content = bodyHtml
                    },
                    toRecipients = new[]
                    {
                        new
                        {
                            emailAddress = new { address = recipientEmail }
                        }
                    }
                },
                saveToSentItems = true
            }),
            Encoding.UTF8,
            "application/json");

        using var response = await httpClientFactory.CreateClient()
            .SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Microsoft Graph sendMail failed with HTTP {(int)response.StatusCode}.");
        }
    }

    private async Task<string> GetAccessTokenAsync(
        CancellationToken cancellationToken)
    {
        if (_accessToken is not null
            && _accessTokenExpiresAtUtc > DateTime.UtcNow.AddMinutes(5))
        {
            return _accessToken;
        }

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_accessToken is not null
                && _accessTokenExpiresAtUtc > DateTime.UtcNow.AddMinutes(5))
            {
                return _accessToken;
            }

            using var content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["client_id"] = options.Value.ClientId,
                    ["client_secret"] = options.Value.ClientSecret,
                    ["scope"] = "https://graph.microsoft.com/.default",
                    ["grant_type"] = "client_credentials"
                });
            using var response = await httpClientFactory.CreateClient().PostAsync(
                $"https://login.microsoftonline.com/{options.Value.TenantId}/oauth2/v2.0/token",
                content,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Microsoft identity token request failed with HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(
                cancellationToken);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);
            _accessToken = document.RootElement
                .GetProperty("access_token")
                .GetString()
                ?? throw new InvalidOperationException(
                    "Microsoft identity response did not contain an access token.");
            var expiresIn = document.RootElement
                .GetProperty("expires_in")
                .GetInt32();
            _accessTokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(expiresIn);
            return _accessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }
}

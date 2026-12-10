namespace ApprovalFlow.Web.Notifications;

public sealed class GraphEmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; init; }
    public string TenantId { get; init; } = string.Empty;
    public string ClientId { get; init; } = string.Empty;
    public string ClientSecret { get; init; } = string.Empty;
    public string SenderUserId { get; init; } = string.Empty;
    public int PollIntervalSeconds { get; init; } = 15;
    public int BatchSize { get; init; } = 10;
    public int MaxAttempts { get; init; } = 5;

    public void EnsureConfigured()
    {
        if (!Enabled)
        {
            throw new InvalidOperationException("Email delivery is disabled.");
        }

        if (!Guid.TryParse(TenantId, out var tenantId) || tenantId == Guid.Empty
            || !Guid.TryParse(ClientId, out var clientId) || clientId == Guid.Empty
            || string.IsNullOrWhiteSpace(ClientSecret)
            || string.IsNullOrWhiteSpace(SenderUserId))
        {
            throw new InvalidOperationException(
                "Email Graph tenant, client, secret and sender settings are required.");
        }
    }
}

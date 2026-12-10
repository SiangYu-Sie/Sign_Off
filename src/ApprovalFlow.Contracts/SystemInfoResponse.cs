namespace ApprovalFlow.Contracts;

public sealed record SystemInfoResponse(
    string Service,
    string Version,
    string Environment,
    DateTime UtcNow);

public sealed record UiAuthenticationConfigResponse(
    string TenantId,
    string ClientId,
    string ApiScope,
    bool IsConfigured);

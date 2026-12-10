namespace ApprovalFlow.Web.Attachments;

public sealed class AntivirusOptions
{
    public const string SectionName = "Antivirus";

    public bool Enabled { get; init; } = true;
    public string Mode { get; init; } = "Development";
    public string ClamAvHost { get; init; } = "127.0.0.1";
    public int ClamAvPort { get; init; } = 3310;
    public int ConnectTimeoutSeconds { get; init; } = 10;
    public int ScanTimeoutSeconds { get; init; } = 60;
    public int PollIntervalSeconds { get; init; } = 10;
    public int BatchSize { get; init; } = 5;
    public int MaxAttempts { get; init; } = 5;
}

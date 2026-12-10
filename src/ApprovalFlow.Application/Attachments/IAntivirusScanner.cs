namespace ApprovalFlow.Application.Attachments;

public interface IAntivirusScanner
{
    Task<AntivirusScanResult> ScanAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken);
}

public sealed record AntivirusScanResult(bool IsClean, string? ThreatName)
{
    public static AntivirusScanResult Clean() => new(true, null);

    public static AntivirusScanResult Infected(string threatName) =>
        new(false, threatName);
}

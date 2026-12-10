using System.Text;
using ApprovalFlow.Application.Attachments;

namespace ApprovalFlow.Infrastructure.Services;

public sealed class DevelopmentAntivirusScanner : IAntivirusScanner
{
    private static readonly byte[] EicarSignature =
        Encoding.ASCII.GetBytes(
            "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!");

    public async Task<AntivirusScanResult> ScanAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        if (bytes.AsSpan().IndexOf(EicarSignature) >= 0)
        {
            return AntivirusScanResult.Infected("EICAR-Test-Signature");
        }

        var extension = Path.GetExtension(fileName);
        var validSignature = extension.ToLowerInvariant() switch
        {
            ".pdf" => bytes.AsSpan().StartsWith("%PDF-"u8),
            ".png" => bytes.AsSpan().StartsWith(
                new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
            ".jpg" or ".jpeg" => bytes.AsSpan().StartsWith(
                new byte[] { 0xff, 0xd8, 0xff }),
            _ => false
        };
        return validSignature
            ? AntivirusScanResult.Clean()
            : AntivirusScanResult.Infected("InvalidFileSignature");
    }
}

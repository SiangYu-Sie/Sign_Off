using System.Text;
using ApprovalFlow.Infrastructure.Services;

namespace ApprovalFlow.UnitTests.Infrastructure;

public sealed class DevelopmentAntivirusScannerTests
{
    [Fact]
    public async Task ValidPdf_IsClean()
    {
        var scanner = new DevelopmentAntivirusScanner();
        await using var content = new MemoryStream(
            Encoding.ASCII.GetBytes("%PDF-1.7\nsafe test"));

        var result = await scanner.ScanAsync(
            content,
            "proof.pdf",
            "application/pdf",
            CancellationToken.None);

        Assert.True(result.IsClean);
        Assert.Null(result.ThreatName);
    }

    [Fact]
    public async Task EicarSignature_IsDetected()
    {
        var scanner = new DevelopmentAntivirusScanner();
        var eicar =
            "%PDF-1.7\nX5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!";
        await using var content = new MemoryStream(
            Encoding.ASCII.GetBytes(eicar));

        var result = await scanner.ScanAsync(
            content,
            "proof.pdf",
            "application/pdf",
            CancellationToken.None);

        Assert.False(result.IsClean);
        Assert.Equal("EICAR-Test-Signature", result.ThreatName);
    }

    [Fact]
    public async Task MismatchedMagicBytes_AreRejected()
    {
        var scanner = new DevelopmentAntivirusScanner();
        await using var content = new MemoryStream(
            Encoding.ASCII.GetBytes("not a real pdf"));

        var result = await scanner.ScanAsync(
            content,
            "proof.pdf",
            "application/pdf",
            CancellationToken.None);

        Assert.False(result.IsClean);
        Assert.Equal("InvalidFileSignature", result.ThreatName);
    }
}

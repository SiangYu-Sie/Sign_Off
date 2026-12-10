using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using ApprovalFlow.Application.Attachments;
using ApprovalFlow.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.Web.Attachments;

public sealed class ConfiguredAntivirusScanner(
    IOptions<AntivirusOptions> options,
    DevelopmentAntivirusScanner developmentScanner) : IAntivirusScanner
{
    public Task<AntivirusScanResult> ScanAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken) =>
        options.Value.Mode.Equals("ClamAv", StringComparison.OrdinalIgnoreCase)
            ? ScanWithClamAvAsync(content, cancellationToken)
            : options.Value.Mode.Equals(
                "Development",
                StringComparison.OrdinalIgnoreCase)
                ? developmentScanner.ScanAsync(
                    content,
                    fileName,
                    contentType,
                    cancellationToken)
                : throw new InvalidOperationException(
                    "Antivirus mode must be Development or ClamAv.");

    private async Task<AntivirusScanResult> ScanWithClamAvAsync(
        Stream content,
        CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var operationTimeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        operationTimeout.CancelAfter(TimeSpan.FromSeconds(
            Math.Clamp(options.Value.ScanTimeoutSeconds, 5, 300)));
        using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(
            operationTimeout.Token);
        connectTimeout.CancelAfter(TimeSpan.FromSeconds(
            Math.Clamp(options.Value.ConnectTimeoutSeconds, 1, 60)));
        await client.ConnectAsync(
            options.Value.ClamAvHost,
            options.Value.ClamAvPort,
            connectTimeout.Token);
        var scanToken = operationTimeout.Token;
        await using var network = client.GetStream();
        await network.WriteAsync("zINSTREAM\0"u8.ToArray(), scanToken);

        var chunk = new byte[64 * 1024];
        var lengthBuffer = new byte[4];
        while (true)
        {
            var read = await content.ReadAsync(chunk, scanToken);
            if (read == 0)
            {
                break;
            }

            BinaryPrimitives.WriteInt32BigEndian(lengthBuffer, read);
            await network.WriteAsync(lengthBuffer, scanToken);
            await network.WriteAsync(chunk.AsMemory(0, read), scanToken);
        }

        Array.Clear(lengthBuffer);
        await network.WriteAsync(lengthBuffer, scanToken);
        await network.FlushAsync(scanToken);

        var responseBuffer = new byte[4096];
        var responseLength = 0;
        while (responseLength < responseBuffer.Length)
        {
            var read = await network.ReadAsync(
                responseBuffer.AsMemory(
                    responseLength,
                    responseBuffer.Length - responseLength),
                scanToken);
            if (read == 0)
            {
                break;
            }

            responseLength += read;
            if (responseBuffer.AsSpan(0, responseLength).Contains((byte)0))
            {
                break;
            }
        }
        var response = Encoding.UTF8
            .GetString(responseBuffer, 0, responseLength)
            .TrimEnd('\0', '\r', '\n');
        if (response.EndsWith(" OK", StringComparison.OrdinalIgnoreCase))
        {
            return AntivirusScanResult.Clean();
        }

        if (response.EndsWith(" FOUND", StringComparison.OrdinalIgnoreCase))
        {
            var separator = response.IndexOf(':');
            var threat = separator >= 0
                ? response[(separator + 1)..^" FOUND".Length].Trim()
                : "MalwareDetected";
            return AntivirusScanResult.Infected(threat);
        }

        throw new InvalidOperationException(
            $"ClamAV returned an unexpected response: {response}");
    }
}

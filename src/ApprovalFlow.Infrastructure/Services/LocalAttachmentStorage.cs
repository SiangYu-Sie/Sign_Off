using System.Security.Cryptography;
using ApprovalFlow.Application.Attachments;

namespace ApprovalFlow.Infrastructure.Services;

public sealed class LocalAttachmentStorage : IAttachmentStorage
{
    private readonly string _rootPath;

    public LocalAttachmentStorage(string rootPath)
    {
        _rootPath = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<StoredAttachment> SaveAsync(
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        var relativePath = Path.Combine(
            "quarantine",
            DateTime.UtcNow.ToString("yyyy"),
            DateTime.UtcNow.ToString("MM"),
            $"{Guid.NewGuid():N}{extension}");
        var fullPath = ResolvePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var output = new FileStream(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var buffer = new byte[81920];
        long size = 0;
        while (true)
        {
            var read = await content.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            size += read;
        }

        return new StoredAttachment(
            relativePath.Replace('\\', '/'),
            Convert.ToHexString(hash.GetHashAndReset()),
            size);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        var fullPath = ResolvePath(storageKey);
        Stream? stream = File.Exists(fullPath)
            ? new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        var fullPath = ResolvePath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public Task<string> MoveToCleanAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        var normalized = storageKey.Replace('\\', '/');
        if (normalized.StartsWith("clean/", StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(ResolvePath(normalized)))
            {
                throw new FileNotFoundException(
                    "Clean attachment does not exist.");
            }

            return Task.FromResult(normalized);
        }

        var cleanKey = normalized.StartsWith(
            "quarantine/",
            StringComparison.OrdinalIgnoreCase)
            ? $"clean/{normalized["quarantine/".Length..]}"
            : $"clean/legacy/{normalized}";
        var sourcePath = ResolvePath(normalized);
        var targetPath = ResolvePath(cleanKey);
        if (!File.Exists(sourcePath) && File.Exists(targetPath))
        {
            return Task.FromResult(cleanKey);
        }

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException(
                "Quarantined attachment does not exist.",
                sourcePath);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        File.Move(sourcePath, targetPath);
        return Task.FromResult(cleanKey);
    }

    private string ResolvePath(string storageKey)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, storageKey));
        var relativePath = Path.GetRelativePath(_rootPath, fullPath);
        if (Path.IsPathRooted(relativePath)
            || relativePath == ".."
            || relativePath.StartsWith(
                $"..{Path.DirectorySeparatorChar}",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Attachment path is outside the configured root.");
        }

        return fullPath;
    }
}

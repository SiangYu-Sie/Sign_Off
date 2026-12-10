using System.Text;
using ApprovalFlow.Infrastructure.Services;

namespace ApprovalFlow.UnitTests.Infrastructure;

public sealed class LocalAttachmentStorageTests
{
    [Fact]
    public async Task SaveOpenAndDelete_RoundTripsFileAndHash()
    {
        var root = Path.Combine(Path.GetTempPath(), $"approval-flow-{Guid.NewGuid():N}");
        try
        {
            var storage = new LocalAttachmentStorage(root);
            await using var source = new MemoryStream(Encoding.UTF8.GetBytes("approval-flow"));

            var stored = await storage.SaveAsync(source, "proof.pdf", CancellationToken.None);
            Assert.StartsWith("quarantine/", stored.StorageKey);
            await using (var opened = await storage.OpenReadAsync(
                stored.StorageKey,
                CancellationToken.None))
            {
                Assert.NotNull(opened);
                using var reader = new StreamReader(opened!, Encoding.UTF8);
                Assert.Equal("approval-flow", await reader.ReadToEndAsync());
            }

            Assert.Equal(13, stored.Size);
            Assert.Equal(64, stored.Sha256.Length);

            var cleanKey = await storage.MoveToCleanAsync(
                stored.StorageKey,
                CancellationToken.None);
            Assert.StartsWith("clean/", cleanKey);
            Assert.Null(await storage.OpenReadAsync(
                stored.StorageKey,
                CancellationToken.None));
            Assert.Equal(
                cleanKey,
                await storage.MoveToCleanAsync(
                    stored.StorageKey,
                    CancellationToken.None));

            await storage.DeleteAsync(cleanKey, CancellationToken.None);
            Assert.Null(await storage.OpenReadAsync(cleanKey, CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task OpenRead_RejectsPathOutsideStorageRoot()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            $"approval-flow-{Guid.NewGuid():N}");
        try
        {
            var storage = new LocalAttachmentStorage(root);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                storage.OpenReadAsync(
                    "../outside.pdf",
                    CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}

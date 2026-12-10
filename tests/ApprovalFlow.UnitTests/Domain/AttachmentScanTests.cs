using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class AttachmentScanTests
{
    [Fact]
    public void CleanScan_PromotesStorageAndCompletesState()
    {
        var now = DateTime.UtcNow;
        var attachment = Create(now);

        attachment.ClaimScan(now, TimeSpan.FromMinutes(5));
        attachment.MarkClean("clean/2026/07/file.pdf", now.AddSeconds(1));

        Assert.Equal(AttachmentScanStatus.Clean, attachment.ScanStatus);
        Assert.Equal("clean/2026/07/file.pdf", attachment.StorageKey);
        Assert.Equal(1, attachment.ScanAttemptCount);
        Assert.Null(attachment.ScanLockedUntilUtc);
    }

    [Fact]
    public void InfectedScan_RemainsQuarantined()
    {
        var now = DateTime.UtcNow;
        var attachment = Create(now);
        attachment.ClaimScan(now, TimeSpan.FromMinutes(5));

        attachment.MarkInfected("EICAR-Test-Signature", now);

        Assert.Equal(AttachmentScanStatus.Infected, attachment.ScanStatus);
        Assert.StartsWith("quarantine/", attachment.StorageKey);
        Assert.Equal("EICAR-Test-Signature", attachment.ScanDetail);
    }

    [Fact]
    public void ScanError_RetriesBeforeMaximumThenCanBeReset()
    {
        var now = DateTime.UtcNow;
        var attachment = Create(now);
        attachment.ClaimScan(now, TimeSpan.FromMinutes(5));
        attachment.MarkScanError(
            "scanner unavailable",
            now,
            maxAttempts: 1,
            retryDelay: TimeSpan.FromMinutes(1));

        Assert.Equal(AttachmentScanStatus.Error, attachment.ScanStatus);

        attachment.RetryScan(now.AddMinutes(2));

        Assert.Equal(AttachmentScanStatus.Pending, attachment.ScanStatus);
        Assert.Equal(0, attachment.ScanAttemptCount);
        Assert.Null(attachment.ScanDetail);
    }

    [Fact]
    public void PendingAttachment_CannotBeMarkedCleanWithoutClaim()
    {
        var attachment = Create(DateTime.UtcNow);

        Assert.Throws<DomainException>(() =>
            attachment.MarkClean(
                "clean/2026/07/file.pdf",
                DateTime.UtcNow));
    }

    private static Attachment Create(DateTime createdAtUtc) =>
        new(
            Guid.NewGuid(),
            "proof.pdf",
            "application/pdf",
            100,
            "quarantine/2026/07/file.pdf",
            new string('A', 64),
            createdAtUtc);
}

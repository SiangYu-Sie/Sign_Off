using ApprovalFlow.Domain.Common;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.Domain.Entities;

public sealed class Attachment
{
    private Attachment() { }

    public Attachment(
        Guid requestId,
        string fileName,
        string contentType,
        long size,
        string storageKey,
        string sha256,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        RequestId = requestId;
        FileName = fileName.Trim();
        ContentType = contentType.Trim();
        Size = size;
        StorageKey = storageKey.Trim();
        Sha256 = sha256.Trim();
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        ScanStatus = AttachmentScanStatus.Pending;
        NextScanAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid RequestId { get; private set; }
    public FormRequest Request { get; private set; } = null!;
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long Size { get; private set; }
    public string StorageKey { get; private set; } = string.Empty;
    public string Sha256 { get; private set; } = string.Empty;
    public AttachmentScanStatus ScanStatus { get; private set; }
    public int ScanAttemptCount { get; private set; }
    public DateTime NextScanAtUtc { get; private set; }
    public DateTime? ScanLockedUntilUtc { get; private set; }
    public DateTime? ScannedAtUtc { get; private set; }
    public string? ScanDetail { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void ClaimScan(DateTime occurredAtUtc, TimeSpan lease)
    {
        var now = AsUtc(occurredAtUtc);
        var canClaim =
            (ScanStatus == AttachmentScanStatus.Pending
                && NextScanAtUtc <= now)
            || (ScanStatus == AttachmentScanStatus.Scanning
                && ScanLockedUntilUtc <= now);
        if (!canClaim)
        {
            throw new DomainException("Attachment is not ready for scanning.");
        }

        ScanStatus = AttachmentScanStatus.Scanning;
        ScanAttemptCount++;
        ScanLockedUntilUtc = now.Add(lease);
    }

    public void MarkClean(string cleanStorageKey, DateTime occurredAtUtc)
    {
        EnsureScanning();
        ArgumentException.ThrowIfNullOrWhiteSpace(cleanStorageKey);
        StorageKey = cleanStorageKey.Trim();
        ScanStatus = AttachmentScanStatus.Clean;
        ScannedAtUtc = AsUtc(occurredAtUtc);
        ScanLockedUntilUtc = null;
        ScanDetail = null;
    }

    public void MarkInfected(string threatName, DateTime occurredAtUtc)
    {
        EnsureScanning();
        ArgumentException.ThrowIfNullOrWhiteSpace(threatName);
        ScanStatus = AttachmentScanStatus.Infected;
        ScannedAtUtc = AsUtc(occurredAtUtc);
        ScanLockedUntilUtc = null;
        ScanDetail = LimitDetail(threatName);
    }

    public void MarkScanError(
        string error,
        DateTime occurredAtUtc,
        int maxAttempts,
        TimeSpan retryDelay)
    {
        EnsureScanning();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        var now = AsUtc(occurredAtUtc);
        ScanLockedUntilUtc = null;
        ScanDetail = LimitDetail(error);
        if (ScanAttemptCount >= maxAttempts)
        {
            ScanStatus = AttachmentScanStatus.Error;
            ScannedAtUtc = now;
            NextScanAtUtc = now;
            return;
        }

        ScanStatus = AttachmentScanStatus.Pending;
        NextScanAtUtc = now.Add(retryDelay);
    }

    public void RetryScan(DateTime occurredAtUtc)
    {
        if (ScanStatus is AttachmentScanStatus.Clean
            or AttachmentScanStatus.Scanning)
        {
            throw new DomainException(
                "Clean or currently scanning attachments cannot be rescanned.");
        }

        ScanStatus = AttachmentScanStatus.Pending;
        ScanAttemptCount = 0;
        NextScanAtUtc = AsUtc(occurredAtUtc);
        ScanLockedUntilUtc = null;
        ScannedAtUtc = null;
        ScanDetail = null;
    }

    private void EnsureScanning()
    {
        if (ScanStatus != AttachmentScanStatus.Scanning)
        {
            throw new DomainException("Attachment is not being scanned.");
        }
    }

    private static string LimitDetail(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
    }

    private static DateTime AsUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);
}

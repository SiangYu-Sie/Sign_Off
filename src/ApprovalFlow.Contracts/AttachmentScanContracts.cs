namespace ApprovalFlow.Contracts;

public sealed record AttachmentScanListResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<AttachmentScanResponse> Items);

public sealed record AttachmentScanResponse(
    Guid Id,
    Guid RequestId,
    string FileName,
    string ContentType,
    long Size,
    string Sha256,
    string ScanStatus,
    int ScanAttemptCount,
    DateTime NextScanAtUtc,
    DateTime? ScannedAtUtc,
    string? ScanDetail,
    DateTime CreatedAtUtc,
    string RowVersion);

namespace ApprovalFlow.Application.Attachments;

public interface IAttachmentStorage
{
    Task<StoredAttachment> SaveAsync(
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken);

    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
    Task<string> MoveToCleanAsync(
        string storageKey,
        CancellationToken cancellationToken);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}

public sealed record StoredAttachment(string StorageKey, string Sha256, long Size);

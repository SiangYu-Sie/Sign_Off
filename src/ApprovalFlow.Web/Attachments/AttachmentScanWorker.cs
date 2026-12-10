using ApprovalFlow.Application.Attachments;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.Web.Attachments;

public sealed class AttachmentScanWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<AntivirusOptions> options,
    ILogger<AttachmentScanWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(
            Math.Clamp(options.Value.PollIntervalSeconds, 5, 300));
        while (!stoppingToken.IsCancellationRequested)
        {
            if (options.Value.Enabled)
            {
                try
                {
                    await ProcessBatchAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (
                    stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        exception,
                        "Unexpected failure while processing attachment scans.");
                }
            }

            await Task.Delay(interval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<ApprovalFlowDbContext>();
        var storage = scope.ServiceProvider
            .GetRequiredService<IAttachmentStorage>();
        var scanner = scope.ServiceProvider
            .GetRequiredService<IAntivirusScanner>();
        var now = DateTime.UtcNow;
        var ids = await dbContext.Attachments
            .AsNoTracking()
            .Where(x =>
                x.ScanStatus == AttachmentScanStatus.Pending
                    && x.NextScanAtUtc <= now
                || x.ScanStatus == AttachmentScanStatus.Scanning
                    && x.ScanLockedUntilUtc <= now)
            .OrderBy(x => x.NextScanAtUtc)
            .ThenBy(x => x.CreatedAtUtc)
            .Select(x => x.Id)
            .Take(Math.Clamp(options.Value.BatchSize, 1, 50))
            .ToListAsync(cancellationToken);

        foreach (var id in ids)
        {
            await ProcessOneAsync(
                id,
                dbContext,
                storage,
                scanner,
                cancellationToken);
        }
    }

    private async Task ProcessOneAsync(
        Guid id,
        ApprovalFlowDbContext dbContext,
        IAttachmentStorage storage,
        IAntivirusScanner scanner,
        CancellationToken cancellationToken)
    {
        var attachment = await dbContext.Attachments.SingleOrDefaultAsync(
            x => x.Id == id,
            cancellationToken);
        if (attachment is null)
        {
            return;
        }

        try
        {
            attachment.ClaimScan(DateTime.UtcNow, TimeSpan.FromMinutes(5));
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return;
        }

        try
        {
            await using var stream = await storage.OpenReadAsync(
                attachment.StorageKey,
                cancellationToken)
                ?? throw new FileNotFoundException(
                    "Attachment content does not exist.");
            var result = await scanner.ScanAsync(
                stream,
                attachment.FileName,
                attachment.ContentType,
                cancellationToken);
            if (result.IsClean)
            {
                var cleanStorageKey = await storage.MoveToCleanAsync(
                    attachment.StorageKey,
                    cancellationToken);
                attachment.MarkClean(cleanStorageKey, DateTime.UtcNow);
            }
            else
            {
                attachment.MarkInfected(
                    result.ThreatName ?? "MalwareDetected",
                    DateTime.UtcNow);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var exponent = Math.Clamp(attachment.ScanAttemptCount - 1, 0, 6);
            attachment.MarkScanError(
                exception.Message,
                DateTime.UtcNow,
                Math.Clamp(options.Value.MaxAttempts, 1, 20),
                TimeSpan.FromMinutes(Math.Pow(2, exponent)));
            await dbContext.SaveChangesAsync(CancellationToken.None);
            logger.LogWarning(
                exception,
                "Attachment {AttachmentId} scan failed on attempt {AttemptCount}.",
                attachment.Id,
                attachment.ScanAttemptCount);
        }
    }
}

using ApprovalFlow.Application.Notifications;
using ApprovalFlow.Domain.Enums;
using ApprovalFlow.Domain.Common;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApprovalFlow.Web.Notifications;

public sealed class EmailNotificationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<GraphEmailOptions> options,
    ILogger<EmailNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var pollInterval = TimeSpan.FromSeconds(
            Math.Clamp(options.Value.PollIntervalSeconds, 5, 300));
        while (!stoppingToken.IsCancellationRequested)
        {
            if (options.Value.Enabled)
            {
                try
                {
                    await ProcessBatchAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        exception,
                        "Unexpected failure while processing email outbox.");
                }
            }

            await Task.Delay(pollInterval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<ApprovalFlowDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var now = DateTime.UtcNow;
        var batchSize = Math.Clamp(options.Value.BatchSize, 1, 100);
        var notificationIds = await dbContext.EmailNotifications
            .AsNoTracking()
            .Where(x =>
                x.Status == EmailNotificationStatus.Pending
                    && x.NextAttemptAtUtc <= now
                || x.Status == EmailNotificationStatus.Processing
                    && x.LockedUntilUtc <= now)
            .OrderBy(x => x.NextAttemptAtUtc)
            .ThenBy(x => x.CreatedAtUtc)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var notificationId in notificationIds)
        {
            await ProcessOneAsync(
                notificationId,
                dbContext,
                sender,
                cancellationToken);
        }
    }

    public async Task ProcessOneAsync(
        Guid notificationId,
        ApprovalFlowDbContext dbContext,
        IEmailSender sender,
        CancellationToken cancellationToken)
    {
        var notification = await dbContext.EmailNotifications
            .SingleOrDefaultAsync(x => x.Id == notificationId, cancellationToken);
        if (notification is null)
        {
            return;
        }

        if (notification.Status != EmailNotificationStatus.Pending
            && !(notification.Status == EmailNotificationStatus.Processing && notification.LockedUntilUtc <= DateTime.UtcNow))
            return;

        try
        {
            if (await NotificationWithdrawalGuard.IsObsoleteAsync(notification, dbContext, cancellationToken))
            {
                notification.CancelUnsent();
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }
            notification.Claim(DateTime.UtcNow, TimeSpan.FromMinutes(5));
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return;
        }
        catch (DomainException)
        {
            dbContext.ChangeTracker.Clear();
            return;
        }

        try
        {
            if (await NotificationWithdrawalGuard.IsObsoleteAsync(notification, dbContext, cancellationToken))
            {
                notification.CancelUnsent();
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }
            await sender.SendAsync(
                notification.RecipientEmail,
                notification.Subject,
                notification.BodyHtml,
                cancellationToken);
            notification.MarkSent(DateTime.UtcNow);
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Email notification {NotificationId} was sent.",
                notification.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            logger.LogWarning("Email notification {NotificationId} changed while processing; delivery may already have occurred.", notificationId);
        }
        catch (Exception exception)
        {
            var exponent = Math.Clamp(notification.AttemptCount - 1, 0, 6);
            var retryDelay = TimeSpan.FromMinutes(Math.Pow(2, exponent));
            if (await NotificationWithdrawalGuard.IsObsoleteAsync(notification, dbContext, CancellationToken.None))
                notification.CancelUnsent();
            else notification.MarkFailed(
                exception.Message,
                DateTime.UtcNow,
                Math.Clamp(options.Value.MaxAttempts, 1, 20),
                retryDelay);
            await dbContext.SaveChangesAsync(CancellationToken.None);
            logger.LogWarning(
                exception,
                "Email notification {NotificationId} failed on attempt {AttemptCount}.",
                notification.Id,
                notification.AttemptCount);
        }
    }
}

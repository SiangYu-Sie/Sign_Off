using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ApprovalFlow.Web.Concurrency;

internal static class DefinitionMutation
{
    // Update the aggregate before inserting children or changing published statuses.
    // SQL Server holds this write lock until the caller commits, and RowVersion
    // rejects a concurrent caller that loaded the same aggregate earlier.
    public static async Task<IDbContextTransaction> BeginAsync<TEntity>(
        ApprovalFlowDbContext db, TEntity definition, CancellationToken cancellationToken)
        where TEntity : class
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var formType = definition switch
            {
                FormDefinition form => form.Code,
                WorkflowDefinition workflow => workflow.FormType,
                _ => throw new InvalidOperationException("Unsupported definition type.")
            };
            // Serialize schema checks across the form and its workflows. The lock is
            // acquired before any aggregate write and released with this transaction.
            await SchemaPublicationLock.AcquireAsync(db, formType, cancellationToken);
            var updatedAt = db.Entry(definition).Property<DateTime>("UpdatedAtUtc");
            updatedAt.CurrentValue = DateTime.UtcNow;
            updatedAt.IsModified = true;
            await db.SaveChangesAsync(cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }
}

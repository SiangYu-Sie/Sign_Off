using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Concurrency;

internal static class SchemaPublicationLock
{
    public static Task AcquireAsync(ApprovalFlowDbContext db, string formType, CancellationToken cancellationToken)
    {
        if (db.Database.IsSqlite()) return Task.CompletedTask;
        var resource = "ApprovalFlow:Schema:" + formType.Trim().ToUpperInvariant();
        // Transaction-owned: callers must begin a transaction before acquiring it.
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource={resource}, @LockMode=N'Exclusive',
                @LockOwner=N'Transaction', @LockTimeout=10000;
            IF @result < 0 THROW 51001, 'Schema publication is busy. Reload and retry.', 1;
            """, cancellationToken);
    }
}

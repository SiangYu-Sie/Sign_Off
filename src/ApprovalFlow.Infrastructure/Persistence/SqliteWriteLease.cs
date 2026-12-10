using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Infrastructure.Persistence;

public sealed class SqliteWriteConflictException : TimeoutException { }

// All app instances coordinate SQLite validation reads and subsequent writes with one file lease.
// SQLite transactions and optimistic versions remain the database-level protection.
public static class SqliteWriteLease
{
    public static async Task<IAsyncDisposable> AcquireAsync(ApprovalFlowDbContext db, CancellationToken token)
    {
        if (!db.Database.IsSqlite()) return new EmptyLease();
        var source = db.Database.GetDbConnection().DataSource;
        if (source == ":memory:") return new EmptyLease();
        var path = Path.GetFullPath(source) + ".write.lock";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var until = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            token.ThrowIfCancellationRequested();
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (DateTime.UtcNow < until) { await Task.Delay(25, token); }
            catch (IOException) { throw new SqliteWriteConflictException(); }
        }
    }
    private sealed class EmptyLease : IAsyncDisposable { public ValueTask DisposeAsync() => ValueTask.CompletedTask; }
}

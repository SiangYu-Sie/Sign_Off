using ApprovalFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApprovalFlow.IntegrationChecks;

internal sealed class ApprovalCommandBarrier : SaveChangesInterceptor
{
    private readonly object _gate = new();
    private string? _key;
    private int _arrivals;
    private TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string? FailReceiptKey { get; set; }

    public void Arm(string key)
    {
        lock (_gate)
        {
            _key = key; _arrivals = 0;
            _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var entries = eventData.Context!.ChangeTracker.Entries<ApprovalAction>().ToList();
        if (FailReceiptKey is not null && entries.Any(x => x.State == EntityState.Modified
            && x.Entity.IdempotencyKey == FailReceiptKey && x.Entity.ResultJson is not null))
        {
            FailReceiptKey = null;
            throw new InvalidOperationException("Injected receipt persistence failure.");
        }
        Task? ready = null;
        lock (_gate)
        {
            if (_key is not null && entries.Any(x => x.State == EntityState.Added && x.Entity.IdempotencyKey == _key))
            {
                ready = _ready.Task;
                if (++_arrivals == 2) { _key = null; _ready.TrySetResult(); }
            }
        }
        if (ready is not null) await ready.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        return result;
    }
}

using System.Text.Json;
using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApprovalFlow.IntegrationChecks;

// Registered only by this check host. A separate SQL connection wins after the API has read its version.
internal sealed class RequestConcurrencyRace(DbContextOptions<ApprovalFlowDbContext> options) : SaveChangesInterceptor
{
    private readonly object _gate = new();
    private Guid _requestId;
    public int TriggerCount { get; private set; }

    public void Arm(Guid requestId)
    {
        lock (_gate) _requestId = requestId;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Guid target;
        lock (_gate)
        {
            target = _requestId;
            if (target == Guid.Empty || eventData.Context is null
                || !eventData.Context.ChangeTracker.Entries<FormRequest>().Any(x =>
                    x.Entity.Id == target && x.State == EntityState.Modified))
                return result;
            _requestId = Guid.Empty;
        }

        await using var winner = new ApprovalFlowDbContext(options);
        var request = await winner.FormRequests.Include(x => x.DynamicFormData)
            .SingleAsync(x => x.Id == target, cancellationToken);
        var values = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.DynamicFormData!.ValuesJson)!;
        values["field0"] = "另一位使用者的內容";
        request.DynamicFormData.Update(JsonSerializer.Serialize(values));
        request.Touch(DateTime.UtcNow.AddSeconds(1));
        await winner.SaveChangesAsync(cancellationToken);
        TriggerCount++;
        return result;
    }
}

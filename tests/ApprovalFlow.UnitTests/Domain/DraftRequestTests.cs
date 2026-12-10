using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class DraftRequestTests
{
    [Fact]
    public void LeaveDraft_AllowsIncompleteFields()
    {
        var draft = new LeaveRequest(Guid.NewGuid());

        Assert.Null(draft.LeaveType);
        Assert.Null(draft.StartAtUtc);
        Assert.Null(draft.DelegateUserId);
    }

    [Fact]
    public void PurchaseDraft_AllowsNoItems()
    {
        var draft = new PurchaseRequest(Guid.NewGuid());

        Assert.Empty(draft.Items);
        Assert.Equal(0m, draft.TotalAmount);
    }
}

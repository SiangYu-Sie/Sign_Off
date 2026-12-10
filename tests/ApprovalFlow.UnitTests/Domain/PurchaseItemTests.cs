using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class PurchaseItemTests
{
    [Fact]
    public void Constructor_CalculatesLineTotalOnServerSide()
    {
        var item = new PurchaseItem(
            Guid.NewGuid(),
            1,
            "筆記型電腦",
            "32GB RAM",
            2,
            "台",
            32_000m);

        Assert.Equal(64_000m, item.LineTotal);
    }

    [Fact]
    public void PurchaseRequest_RecalculatesTotalFromItems()
    {
        var requestId = Guid.NewGuid();
        var purchase = new PurchaseRequest(
            requestId,
            "開發設備",
            new DateOnly(2026, 8, 15),
            null);
        purchase.Items.Add(new PurchaseItem(
            requestId,
            1,
            "筆記型電腦",
            "32GB RAM",
            2,
            "台",
            32_000m));

        purchase.RecalculateTotal();

        Assert.Equal(64_000m, purchase.TotalAmount);
    }
}

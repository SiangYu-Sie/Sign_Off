using ApprovalFlow.Domain.Common;

namespace ApprovalFlow.Domain.Entities;

public sealed class PurchaseItem
{
    private PurchaseItem() { }

    public PurchaseItem(
        Guid formRequestId,
        int lineNo,
        string name,
        string specification,
        decimal quantity,
        string unit,
        decimal unitPrice)
    {
        if (quantity <= 0)
        {
            throw new DomainException("Quantity must be greater than zero.");
        }

        if (unitPrice < 0)
        {
            throw new DomainException("Unit price cannot be negative.");
        }

        Id = Guid.NewGuid();
        FormRequestId = formRequestId;
        LineNo = lineNo;
        Name = name.Trim();
        Specification = specification.Trim();
        Quantity = quantity;
        Unit = unit.Trim();
        UnitPrice = unitPrice;
        LineTotal = decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
    }

    public Guid Id { get; private set; }
    public Guid FormRequestId { get; private set; }
    public PurchaseRequest PurchaseRequest { get; private set; } = null!;
    public int LineNo { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Specification { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal { get; private set; }
}

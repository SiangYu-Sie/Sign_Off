namespace ApprovalFlow.Domain.Entities;

public sealed class PurchaseRequest
{
    private PurchaseRequest() { }

    public PurchaseRequest(Guid formRequestId)
    {
        FormRequestId = formRequestId;
    }

    public PurchaseRequest(Guid formRequestId, string purpose, DateOnly requiredDate, string? vendorName)
        : this(formRequestId)
    {
        Update(purpose, requiredDate, vendorName);
    }

    public Guid FormRequestId { get; private set; }
    public FormRequest FormRequest { get; private set; } = null!;
    public string? Purpose { get; private set; }
    public DateOnly? RequiredDate { get; private set; }
    public string? VendorName { get; private set; }
    public decimal TotalAmount { get; private set; }
    public ICollection<PurchaseItem> Items { get; private set; } = [];

    public void Update(string? purpose, DateOnly? requiredDate, string? vendorName)
    {
        Purpose = string.IsNullOrWhiteSpace(purpose) ? null : purpose.Trim();
        RequiredDate = requiredDate;
        VendorName = string.IsNullOrWhiteSpace(vendorName) ? null : vendorName.Trim();
    }

    public void RecalculateTotal() => TotalAmount = Items.Sum(item => item.LineTotal);
}

namespace InvoiceApi.Models;

public class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }

    public string Number { get; set; } = string.Empty;  // e.g. INV-2024-0042, tenant-scoped
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string? CustomerReference { get; set; }  // their PO number or whatever they call it

    public DateOnly IssuedOn { get; set; }
    public DateOnly DueOn { get; set; }

    public List<LineItem> Lines { get; set; } = [];

    public decimal Subtotal => Lines.Sum(l => l.Total);
    public decimal TaxAmount { get; set; }
    public decimal Total => Subtotal + TaxAmount;

    public string Currency { get; set; } = "USD";
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
}

public class LineItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;

    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Total => Quantity * UnitPrice;

    public int SortOrder { get; set; }
}

public enum InvoiceStatus
{
    Draft,
    Sent,
    Viewed,
    PartiallyPaid,
    Paid,
    Overdue,
    Cancelled,
    Disputed
}

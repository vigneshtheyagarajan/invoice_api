namespace InvoiceApi.Models;

// ── Requests ──────────────────────────────────────────────────────────────────

public record CreateInvoiceRequest(
    string CustomerName,
    string CustomerEmail,
    string? CustomerReference,
    DateOnly IssuedOn,
    DateOnly DueOn,
    string Currency,
    List<LineItemRequest> Lines,
    decimal TaxAmount,
    string? Notes
);

public record LineItemRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    int SortOrder = 0
);

public record UpdateStatusRequest(
    InvoiceStatus NewStatus,
    string? Note  // optional audit note, stored in log / future audit trail
);

public record ListInvoicesRequest
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public InvoiceStatus? Status { get; init; }
    public string? CustomerName { get; init; }
    public DateOnly? IssuedFrom { get; init; }
    public DateOnly? IssuedTo { get; init; }
    public string SortBy { get; init; } = "CreatedAt";
    public bool Descending { get; init; } = true;
}

// ── Responses ─────────────────────────────────────────────────────────────────

// Slim version for the list view - don't send line items when listing 100 invoices
public record InvoiceSummary(
    Guid Id,
    string Number,
    string CustomerName,
    string CustomerEmail,
    DateOnly IssuedOn,
    DateOnly DueOn,
    decimal Total,
    string Currency,
    InvoiceStatus Status,
    DateTime CreatedAt
);

// Full detail view
public record InvoiceDetail(
    Guid Id,
    string Number,
    string CustomerName,
    string CustomerEmail,
    string? CustomerReference,
    DateOnly IssuedOn,
    DateOnly DueOn,
    List<LineItemDetail> Lines,
    decimal Subtotal,
    decimal TaxAmount,
    decimal Total,
    string Currency,
    InvoiceStatus Status,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string CreatedBy,
    IEnumerable<InvoiceStatus> AvailableTransitions  // tell the client what's valid next
);

public record LineItemDetail(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Total,
    int SortOrder
);

public record PagedResult<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages
);

public record DashboardStats(
    int TotalInvoices,
    decimal TotalRevenue,         // sum of Paid invoices
    decimal OutstandingAmount,    // sum of Sent + Viewed + PartiallyPaid
    decimal OverdueAmount,
    int OverdueCount,
    Dictionary<string, int> ByStatus,
    List<MonthlyRevenue> Last6Months
);

public record MonthlyRevenue(string Month, decimal Amount);

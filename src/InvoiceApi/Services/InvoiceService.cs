using InvoiceApi.Data;
using InvoiceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace InvoiceApi.Services;

public class InvoiceService(AppDb db, ITenantContext tenant, InvoiceNumberGenerator numberGen, ILogger<InvoiceService> log)
{
    public async Task<InvoiceDetail> CreateAsync(CreateInvoiceRequest req)
    {
        var number = await numberGen.NextAsync();

        var invoice = new Invoice
        {
            TenantId = tenant.TenantId,
            Number = number,
            CustomerName = req.CustomerName,
            CustomerEmail = req.CustomerEmail,
            CustomerReference = req.CustomerReference,
            IssuedOn = req.IssuedOn,
            DueOn = req.DueOn,
            Currency = req.Currency.ToUpperInvariant(),
            TaxAmount = req.TaxAmount,
            Notes = req.Notes,
            Status = InvoiceStatus.Draft,
            CreatedBy = tenant.UserId,
            Lines = req.Lines.Select((l, i) => new LineItem
            {
                Description = l.Description,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                SortOrder = l.SortOrder != 0 ? l.SortOrder : i
            }).ToList()
        };

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        log.LogInformation("Invoice {Number} created for tenant {TenantId}", number, tenant.TenantId);

        return ToDetail(invoice);
    }

    public async Task<PagedResult<InvoiceSummary>> ListAsync(ListInvoicesRequest req)
    {
        var query = db.Invoices.AsNoTracking().AsQueryable();  // query filter handles tenant scoping

        if (req.Status.HasValue)
            query = query.Where(i => i.Status == req.Status.Value);

        if (!string.IsNullOrWhiteSpace(req.CustomerName))
            query = query.Where(i => i.CustomerName.Contains(req.CustomerName));

        if (req.IssuedFrom.HasValue)
            query = query.Where(i => i.IssuedOn >= req.IssuedFrom.Value);

        if (req.IssuedTo.HasValue)
            query = query.Where(i => i.IssuedOn <= req.IssuedTo.Value);

        var total = await query.CountAsync();

        query = req.SortBy.ToLower() switch
        {
            "duedon"       => req.Descending ? query.OrderByDescending(i => i.DueOn)        : query.OrderBy(i => i.DueOn),
            "customername" => req.Descending ? query.OrderByDescending(i => i.CustomerName) : query.OrderBy(i => i.CustomerName),
            "total"        => req.Descending ? query.OrderByDescending(i => i.TaxAmount)    : query.OrderBy(i => i.TaxAmount),  // approximation; real total needs computed col
            _              => req.Descending ? query.OrderByDescending(i => i.CreatedAt)    : query.OrderBy(i => i.CreatedAt),
        };

        var page = req.Page < 1 ? 1 : req.Page;
        var size = Math.Clamp(req.PageSize, 1, 100);

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .Select(i => new InvoiceSummary(
                i.Id,
                i.Number,
                i.CustomerName,
                i.CustomerEmail,
                i.IssuedOn,
                i.DueOn,
                i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount,
                i.Currency,
                i.Status,
                i.CreatedAt
            ))
            .ToListAsync();

        return new PagedResult<InvoiceSummary>(items, page, size, total, (int)Math.Ceiling((double)total / size));
    }

    public async Task<InvoiceDetail?> GetAsync(Guid id)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .FirstOrDefaultAsync(i => i.Id == id);

        return invoice is null ? null : ToDetail(invoice);
    }

    public async Task<InvoiceDetail?> UpdateStatusAsync(Guid id, UpdateStatusRequest req)
    {
        var invoice = await db.Invoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice is null) return null;

        if (!InvoiceStatusRules.CanTransition(invoice.Status, req.NewStatus))
            throw new InvalidOperationException(
                $"Cannot move invoice from {invoice.Status} to {req.NewStatus}.");

        var oldStatus = invoice.Status;
        invoice.Status = req.NewStatus;
        invoice.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        log.LogInformation(
            "Invoice {Number} status changed from {From} to {To} by {User}",
            invoice.Number, oldStatus, req.NewStatus, tenant.UserId);

        return ToDetail(invoice);
    }

    public async Task<DashboardStats> GetDashboardAsync()
    {
        var invoices = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Lines)
            .ToListAsync();

        var paidStatuses = new[] { InvoiceStatus.Paid };
        var outstandingStatuses = new[] { InvoiceStatus.Sent, InvoiceStatus.Viewed, InvoiceStatus.PartiallyPaid };

        var sixMonthsAgo = DateTime.UtcNow.AddMonths(-6);

        var monthly = invoices
            .Where(i => i.Status == InvoiceStatus.Paid && i.UpdatedAt >= sixMonthsAgo)
            .GroupBy(i => new { i.UpdatedAt.Year, i.UpdatedAt.Month })
            .Select(g => new MonthlyRevenue(
                $"{g.Key.Year}-{g.Key.Month:D2}",
                g.Sum(i => i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount)
            ))
            .OrderBy(m => m.Month)
            .ToList();

        return new DashboardStats(
            TotalInvoices: invoices.Count,
            TotalRevenue: invoices
                .Where(i => paidStatuses.Contains(i.Status))
                .Sum(i => i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount),
            OutstandingAmount: invoices
                .Where(i => outstandingStatuses.Contains(i.Status))
                .Sum(i => i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount),
            OverdueAmount: invoices
                .Where(i => i.Status == InvoiceStatus.Overdue)
                .Sum(i => i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount),
            OverdueCount: invoices.Count(i => i.Status == InvoiceStatus.Overdue),
            ByStatus: invoices
                .GroupBy(i => i.Status.ToString())
                .ToDictionary(g => g.Key, g => g.Count()),
            Last6Months: monthly
        );
    }

    private static InvoiceDetail ToDetail(Invoice i) => new(
        i.Id,
        i.Number,
        i.CustomerName,
        i.CustomerEmail,
        i.CustomerReference,
        i.IssuedOn,
        i.DueOn,
        i.Lines.OrderBy(l => l.SortOrder).Select(l => new LineItemDetail(
            l.Id, l.Description, l.Quantity, l.UnitPrice, l.Quantity * l.UnitPrice, l.SortOrder
        )).ToList(),
        i.Lines.Sum(l => l.Quantity * l.UnitPrice),
        i.TaxAmount,
        i.Lines.Sum(l => l.Quantity * l.UnitPrice) + i.TaxAmount,
        i.Currency,
        i.Status,
        i.Notes,
        i.CreatedAt,
        i.UpdatedAt,
        i.CreatedBy,
        InvoiceStatusRules.ValidTransitionsFrom(i.Status)
    );
}

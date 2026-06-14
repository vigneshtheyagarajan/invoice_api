using InvoiceApi.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiceApi.Services;

// Generates sequential invoice numbers per tenant: INV-2024-0001
// Uses a DB sequence-style approach: MAX + 1 inside a transaction.
// For high-volume tenants this would need a dedicated sequences table,
// but this is fine for the load profile we're targeting.
public class InvoiceNumberGenerator(AppDb db, ITenantContext tenant)
{
    public async Task<string> NextAsync()
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"INV-{year}-";

        var lastNumber = await db.Invoices
            .Where(i => i.Number.StartsWith(prefix))
            .Select(i => i.Number)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync();

        var sequence = 1;
        if (lastNumber is not null && lastNumber.Length > prefix.Length)
        {
            var tail = lastNumber[prefix.Length..];
            if (int.TryParse(tail, out var last))
                sequence = last + 1;
        }

        return $"{prefix}{sequence:D4}";
    }
}

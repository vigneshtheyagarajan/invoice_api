using InvoiceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace InvoiceApi.Data;

public class AppDb : DbContext
{
    private readonly Guid _tenantId;

    public AppDb(DbContextOptions<AppDb> options, ITenantContext tenant) : base(options)
    {
        _tenantId = tenant.TenantId;
    }

    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<LineItem> LineItems => Set<LineItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Invoice>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(50).IsRequired();
            e.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CustomerEmail).HasMaxLength(200).IsRequired();
            e.Property(x => x.CustomerReference).HasMaxLength(100);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.CreatedBy).HasMaxLength(200);
            e.Property(x => x.Subtotal).HasColumnType("decimal(18,2)");
            e.Property(x => x.TaxAmount).HasColumnType("decimal(18,2)");
            e.Property(x => x.Total).HasColumnType("decimal(18,2)");

            // This is the core multi-tenant guard. Every query on Invoices will
            // automatically filter by the current tenant. You can't accidentally
            // leak data across tenants if you forget a Where() clause.
            e.HasQueryFilter(x => x.TenantId == _tenantId);

            e.HasMany(x => x.Lines)
             .WithOne(x => x.Invoice)
             .HasForeignKey(x => x.InvoiceId)
             .OnDelete(DeleteBehavior.Cascade);

            // Composite unique: invoice numbers are scoped per tenant
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();

            // Common query patterns we'll hit a lot
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.DueOn });
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.CustomerEmail });
        });

        model.Entity<LineItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            e.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
            e.Property(x => x.Total).HasColumnType("decimal(18,2)");
            e.Ignore(x => x.Total);  // computed, not stored
        });

        // Ignore computed properties - SQL Server doesn't store these
        model.Entity<Invoice>()
            .Ignore(x => x.Subtotal)
            .Ignore(x => x.Total);
    }
}

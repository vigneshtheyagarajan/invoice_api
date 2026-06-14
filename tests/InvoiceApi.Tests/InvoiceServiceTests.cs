using FluentAssertions;
using InvoiceApi.Data;
using InvoiceApi.Models;
using InvoiceApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace InvoiceApi.Tests;

// These test the service layer against a real in-memory DB.
// Not quite integration tests (no HTTP, no SQL Server), but they test
// the actual EF queries and business logic together, which is the risky part.
public class InvoiceServiceTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();

    private AppDb CreateDb()
    {
        var tenant = Substitute.For<ITenantContext>();
        tenant.TenantId.Returns(_tenantId);
        tenant.UserId.Returns("test-user");

        var opts = new DbContextOptionsBuilder<AppDb>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())  // fresh DB per test
            .Options;

        return new AppDb(opts, tenant);
    }

    private InvoiceService CreateService(AppDb db)
    {
        var tenant = Substitute.For<ITenantContext>();
        tenant.TenantId.Returns(_tenantId);
        tenant.UserId.Returns("test-user");

        var numberGen = new InvoiceNumberGenerator(db, tenant);
        return new InvoiceService(db, tenant, numberGen, NullLogger<InvoiceService>.Instance);
    }

    private CreateInvoiceRequest SampleRequest(string customer = "Acme Corp") => new(
        CustomerName: customer,
        CustomerEmail: "billing@acme.com",
        CustomerReference: "PO-9999",
        IssuedOn: new DateOnly(2024, 6, 1),
        DueOn: new DateOnly(2024, 6, 30),
        Currency: "USD",
        Lines: [new("Consulting services", 5, 200m)],
        TaxAmount: 100m,
        Notes: null
    );

    [Fact]
    public async Task Create_ShouldReturnInvoiceWithGeneratedNumber()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var result = await svc.CreateAsync(SampleRequest());

        result.Number.Should().StartWith("INV-2024-");
        result.Status.Should().Be(InvoiceStatus.Draft);
        result.CustomerName.Should().Be("Acme Corp");
        result.Total.Should().Be(1100m);  // 5 * 200 + 100 tax
    }

    [Fact]
    public async Task Create_ShouldIncrementInvoiceNumbers()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var first = await svc.CreateAsync(SampleRequest());
        var second = await svc.CreateAsync(SampleRequest("Beta Ltd"));

        first.Number.Should().EndWith("0001");
        second.Number.Should().EndWith("0002");
    }

    [Fact]
    public async Task Create_ShouldSetTenantId()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        await svc.CreateAsync(SampleRequest());

        var saved = await db.Invoices.IgnoreQueryFilters().SingleAsync();
        saved.TenantId.Should().Be(_tenantId);
    }

    [Fact]
    public async Task Get_ShouldNotReturnOtherTenantInvoices()
    {
        var db = CreateDb();

        // Manually insert an invoice belonging to a different tenant
        var foreignInvoice = new Invoice
        {
            TenantId = _otherTenantId,
            Number = "INV-2024-0001",
            CustomerName = "Rival Corp",
            CustomerEmail = "rival@rival.com",
            IssuedOn = new DateOnly(2024, 1, 1),
            DueOn = new DateOnly(2024, 1, 31),
            Currency = "USD",
            CreatedBy = "other-user"
        };
        db.Invoices.Add(foreignInvoice);
        await db.SaveChangesAsync();

        var svc = CreateService(db);
        var result = await svc.GetAsync(foreignInvoice.Id);

        result.Should().BeNull("tenant isolation must prevent cross-tenant access");
    }

    [Fact]
    public async Task UpdateStatus_ValidTransition_ShouldSucceed()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var invoice = await svc.CreateAsync(SampleRequest());
        var updated = await svc.UpdateStatusAsync(invoice.Id, new UpdateStatusRequest(InvoiceStatus.Sent, null));

        updated.Should().NotBeNull();
        updated!.Status.Should().Be(InvoiceStatus.Sent);
    }

    [Fact]
    public async Task UpdateStatus_InvalidTransition_ShouldThrow()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var invoice = await svc.CreateAsync(SampleRequest());

        // Draft → Paid is not allowed (must go through Sent first)
        var act = async () => await svc.UpdateStatusAsync(invoice.Id, new UpdateStatusRequest(InvoiceStatus.Paid, null));

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Draft*Paid*");
    }

    [Fact]
    public async Task UpdateStatus_TerminalStatus_CannotBeChanged()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var invoice = await svc.CreateAsync(SampleRequest());
        // Draft → Sent → Paid
        await svc.UpdateStatusAsync(invoice.Id, new UpdateStatusRequest(InvoiceStatus.Sent, null));
        await svc.UpdateStatusAsync(invoice.Id, new UpdateStatusRequest(InvoiceStatus.Paid, null));

        var act = async () => await svc.UpdateStatusAsync(invoice.Id, new UpdateStatusRequest(InvoiceStatus.Cancelled, null));

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task List_ShouldOnlyReturnCurrentTenantInvoices()
    {
        var db = CreateDb();

        // Seed one invoice for a different tenant directly
        db.Invoices.Add(new Invoice
        {
            TenantId = _otherTenantId,
            Number = "INV-2024-9999",
            CustomerName = "Stranger Things",
            CustomerEmail = "x@x.com",
            IssuedOn = new DateOnly(2024, 1, 1),
            DueOn = new DateOnly(2024, 2, 1),
            Currency = "USD",
            CreatedBy = "someone-else"
        });
        await db.SaveChangesAsync();

        var svc = CreateService(db);
        await svc.CreateAsync(SampleRequest());

        var results = await svc.ListAsync(new ListInvoicesRequest());

        results.Items.Should().HaveCount(1);
        results.Items[0].CustomerName.Should().Be("Acme Corp");
    }

    [Fact]
    public async Task List_Pagination_ShouldWork()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        for (var i = 0; i < 5; i++)
            await svc.CreateAsync(SampleRequest($"Customer {i}"));

        var page1 = await svc.ListAsync(new ListInvoicesRequest { Page = 1, PageSize = 2 });
        var page2 = await svc.ListAsync(new ListInvoicesRequest { Page = 2, PageSize = 2 });
        var page3 = await svc.ListAsync(new ListInvoicesRequest { Page = 3, PageSize = 2 });

        page1.Items.Should().HaveCount(2);
        page2.Items.Should().HaveCount(2);
        page3.Items.Should().HaveCount(1);
        page1.TotalCount.Should().Be(5);
        page1.TotalPages.Should().Be(3);
    }

    [Fact]
    public async Task Dashboard_ShouldReflectCorrectAggregates()
    {
        var db = CreateDb();
        var svc = CreateService(db);

        var inv1 = await svc.CreateAsync(SampleRequest("Alpha"));
        var inv2 = await svc.CreateAsync(SampleRequest("Beta"));

        // Move inv1 through to Paid
        await svc.UpdateStatusAsync(inv1.Id, new UpdateStatusRequest(InvoiceStatus.Sent, null));
        await svc.UpdateStatusAsync(inv1.Id, new UpdateStatusRequest(InvoiceStatus.Paid, null));

        // Leave inv2 as Draft
        var dashboard = await svc.GetDashboardAsync();

        dashboard.TotalInvoices.Should().Be(2);
        dashboard.TotalRevenue.Should().Be(1100m);     // only paid invoice
        dashboard.ByStatus.Should().ContainKey("Paid");
        dashboard.ByStatus.Should().ContainKey("Draft");
    }
}

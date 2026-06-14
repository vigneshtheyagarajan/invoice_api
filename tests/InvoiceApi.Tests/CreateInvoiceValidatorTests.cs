using FluentAssertions;
using InvoiceApi.Models;
using InvoiceApi.Validators;
using Xunit;

namespace InvoiceApi.Tests;

public class CreateInvoiceValidatorTests
{
    private readonly CreateInvoiceValidator _validator = new();

    private CreateInvoiceRequest ValidRequest() => new(
        CustomerName: "Acme Corp",
        CustomerEmail: "billing@acme.com",
        CustomerReference: null,
        IssuedOn: new DateOnly(2024, 6, 1),
        DueOn: new DateOnly(2024, 6, 30),
        Currency: "USD",
        Lines: [new("Widget", 2, 50m)],
        TaxAmount: 0,
        Notes: null
    );

    [Fact]
    public void ValidRequest_ShouldPass()
    {
        _validator.Validate(ValidRequest()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyCustomerName_ShouldFail()
    {
        var req = ValidRequest() with { CustomerName = "" };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CustomerName");
    }

    [Fact]
    public void BadEmail_ShouldFail()
    {
        var req = ValidRequest() with { CustomerEmail = "not-an-email" };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void DueDateBeforeIssueDate_ShouldFail()
    {
        var req = ValidRequest() with
        {
            IssuedOn = new DateOnly(2024, 6, 30),
            DueOn = new DateOnly(2024, 6, 1)
        };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "DueOn");
    }

    [Fact]
    public void UnsupportedCurrency_ShouldFail()
    {
        var req = ValidRequest() with { Currency = "XYZ" };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void EmptyLines_ShouldFail()
    {
        var req = ValidRequest() with { Lines = [] };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void NegativeQuantity_ShouldFail()
    {
        var req = ValidRequest() with { Lines = [new("Widget", -1, 50m)] };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void NegativeTaxAmount_ShouldFail()
    {
        var req = ValidRequest() with { TaxAmount = -10 };
        var result = _validator.Validate(req);
        result.IsValid.Should().BeFalse();
    }
}

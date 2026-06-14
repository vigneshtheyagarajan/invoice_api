using FluentValidation;
using InvoiceApi.Models;

namespace InvoiceApi.Validators;

public class CreateInvoiceValidator : AbstractValidator<CreateInvoiceRequest>
{
    private static readonly HashSet<string> _supportedCurrencies = ["USD", "EUR", "GBP", "AUD", "CAD", "SGD", "INR", "AED"];

    public CreateInvoiceValidator()
    {
        RuleFor(x => x.CustomerName)
            .NotEmpty().WithMessage("Customer name is required.")
            .MaximumLength(200);

        RuleFor(x => x.CustomerEmail)
            .NotEmpty()
            .EmailAddress().WithMessage("That doesn't look like a valid email.");

        RuleFor(x => x.IssuedOn)
            .NotEmpty();

        RuleFor(x => x.DueOn)
            .NotEmpty()
            .GreaterThanOrEqualTo(x => x.IssuedOn)
            .WithMessage("Due date must be on or after the issue date.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Must(c => _supportedCurrencies.Contains(c.ToUpperInvariant()))
            .WithMessage(x => $"Currency '{x.Currency}' is not supported. Accepted: {string.Join(", ", _supportedCurrencies)}.");

        RuleFor(x => x.TaxAmount)
            .GreaterThanOrEqualTo(0).WithMessage("Tax amount can't be negative.");

        RuleFor(x => x.Lines)
            .NotEmpty().WithMessage("An invoice needs at least one line item.");

        RuleForEach(x => x.Lines).SetValidator(new LineItemValidator());

        RuleFor(x => x.Notes)
            .MaximumLength(2000).When(x => x.Notes is not null);
    }
}

public class LineItemValidator : AbstractValidator<LineItemRequest>
{
    public LineItemValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Line item description is required.")
            .MaximumLength(500);

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("Unit price can't be negative.");
    }
}

public class UpdateStatusValidator : AbstractValidator<UpdateStatusRequest>
{
    public UpdateStatusValidator()
    {
        RuleFor(x => x.NewStatus)
            .IsInEnum().WithMessage("Invalid status value.");

        RuleFor(x => x.Note)
            .MaximumLength(500).When(x => x.Note is not null);
    }
}

namespace InvoiceApi.Models;

// Centralising the allowed transitions here means they're tested once
// and enforced everywhere. No scattered if-chains in controllers.
public static class InvoiceStatusRules
{
    private static readonly Dictionary<InvoiceStatus, InvoiceStatus[]> _allowed = new()
    {
        [InvoiceStatus.Draft]          = [InvoiceStatus.Sent, InvoiceStatus.Cancelled],
        [InvoiceStatus.Sent]           = [InvoiceStatus.Viewed, InvoiceStatus.Paid, InvoiceStatus.PartiallyPaid, InvoiceStatus.Overdue, InvoiceStatus.Cancelled, InvoiceStatus.Disputed],
        [InvoiceStatus.Viewed]         = [InvoiceStatus.Paid, InvoiceStatus.PartiallyPaid, InvoiceStatus.Overdue, InvoiceStatus.Cancelled, InvoiceStatus.Disputed],
        [InvoiceStatus.PartiallyPaid]  = [InvoiceStatus.Paid, InvoiceStatus.Overdue, InvoiceStatus.Disputed],
        [InvoiceStatus.Overdue]        = [InvoiceStatus.Paid, InvoiceStatus.PartiallyPaid, InvoiceStatus.Disputed, InvoiceStatus.Cancelled],
        [InvoiceStatus.Disputed]       = [InvoiceStatus.Paid, InvoiceStatus.Cancelled],
        [InvoiceStatus.Paid]           = [],  // terminal
        [InvoiceStatus.Cancelled]      = [],  // terminal
    };

    public static bool CanTransition(InvoiceStatus from, InvoiceStatus to)
        => _allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IEnumerable<InvoiceStatus> ValidTransitionsFrom(InvoiceStatus current)
        => _allowed.TryGetValue(current, out var targets) ? targets : [];
}

using FluentAssertions;
using InvoiceApi.Models;
using Xunit;

namespace InvoiceApi.Tests;

// The status lifecycle is the core business rule in this system.
// If these break, money moves in wrong directions. Test everything.
public class InvoiceStatusRulesTests
{
    [Theory]
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Sent)]
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Cancelled)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Overdue)]
    [InlineData(InvoiceStatus.Sent, InvoiceStatus.Disputed)]
    [InlineData(InvoiceStatus.Viewed, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.PartiallyPaid, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Overdue, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Disputed, InvoiceStatus.Paid)]
    [InlineData(InvoiceStatus.Disputed, InvoiceStatus.Cancelled)]
    public void AllowedTransitions_ShouldSucceed(InvoiceStatus from, InvoiceStatus to)
    {
        InvoiceStatusRules.CanTransition(from, to).Should().BeTrue(
            because: $"{from} → {to} should be a valid transition");
    }

    [Theory]
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Paid)]          // can't skip straight to paid
    [InlineData(InvoiceStatus.Draft, InvoiceStatus.Overdue)]       // hasn't been sent yet
    [InlineData(InvoiceStatus.Paid, InvoiceStatus.Draft)]          // terminal - no going back
    [InlineData(InvoiceStatus.Paid, InvoiceStatus.Cancelled)]      // same - terminal
    [InlineData(InvoiceStatus.Cancelled, InvoiceStatus.Sent)]      // can't resurrect
    [InlineData(InvoiceStatus.Cancelled, InvoiceStatus.Paid)]
    public void InvalidTransitions_ShouldFail(InvoiceStatus from, InvoiceStatus to)
    {
        InvoiceStatusRules.CanTransition(from, to).Should().BeFalse(
            because: $"{from} → {to} should NOT be allowed");
    }

    [Fact]
    public void TerminalStatuses_HaveNoValidTransitions()
    {
        InvoiceStatusRules.ValidTransitionsFrom(InvoiceStatus.Paid).Should().BeEmpty();
        InvoiceStatusRules.ValidTransitionsFrom(InvoiceStatus.Cancelled).Should().BeEmpty();
    }

    [Fact]
    public void Draft_CanOnlyBeSentOrCancelled()
    {
        var transitions = InvoiceStatusRules.ValidTransitionsFrom(InvoiceStatus.Draft);
        transitions.Should().BeEquivalentTo([InvoiceStatus.Sent, InvoiceStatus.Cancelled]);
    }
}

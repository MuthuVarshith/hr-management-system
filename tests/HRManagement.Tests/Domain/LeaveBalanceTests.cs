using FluentAssertions;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Tests.Domain;

public class LeaveBalanceTests
{
    private static LeaveBalance Make(decimal entitled, decimal used, LeaveType type = LeaveType.Annual) =>
        new() { EmployeeId = 1, LeaveType = type, Year = 2026, EntitledDays = entitled, UsedDays = used };

    [Fact]
    public void RemainingDays_is_entitlement_less_what_was_used()
    {
        Make(18m, 5.5m).RemainingDays.Should().Be(12.5m);
    }

    [Theory]
    [InlineData(5, 5, true)]    // exactly the remainder
    [InlineData(4.9, 5, true)]  // under
    [InlineData(5.1, 5, false)] // one tenth over
    public void CanAbsorb_allows_up_to_the_remainder_and_no_more(decimal requested, decimal remaining, bool expected)
    {
        Make(remaining, 0m).CanAbsorb(requested).Should().Be(expected);
    }

    [Fact]
    public void CanAbsorb_always_allows_unpaid_leave_because_it_has_no_entitlement()
    {
        Make(0m, 0m, LeaveType.Unpaid).CanAbsorb(30m).Should().BeTrue();
    }

    [Fact]
    public void Consume_reduces_the_remainder()
    {
        var balance = Make(18m, 0m);

        balance.Consume(2.5m);

        balance.UsedDays.Should().Be(2.5m);
        balance.RemainingDays.Should().Be(15.5m);
    }

    [Fact]
    public void Consume_refuses_more_than_the_remainder_and_leaves_the_balance_untouched()
    {
        var balance = Make(3m, 0m);

        var act = () => balance.Consume(4m);

        act.Should().Throw<BusinessRuleException>().WithMessage("*3 day(s) remaining*");
        balance.UsedDays.Should().Be(0m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Consume_refuses_a_non_positive_amount(decimal days)
    {
        var act = () => Make(18m, 0m).Consume(days);
        act.Should().Throw<BusinessRuleException>();
    }

    [Fact]
    public void Restore_gives_days_back_when_an_approved_leave_is_cancelled()
    {
        var balance = Make(18m, 5m);

        balance.Restore(2m);

        balance.UsedDays.Should().Be(3m);
    }

    [Fact]
    public void Restore_cannot_push_used_days_below_zero()
    {
        // A double cancel must not manufacture entitlement that was never granted.
        var balance = Make(18m, 1m);

        balance.Restore(5m);

        balance.UsedDays.Should().Be(0m);
        balance.RemainingDays.Should().Be(18m);
    }
}

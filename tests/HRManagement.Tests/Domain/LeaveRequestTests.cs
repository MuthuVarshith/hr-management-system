using FluentAssertions;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Tests.Domain;

public class LeaveRequestTests
{
    // 2026-03-02 is a Monday, 2026-03-06 a Friday, 2026-03-07/08 the weekend.
    private static LeaveRequest Make(DateOnly start, DateOnly end, bool halfDay = false) =>
        LeaveRequest.Create(1, LeaveType.Annual, start, end, halfDay, "Personal");

    [Fact]
    public void WorkingDays_counts_a_single_weekday_as_one()
    {
        Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2)).WorkingDays.Should().Be(1m);
    }

    [Fact]
    public void WorkingDays_excludes_the_weekend_in_a_friday_to_monday_request()
    {
        // Fri 6th to Mon 9th: only Friday and Monday are deducted.
        Make(new DateOnly(2026, 3, 6), new DateOnly(2026, 3, 9)).WorkingDays.Should().Be(2m);
    }

    [Fact]
    public void WorkingDays_counts_a_full_working_week_as_five()
    {
        Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 6)).WorkingDays.Should().Be(5m);
    }

    [Fact]
    public void WorkingDays_is_half_for_a_half_day()
    {
        Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2), halfDay: true).WorkingDays.Should().Be(0.5m);
    }

    [Fact]
    public void Create_rejects_an_end_date_before_the_start()
    {
        var act = () => Make(new DateOnly(2026, 3, 6), new DateOnly(2026, 3, 2));
        act.Should().Throw<BusinessRuleException>().WithMessage("*before the start*");
    }

    [Fact]
    public void Create_rejects_a_half_day_spanning_two_dates()
    {
        var act = () => Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 3), halfDay: true);
        act.Should().Throw<BusinessRuleException>().WithMessage("*same date*");
    }

    [Fact]
    public void Create_rejects_a_request_made_only_of_weekend_days()
    {
        // Sat 7th to Sun 8th would deduct nothing and approve nothing.
        var act = () => Make(new DateOnly(2026, 3, 7), new DateOnly(2026, 3, 8));
        act.Should().Throw<BusinessRuleException>().WithMessage("*no working days*");
    }

    [Fact]
    public void Create_rejects_an_empty_reason()
    {
        var act = () => LeaveRequest.Create(1, LeaveType.Annual, new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2), false, "  ");
        act.Should().Throw<BusinessRuleException>().WithMessage("*reason is required*");
    }

    [Theory]
    [InlineData(2026, 3, 1, 2026, 3, 3, true)]   // starts before, ends inside
    [InlineData(2026, 3, 4, 2026, 3, 10, true)]  // starts inside, ends after
    [InlineData(2026, 3, 1, 2026, 3, 20, true)]  // encloses the range
    [InlineData(2026, 3, 3, 2026, 3, 4, true)]   // identical to the range
    [InlineData(2026, 2, 1, 2026, 3, 2, true)]   // touches the first day
    [InlineData(2026, 1, 1, 2026, 1, 31, false)] // entirely before
    [InlineData(2026, 4, 1, 2026, 4, 30, false)] // entirely after
    public void Overlaps_is_true_whenever_the_ranges_intersect(
        int y1, int m1, int d1, int y2, int m2, int d2, bool expected)
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 6));

        request.Overlaps(new DateOnly(y1, m1, d1), new DateOnly(y2, m2, d2)).Should().Be(expected);
    }

    [Fact]
    public void Decide_refuses_an_approver_deciding_their_own_request()
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));

        var act = () => request.Decide(LeaveStatus.Approved, decidedByEmployeeId: 1, note: null);

        act.Should().Throw<ForbiddenException>().WithMessage("*own leave request*");
        request.Status.Should().Be(LeaveStatus.Pending);
    }

    [Fact]
    public void Decide_refuses_a_second_decision()
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));
        request.Decide(LeaveStatus.Approved, 99, null);

        var act = () => request.Decide(LeaveStatus.Rejected, 99, null);

        act.Should().Throw<BusinessRuleException>().WithMessage("*already Approved*");
        request.Status.Should().Be(LeaveStatus.Approved);
    }

    [Theory]
    [InlineData(LeaveStatus.Pending)]
    [InlineData(LeaveStatus.Cancelled)]
    public void Decide_refuses_a_status_that_is_not_a_decision(LeaveStatus notADecision)
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));

        var act = () => request.Decide(notADecision, 99, null);

        act.Should().Throw<BusinessRuleException>();
    }

    [Fact]
    public void Decide_records_the_approver_and_the_time()
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));

        request.Decide(LeaveStatus.Approved, 42, "Enjoy");

        request.Status.Should().Be(LeaveStatus.Approved);
        request.DecidedByEmployeeId.Should().Be(42);
        request.DecisionNote.Should().Be("Enjoy");
        request.DecidedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public void Cancel_refuses_a_rejected_request()
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));
        request.Decide(LeaveStatus.Rejected, 99, null);

        var act = () => request.Cancel();

        act.Should().Throw<BusinessRuleException>();
    }

    [Fact]
    public void Cancel_refuses_a_second_cancellation()
    {
        var request = Make(new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2));
        request.Cancel();

        var act = () => request.Cancel();

        act.Should().Throw<ConflictException>();
    }
}

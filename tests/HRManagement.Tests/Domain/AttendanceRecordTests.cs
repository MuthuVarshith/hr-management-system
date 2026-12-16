using FluentAssertions;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Tests.Domain;

public class AttendanceRecordTests
{
    private static DateTime At(int hour, int minute) => new(2026, 3, 2, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void CheckIn_before_the_threshold_is_present()
    {
        AttendanceRecord.CheckIn(1, At(9, 0)).Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckIn_exactly_on_the_threshold_is_still_present()
    {
        // The boundary is inclusive: 09:30 is on time, 09:31 is not.
        AttendanceRecord.CheckIn(1, At(9, 30)).Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckIn_after_the_threshold_is_late()
    {
        AttendanceRecord.CheckIn(1, At(9, 31)).Status.Should().Be(AttendanceStatus.Late);
    }

    [Fact]
    public void HoursWorked_is_null_until_check_out()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));

        record.HoursWorked.Should().BeNull();
        record.IsClosed.Should().BeFalse();
    }

    [Fact]
    public void CheckOut_records_the_hours_worked()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));

        record.CheckOut(At(17, 30));

        record.HoursWorked.Should().BeApproximately(8.5, 0.001);
        record.IsClosed.Should().BeTrue();
        record.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckOut_downgrades_a_short_day_to_a_half_day()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));

        record.CheckOut(At(12, 0));

        record.Status.Should().Be(AttendanceStatus.HalfDay);
    }

    [Fact]
    public void CheckOut_keeps_late_rather_than_overwriting_it_with_half_day()
    {
        // Arriving late and leaving early is still lateness; losing it would hide the problem.
        var record = AttendanceRecord.CheckIn(1, At(10, 0));

        record.CheckOut(At(12, 0));

        record.Status.Should().Be(AttendanceStatus.Late);
    }

    [Fact]
    public void CheckOut_at_exactly_the_half_day_threshold_stays_a_full_day()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));

        record.CheckOut(At(13, 0));

        record.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public void CheckOut_refuses_a_time_at_or_before_check_in()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));

        var act = () => record.CheckOut(At(9, 0));

        act.Should().Throw<BusinessRuleException>().WithMessage("*after check-in*");
    }

    [Fact]
    public void CheckOut_refuses_a_second_call()
    {
        var record = AttendanceRecord.CheckIn(1, At(9, 0));
        record.CheckOut(At(17, 0));

        var act = () => record.CheckOut(At(18, 0));

        act.Should().Throw<ConflictException>();
        record.CheckOutUtc.Should().Be(At(17, 0));
    }
}

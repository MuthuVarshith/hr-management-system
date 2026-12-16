using FluentAssertions;
using HRManagement.Application.Interfaces;
using HRManagement.Application.Services;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;
using Moq;

namespace HRManagement.Tests.Services;

public class AttendanceServiceTests
{
    private readonly Mock<IAttendanceRepository> _attendance = new();
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<ILeaveRepository> _leave = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    // 2026-03-02 is a Monday; March 2026 has 22 weekdays.
    private FakeClock _clock = FakeClock.On(2026, 3, 2, hour: 9);

    private AttendanceService CreateService() =>
        new(_attendance.Object, _employees.Object, _leave.Object, _clock, _uow.Object);

    private void HaveEmployee(EmployeeStatus status = EmployeeStatus.Active) =>
        _employees.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 1, FirstName = "Asha", LastName = "Rao", Status = status });

    [Fact]
    public async Task CheckIn_creates_the_record_for_today()
    {
        HaveEmployee();
        _attendance.Setup(r => r.GetForDateAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AttendanceRecord?)null);

        var result = await CreateService().CheckInAsync(1);

        result.WorkDate.Should().Be(new DateOnly(2026, 3, 2));
        result.Status.Should().Be(AttendanceStatus.Present);
        result.CheckOutUtc.Should().BeNull();
        _attendance.Verify(r => r.AddAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckIn_refuses_a_second_check_in_on_the_same_day()
    {
        // Allowing it would reset the arrival time and erase a Late status.
        HaveEmployee();
        _attendance.Setup(r => r.GetForDateAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AttendanceRecord.CheckIn(1, _clock.UtcNow));

        var act = () => CreateService().CheckInAsync(1);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already been recorded*");
        _attendance.Verify(r => r.AddAsync(It.IsAny<AttendanceRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CheckIn_refuses_an_employee_who_has_left()
    {
        HaveEmployee(EmployeeStatus.Resigned);

        var act = () => CreateService().CheckInAsync(1);

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*has left*");
    }

    [Fact]
    public async Task CheckOut_fails_when_there_was_no_check_in()
    {
        HaveEmployee();
        _attendance.Setup(r => r.GetForDateAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AttendanceRecord?)null);

        var act = () => CreateService().CheckOutAsync(1);

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*No check-in exists*");
    }

    [Fact]
    public async Task CheckOut_closes_the_day_and_records_the_hours()
    {
        HaveEmployee();
        var record = AttendanceRecord.CheckIn(1, new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc));
        _attendance.Setup(r => r.GetForDateAsync(1, It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(record);
        _clock = FakeClock.On(2026, 3, 2, hour: 18);

        var result = await CreateService().CheckOutAsync(1);

        result.HoursWorked.Should().BeApproximately(9.0, 0.001);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task GetMonthlyReport_rejects_a_month_outside_one_to_twelve(int month)
    {
        var act = () => CreateService().GetMonthlyReportAsync(1, 2026, month);

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*between 1 and 12*");
    }

    [Fact]
    public async Task GetMonthlyReport_does_not_count_approved_leave_as_absence()
    {
        // 22 weekdays in March 2026. Two days attended, three approved leave days (Mon 9 - Wed 11)
        // leaves 17 genuine absences, not 20.
        HaveEmployee();
        _attendance.Setup(r => r.GetForEmployeeInRangeAsync(1, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                Closed(new DateOnly(2026, 3, 2), 9, 17),
                Closed(new DateOnly(2026, 3, 3), 9, 17)
            });
        _leave.Setup(r => r.GetForEmployeeAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new LeaveRequest
                {
                    EmployeeId = 1, Status = LeaveStatus.Approved,
                    StartDate = new DateOnly(2026, 3, 9), EndDate = new DateOnly(2026, 3, 11)
                }
            });

        var report = await CreateService().GetMonthlyReportAsync(1, 2026, 3);

        report.WorkingDaysInMonth.Should().Be(22);
        report.DaysPresent.Should().Be(2);
        report.DaysOnApprovedLeave.Should().Be(3);
        report.DaysAbsent.Should().Be(17);
        report.TotalHours.Should().Be(16);
    }

    [Fact]
    public async Task GetMonthlyReport_ignores_leave_that_was_not_approved()
    {
        HaveEmployee();
        _attendance.Setup(r => r.GetForEmployeeInRangeAsync(1, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<AttendanceRecord>());
        _leave.Setup(r => r.GetForEmployeeAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new LeaveRequest
                {
                    EmployeeId = 1, Status = LeaveStatus.Pending,
                    StartDate = new DateOnly(2026, 3, 9), EndDate = new DateOnly(2026, 3, 11)
                },
                new LeaveRequest
                {
                    EmployeeId = 1, Status = LeaveStatus.Rejected,
                    StartDate = new DateOnly(2026, 3, 16), EndDate = new DateOnly(2026, 3, 17)
                }
            });

        var report = await CreateService().GetMonthlyReportAsync(1, 2026, 3);

        report.DaysOnApprovedLeave.Should().Be(0);
        report.DaysAbsent.Should().Be(22);
    }

    [Fact]
    public async Task GetMonthlyReport_only_counts_the_part_of_a_leave_that_falls_inside_the_month()
    {
        // A request running 27 Feb to 3 Mar must contribute only its March weekdays (2nd and 3rd).
        HaveEmployee();
        _attendance.Setup(r => r.GetForEmployeeInRangeAsync(1, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<AttendanceRecord>());
        _leave.Setup(r => r.GetForEmployeeAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new LeaveRequest
                {
                    EmployeeId = 1, Status = LeaveStatus.Approved,
                    StartDate = new DateOnly(2026, 2, 27), EndDate = new DateOnly(2026, 3, 3)
                }
            });

        var report = await CreateService().GetMonthlyReportAsync(1, 2026, 3);

        report.DaysOnApprovedLeave.Should().Be(2);
    }

    [Fact]
    public async Task GetForEmployee_rejects_an_inverted_range()
    {
        var act = () => CreateService().GetForEmployeeAsync(1, new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 1));

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*cannot precede*");
    }

    private static AttendanceRecord Closed(DateOnly date, int inHour, int outHour)
    {
        var record = AttendanceRecord.CheckIn(1, date.ToDateTime(new TimeOnly(inHour, 0), DateTimeKind.Utc));
        record.CheckOut(date.ToDateTime(new TimeOnly(outHour, 0), DateTimeKind.Utc));
        return record;
    }
}

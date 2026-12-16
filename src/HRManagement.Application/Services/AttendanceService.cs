using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class AttendanceService : IAttendanceService
{
    private readonly IAttendanceRepository _attendance;
    private readonly IEmployeeRepository _employees;
    private readonly ILeaveRepository _leave;
    private readonly IClock _clock;
    private readonly IUnitOfWork _uow;

    public AttendanceService(
        IAttendanceRepository attendance,
        IEmployeeRepository employees,
        ILeaveRepository leave,
        IClock clock,
        IUnitOfWork uow)
    {
        _attendance = attendance;
        _employees = employees;
        _leave = leave;
        _clock = clock;
        _uow = uow;
    }

    public async Task<AttendanceResponse> CheckInAsync(int employeeId, CancellationToken ct = default)
    {
        var employee = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        if (!employee.IsEmployed)
        {
            throw new BusinessRuleException("An employee who has left cannot record attendance.");
        }

        var today = _clock.Today;

        // One record per employee per day. A second check-in would otherwise reset the arrival
        // time and erase a Late status, so it is refused rather than overwriting.
        var existing = await _attendance.GetForDateAsync(employeeId, today, ct);
        if (existing is not null)
        {
            throw new ConflictException($"Attendance for {today:yyyy-MM-dd} has already been recorded.");
        }

        var record = AttendanceRecord.CheckIn(employeeId, _clock.UtcNow);

        await _attendance.AddAsync(record, ct);
        await _uow.SaveChangesAsync(ct);

        return record.ToResponse();
    }

    public async Task<AttendanceResponse> CheckOutAsync(int employeeId, CancellationToken ct = default)
    {
        _ = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        var today = _clock.Today;
        var record = await _attendance.GetForDateAsync(employeeId, today, ct)
            ?? throw new BusinessRuleException($"No check-in exists for {today:yyyy-MM-dd}.");

        record.CheckOut(_clock.UtcNow);
        await _uow.SaveChangesAsync(ct);

        return record.ToResponse();
    }

    public async Task<IReadOnlyList<AttendanceResponse>> GetForEmployeeAsync(
        int employeeId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        if (to < from)
        {
            throw new BusinessRuleException("The end of the range cannot precede its start.");
        }

        _ = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        var records = await _attendance.GetForEmployeeInRangeAsync(employeeId, from, to, ct);
        return records.Select(r => r.ToResponse()).ToList();
    }

    public async Task<MonthlyAttendanceReport> GetMonthlyReportAsync(
        int employeeId, int year, int month, CancellationToken ct = default)
    {
        if (month is < 1 or > 12)
        {
            throw new BusinessRuleException("Month must be between 1 and 12.");
        }

        var employee = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1).AddDays(-1);

        var records = await _attendance.GetForEmployeeInRangeAsync(employeeId, from, to, ct);
        var leaveRequests = await _leave.GetForEmployeeAsync(employeeId, ct);

        var workingDays = CountWorkingDays(from, to);
        var daysPresent = records.Count(r => r.Status == AttendanceStatus.Present);
        var daysLate = records.Count(r => r.Status == AttendanceStatus.Late);
        var halfDays = records.Count(r => r.Status == AttendanceStatus.HalfDay);

        // Approved leave is not absence. Counting it as absent would punish employees for leave
        // the company granted, so those weekdays are removed from the absent figure.
        var leaveDays = CountApprovedLeaveWorkingDays(leaveRequests, from, to);
        var recordedDays = records.Count;
        var absent = Math.Max(0, workingDays - recordedDays - leaveDays);

        var totalHours = records.Sum(r => r.HoursWorked ?? 0);

        return new MonthlyAttendanceReport
        {
            EmployeeId = employeeId,
            EmployeeName = employee.FullName,
            Year = year,
            Month = month,
            DaysPresent = daysPresent,
            DaysLate = daysLate,
            HalfDays = halfDays,
            WorkingDaysInMonth = workingDays,
            DaysAbsent = absent,
            DaysOnApprovedLeave = leaveDays,
            TotalHours = Math.Round(totalHours, 2),
            AttendanceRate = workingDays == 0 ? 0 : Math.Round(recordedDays / (double)workingDays * 100, 2)
        };
    }

    internal static int CountWorkingDays(DateOnly from, DateOnly to)
    {
        var days = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                days++;
            }
        }

        return days;
    }

    /// <summary>
    /// Counts only the part of each approved request that falls inside the window, so a request
    /// spanning a month boundary is not double-counted across two reports.
    /// </summary>
    internal static int CountApprovedLeaveWorkingDays(
        IEnumerable<LeaveRequest> requests, DateOnly from, DateOnly to)
    {
        var days = 0;

        foreach (var request in requests.Where(r => r.Status == LeaveStatus.Approved))
        {
            var start = request.StartDate < from ? from : request.StartDate;
            var end = request.EndDate > to ? to : request.EndDate;

            if (end < start)
            {
                continue;
            }

            // A half day still occupies the working day for attendance purposes, so it counts once.
            days += CountWorkingDays(start, end);
        }

        return days;
    }
}

using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Domain.Entities;

public class AttendanceRecord
{
    /// <summary>Arrival after this local time is recorded as Late.</summary>
    public static readonly TimeOnly LateThreshold = new(9, 30);

    /// <summary>A day shorter than this counts as a half day rather than a full one.</summary>
    public const double HalfDayHours = 4.0;

    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateOnly WorkDate { get; set; }
    public DateTime CheckInUtc { get; set; }
    public DateTime? CheckOutUtc { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    /// <summary>Null until the employee checks out, so an open day is distinguishable from a zero-length one.</summary>
    public double? HoursWorked =>
        CheckOutUtc is null ? null : (CheckOutUtc.Value - CheckInUtc).TotalHours;

    public bool IsClosed => CheckOutUtc is not null;

    public static AttendanceRecord CheckIn(int employeeId, DateTime checkInUtc)
    {
        var workDate = DateOnly.FromDateTime(checkInUtc);

        return new AttendanceRecord
        {
            EmployeeId = employeeId,
            WorkDate = workDate,
            CheckInUtc = checkInUtc,
            Status = TimeOnly.FromDateTime(checkInUtc) > LateThreshold
                ? AttendanceStatus.Late
                : AttendanceStatus.Present
        };
    }

    public void CheckOut(DateTime checkOutUtc)
    {
        if (IsClosed)
        {
            throw new ConflictException($"Attendance for {WorkDate:yyyy-MM-dd} is already checked out.");
        }

        if (checkOutUtc <= CheckInUtc)
        {
            throw new BusinessRuleException("Check-out must be after check-in.");
        }

        CheckOutUtc = checkOutUtc;

        // A short day is downgraded to HalfDay, but lateness is preserved: arriving late and
        // leaving early is still recorded as Late so the lateness is not lost in the reports.
        if (HoursWorked < HalfDayHours && Status != AttendanceStatus.Late)
        {
            Status = AttendanceStatus.HalfDay;
        }
    }
}

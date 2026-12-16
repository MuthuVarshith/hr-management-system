using HRManagement.Domain.Enums;

namespace HRManagement.Application.DTOs;

public record AttendanceResponse
{
    public int Id { get; init; }
    public int EmployeeId { get; init; }
    public string? EmployeeName { get; init; }
    public DateOnly WorkDate { get; init; }
    public DateTime CheckInUtc { get; init; }
    public DateTime? CheckOutUtc { get; init; }
    public double? HoursWorked { get; init; }
    public AttendanceStatus Status { get; init; }
}

public record MonthlyAttendanceReport
{
    public int EmployeeId { get; init; }
    public string? EmployeeName { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public int DaysPresent { get; init; }
    public int DaysLate { get; init; }
    public int HalfDays { get; init; }
    public int WorkingDaysInMonth { get; init; }

    /// <summary>Days with no attendance record on a weekday, excluding approved leave.</summary>
    public int DaysAbsent { get; init; }
    public int DaysOnApprovedLeave { get; init; }
    public double TotalHours { get; init; }
    public double AttendanceRate { get; init; }
}

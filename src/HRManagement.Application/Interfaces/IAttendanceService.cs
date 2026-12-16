using HRManagement.Application.DTOs;

namespace HRManagement.Application.Interfaces;

public interface IAttendanceService
{
    Task<AttendanceResponse> CheckInAsync(int employeeId, CancellationToken ct = default);
    Task<AttendanceResponse> CheckOutAsync(int employeeId, CancellationToken ct = default);

    Task<IReadOnlyList<AttendanceResponse>> GetForEmployeeAsync(
        int employeeId, DateOnly from, DateOnly to, CancellationToken ct = default);

    Task<MonthlyAttendanceReport> GetMonthlyReportAsync(
        int employeeId, int year, int month, CancellationToken ct = default);
}

using HRManagement.Application.DTOs;

namespace HRManagement.Application.Interfaces;

public interface IReportService
{
    Task<EmployeeStatisticsResponse> GetEmployeeStatisticsAsync(CancellationToken ct = default);
    Task<DepartmentReportResponse> GetDepartmentReportAsync(int departmentId, CancellationToken ct = default);
    Task<AttendanceSummaryResponse> GetAttendanceSummaryAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<LeaveReportResponse> GetLeaveReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
}

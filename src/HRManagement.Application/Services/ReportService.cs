using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class ReportService : IReportService
{
    private readonly IEmployeeRepository _employees;
    private readonly IDepartmentRepository _departments;
    private readonly IAttendanceRepository _attendance;
    private readonly ILeaveRepository _leave;
    private readonly IClock _clock;

    public ReportService(
        IEmployeeRepository employees,
        IDepartmentRepository departments,
        IAttendanceRepository attendance,
        ILeaveRepository leave,
        IClock clock)
    {
        _employees = employees;
        _departments = departments;
        _attendance = attendance;
        _leave = leave;
        _clock = clock;
    }

    public async Task<EmployeeStatisticsResponse> GetEmployeeStatisticsAsync(CancellationToken ct = default)
    {
        var departments = await _departments.GetAllAsync(ct);
        var headcount = new List<HeadcountByDepartment>(departments.Count);

        var total = 0;
        var active = 0;
        var probation = 0;
        var departed = 0;
        var tenureYears = 0.0;
        var today = _clock.Today;

        foreach (var department in departments)
        {
            var staff = await _employees.GetByDepartmentAsync(department.Id, ct);

            headcount.Add(new HeadcountByDepartment
            {
                DepartmentId = department.Id,
                DepartmentName = department.Name,
                EmployeeCount = staff.Count
            });

            foreach (var employee in staff)
            {
                total++;
                switch (employee.Status)
                {
                    case EmployeeStatus.Active: active++; break;
                    case EmployeeStatus.Probation: probation++; break;
                    default: departed++; break;
                }

                tenureYears += (today.DayNumber - employee.DateOfJoining.DayNumber) / 365.25;
            }
        }

        return new EmployeeStatisticsResponse
        {
            TotalEmployees = total,
            ActiveEmployees = active,
            OnProbation = probation,
            Departed = departed,
            DepartmentCount = departments.Count,
            AverageTenureYears = total == 0 ? 0 : Math.Round(tenureYears / total, 2),
            Headcount = headcount
        };
    }

    public async Task<DepartmentReportResponse> GetDepartmentReportAsync(int departmentId, CancellationToken ct = default)
    {
        var department = await _departments.GetByIdAsync(departmentId, ct)
            ?? throw NotFoundException.For("Department", departmentId);

        var staff = await _employees.GetByDepartmentAsync(departmentId, ct);
        var manager = department.ManagerEmployeeId is null
            ? null
            : await _employees.GetByIdAsync(department.ManagerEmployeeId.Value, ct);

        return new DepartmentReportResponse
        {
            DepartmentId = department.Id,
            DepartmentName = department.Name,
            Code = department.Code,
            ManagerName = manager?.FullName,
            TotalEmployees = staff.Count,
            ActiveEmployees = staff.Count(e => e.IsEmployed),
            Designations = staff.Select(e => e.Designation).Distinct().OrderBy(d => d).ToList()
        };
    }

    public async Task<AttendanceSummaryResponse> GetAttendanceSummaryAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        EnsureRange(from, to);

        var records = await _attendance.GetInRangeAsync(from, to, ct);

        // Open records (checked in, never checked out) contribute no hours, so the average is
        // taken over closed records only - otherwise an open day drags the average toward zero.
        var closed = records.Where(r => r.IsClosed).ToList();
        var totalHours = closed.Sum(r => r.HoursWorked ?? 0);

        return new AttendanceSummaryResponse
        {
            From = from,
            To = to,
            RecordCount = records.Count,
            PresentCount = records.Count(r => r.Status == AttendanceStatus.Present),
            LateCount = records.Count(r => r.Status == AttendanceStatus.Late),
            HalfDayCount = records.Count(r => r.Status == AttendanceStatus.HalfDay),
            OpenRecords = records.Count - closed.Count,
            TotalHours = Math.Round(totalHours, 2),
            AverageHoursPerRecord = closed.Count == 0 ? 0 : Math.Round(totalHours / closed.Count, 2)
        };
    }

    public async Task<LeaveReportResponse> GetLeaveReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        EnsureRange(from, to);

        var requests = await _leave.GetInRangeAsync(from, to, ct);

        var byType = requests
            .GroupBy(r => r.LeaveType)
            .Select(g => new LeaveCountByType
            {
                LeaveType = g.Key,
                RequestCount = g.Count(),
                ApprovedDays = g.Where(r => r.Status == LeaveStatus.Approved).Sum(r => r.WorkingDays)
            })
            .OrderBy(x => x.LeaveType)
            .ToList();

        return new LeaveReportResponse
        {
            From = from,
            To = to,
            TotalRequests = requests.Count,
            Approved = requests.Count(r => r.Status == LeaveStatus.Approved),
            Rejected = requests.Count(r => r.Status == LeaveStatus.Rejected),
            Pending = requests.Count(r => r.Status == LeaveStatus.Pending),
            Cancelled = requests.Count(r => r.Status == LeaveStatus.Cancelled),
            ApprovedWorkingDays = requests.Where(r => r.Status == LeaveStatus.Approved).Sum(r => r.WorkingDays),
            ByType = byType
        };
    }

    private static void EnsureRange(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new BusinessRuleException("The end of the range cannot precede its start.");
        }
    }
}

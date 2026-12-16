using HRManagement.Domain.Enums;

namespace HRManagement.Application.DTOs;

public record EmployeeStatisticsResponse
{
    public int TotalEmployees { get; init; }
    public int ActiveEmployees { get; init; }
    public int OnProbation { get; init; }
    public int Departed { get; init; }
    public int DepartmentCount { get; init; }
    public double AverageTenureYears { get; init; }
    public IReadOnlyList<HeadcountByDepartment> Headcount { get; init; } = Array.Empty<HeadcountByDepartment>();
}

public record HeadcountByDepartment
{
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public int EmployeeCount { get; init; }
}

public record DepartmentReportResponse
{
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string? ManagerName { get; init; }
    public int TotalEmployees { get; init; }
    public int ActiveEmployees { get; init; }
    public IReadOnlyList<string> Designations { get; init; } = Array.Empty<string>();
}

public record AttendanceSummaryResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int RecordCount { get; init; }
    public int PresentCount { get; init; }
    public int LateCount { get; init; }
    public int HalfDayCount { get; init; }
    public int OpenRecords { get; init; }
    public double TotalHours { get; init; }
    public double AverageHoursPerRecord { get; init; }
}

public record LeaveReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int TotalRequests { get; init; }
    public int Approved { get; init; }
    public int Rejected { get; init; }
    public int Pending { get; init; }
    public int Cancelled { get; init; }
    public decimal ApprovedWorkingDays { get; init; }
    public IReadOnlyList<LeaveCountByType> ByType { get; init; } = Array.Empty<LeaveCountByType>();
}

public record LeaveCountByType
{
    public LeaveType LeaveType { get; init; }
    public int RequestCount { get; init; }
    public decimal ApprovedDays { get; init; }
}

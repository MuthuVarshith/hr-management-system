using HRManagement.Domain.Enums;

namespace HRManagement.Domain.Entities;

public class Employee
{
    public int Id { get; set; }

    /// <summary>Human-facing identifier, unique across the company (e.g. EMP-0042).</summary>
    public string EmployeeNumber { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }

    public DateOnly DateOfJoining { get; set; }
    public string Designation { get; set; } = string.Empty;
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Probation;

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    public ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();

    public string FullName => $"{FirstName} {LastName}".Trim();

    public bool IsEmployed => Status is EmployeeStatus.Active or EmployeeStatus.Probation;
}

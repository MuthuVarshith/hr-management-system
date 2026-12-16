using HRManagement.Application.DTOs;
using HRManagement.Domain.Entities;

namespace HRManagement.Application.Services;

/// <summary>
/// Hand-written projections. A mapper library would add a dependency and a startup configuration step to save
/// a few lines, and hides which fields leave the system - which matters for the user entity.
/// </summary>
public static class Mapping
{
    public static EmployeeResponse ToResponse(this Employee e) => new()
    {
        Id = e.Id,
        EmployeeNumber = e.EmployeeNumber,
        FullName = e.FullName,
        Email = e.Email,
        Phone = e.Phone,
        DateOfJoining = e.DateOfJoining,
        Designation = e.Designation,
        Status = e.Status,
        DepartmentId = e.DepartmentId,
        DepartmentName = e.Department?.Name
    };

    public static DepartmentResponse ToResponse(this Department d, int employeeCount) => new()
    {
        Id = d.Id,
        Name = d.Name,
        Code = d.Code,
        ManagerEmployeeId = d.ManagerEmployeeId,
        ManagerName = d.Manager?.FullName,
        EmployeeCount = employeeCount
    };

    public static LeaveRequestResponse ToResponse(this LeaveRequest r) => new()
    {
        Id = r.Id,
        EmployeeId = r.EmployeeId,
        EmployeeName = r.Employee?.FullName,
        LeaveType = r.LeaveType,
        StartDate = r.StartDate,
        EndDate = r.EndDate,
        IsHalfDay = r.IsHalfDay,
        WorkingDays = r.WorkingDays,
        Reason = r.Reason,
        Status = r.Status,
        DecidedByEmployeeId = r.DecidedByEmployeeId,
        DecidedAtUtc = r.DecidedAtUtc,
        DecisionNote = r.DecisionNote,
        RequestedAtUtc = r.RequestedAtUtc
    };

    public static LeaveBalanceResponse ToResponse(this LeaveBalance b) => new()
    {
        LeaveType = b.LeaveType,
        Year = b.Year,
        EntitledDays = b.EntitledDays,
        UsedDays = b.UsedDays,
        RemainingDays = b.RemainingDays
    };

    public static AttendanceResponse ToResponse(this AttendanceRecord a) => new()
    {
        Id = a.Id,
        EmployeeId = a.EmployeeId,
        EmployeeName = a.Employee?.FullName,
        WorkDate = a.WorkDate,
        CheckInUtc = a.CheckInUtc,
        CheckOutUtc = a.CheckOutUtc,
        // Rounded for presentation; the domain keeps the exact value.
        HoursWorked = a.HoursWorked is null ? null : Math.Round(a.HoursWorked.Value, 2),
        Status = a.Status
    };
}

using HRManagement.Application.Common;
using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class EmployeeService : IEmployeeService
{
    private readonly IEmployeeRepository _employees;
    private readonly IDepartmentRepository _departments;
    private readonly ILeaveRepository _leave;
    private readonly IClock _clock;
    private readonly IUnitOfWork _uow;

    /// <summary>Default annual entitlement, in days, granted on joining.</summary>
    private static readonly IReadOnlyDictionary<LeaveType, decimal> DefaultEntitlements =
        new Dictionary<LeaveType, decimal>
        {
            [LeaveType.Annual] = 18m,
            [LeaveType.Sick] = 12m,
            [LeaveType.Casual] = 6m
        };

    public EmployeeService(
        IEmployeeRepository employees,
        IDepartmentRepository departments,
        ILeaveRepository leave,
        IClock clock,
        IUnitOfWork uow)
    {
        _employees = employees;
        _departments = departments;
        _leave = leave;
        _clock = clock;
        _uow = uow;
    }

    public async Task<EmployeeResponse> CreateAsync(CreateEmployeeRequest request, CancellationToken ct = default)
    {
        var employeeNumber = request.EmployeeNumber.Trim().ToUpperInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _employees.EmployeeNumberExistsAsync(employeeNumber, ct))
        {
            throw new ConflictException($"Employee number {employeeNumber} is already in use.");
        }

        if (await _employees.EmailExistsAsync(email, null, ct))
        {
            throw new ConflictException($"Email {email} is already assigned to another employee.");
        }

        _ = await _departments.GetByIdAsync(request.DepartmentId, ct)
            ?? throw NotFoundException.For("Department", request.DepartmentId);

        if (request.DateOfJoining > _clock.Today.AddYears(1))
        {
            throw new BusinessRuleException("Date of joining is more than a year in the future.");
        }

        var employee = new Employee
        {
            EmployeeNumber = employeeNumber,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            Phone = request.Phone?.Trim(),
            DateOfJoining = request.DateOfJoining,
            Designation = request.Designation.Trim(),
            DepartmentId = request.DepartmentId,
            Status = request.Status
        };

        await _employees.AddAsync(employee, ct);
        await _uow.SaveChangesAsync(ct);

        // A new joiner with no balance rows cannot apply for leave at all, so the entitlement is
        // seeded here rather than left to a separate administrative step someone will forget.
        await SeedLeaveBalancesAsync(employee.Id, _clock.Today.Year, ct);
        await _uow.SaveChangesAsync(ct);

        employee.Department = await _departments.GetByIdAsync(request.DepartmentId, ct);
        return employee.ToResponse();
    }

    public async Task<EmployeeResponse> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct = default)
    {
        var employee = await _employees.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Employee", id);
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _employees.EmailExistsAsync(email, id, ct))
        {
            throw new ConflictException($"Email {email} is already assigned to another employee.");
        }

        if (request.DepartmentId != employee.DepartmentId)
        {
            _ = await _departments.GetByIdAsync(request.DepartmentId, ct)
                ?? throw NotFoundException.For("Department", request.DepartmentId);
        }

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.Email = email;
        employee.Phone = request.Phone?.Trim();
        employee.Designation = request.Designation.Trim();
        employee.DepartmentId = request.DepartmentId;
        employee.Status = request.Status;

        await _uow.SaveChangesAsync(ct);

        var withDepartment = await _employees.GetWithDepartmentAsync(id, ct);
        return (withDepartment ?? employee).ToResponse();
    }

    public async Task<EmployeeResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var employee = await _employees.GetWithDepartmentAsync(id, ct) ?? throw NotFoundException.For("Employee", id);
        return employee.ToResponse();
    }

    public async Task<PagedResult<EmployeeResponse>> SearchAsync(
        string? search, int? departmentId, EmployeeStatus? status, PageRequest page, CancellationToken ct = default)
    {
        var result = await _employees.SearchAsync(search, departmentId, status, page, ct);

        return new PagedResult<EmployeeResponse>
        {
            Items = result.Items.Select(e => e.ToResponse()).ToList(),
            Page = result.Page,
            PageSize = result.PageSize,
            TotalCount = result.TotalCount
        };
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var employee = await _employees.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Employee", id);

        _employees.Remove(employee);
        await _uow.SaveChangesAsync(ct);
    }

    private async Task SeedLeaveBalancesAsync(int employeeId, int year, CancellationToken ct)
    {
        foreach (var (type, days) in DefaultEntitlements)
        {
            await _leave.AddBalanceAsync(
                new LeaveBalance { EmployeeId = employeeId, LeaveType = type, Year = year, EntitledDays = days }, ct);
        }
    }
}

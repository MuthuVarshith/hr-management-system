using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class DepartmentService : IDepartmentService
{
    private readonly IDepartmentRepository _departments;
    private readonly IEmployeeRepository _employees;
    private readonly IUnitOfWork _uow;

    public DepartmentService(IDepartmentRepository departments, IEmployeeRepository employees, IUnitOfWork uow)
    {
        _departments = departments;
        _employees = employees;
        _uow = uow;
    }

    public async Task<DepartmentResponse> CreateAsync(CreateDepartmentRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        if (await _departments.CodeExistsAsync(code, null, ct))
        {
            throw new ConflictException($"Department code {code} is already in use.");
        }

        var department = new Department { Name = request.Name.Trim(), Code = code };

        await _departments.AddAsync(department, ct);
        await _uow.SaveChangesAsync(ct);

        return department.ToResponse(0);
    }

    public async Task<DepartmentResponse> UpdateAsync(int id, UpdateDepartmentRequest request, CancellationToken ct = default)
    {
        var department = await _departments.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Department", id);

        department.Name = request.Name.Trim();
        await _uow.SaveChangesAsync(ct);

        var count = await _departments.CountEmployeesAsync(id, ct);
        return department.ToResponse(count);
    }

    public async Task<DepartmentResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var department = await _departments.GetWithEmployeesAsync(id, ct) ?? throw NotFoundException.For("Department", id);
        return department.ToResponse(department.Employees.Count);
    }

    public async Task<IReadOnlyList<DepartmentResponse>> GetAllAsync(CancellationToken ct = default)
    {
        var departments = await _departments.GetAllAsync(ct);
        var result = new List<DepartmentResponse>(departments.Count);

        foreach (var d in departments)
        {
            result.Add(d.ToResponse(d.Employees.Count));
        }

        return result;
    }

    public async Task<DepartmentResponse> AssignManagerAsync(int id, AssignManagerRequest request, CancellationToken ct = default)
    {
        var department = await _departments.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Department", id);
        var employee = await _employees.GetByIdAsync(request.EmployeeId, ct)
            ?? throw NotFoundException.For("Employee", request.EmployeeId);

        // The membership and employment rules live on the entity, so they hold wherever a manager
        // is assigned rather than only on this path.
        department.AssignManager(employee);
        department.Manager = employee;

        await _uow.SaveChangesAsync(ct);

        var count = await _departments.CountEmployeesAsync(id, ct);
        return department.ToResponse(count);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var department = await _departments.GetByIdAsync(id, ct) ?? throw NotFoundException.For("Department", id);

        // Deleting a department with staff would orphan their records, so the caller must move
        // them first. Returning 409 says which action to take; cascading would silently lose data.
        var headcount = await _departments.CountEmployeesAsync(id, ct);
        if (headcount > 0)
        {
            throw new ConflictException(
                $"Department {id} still has {headcount} employee(s). Reassign them before deleting it.");
        }

        _departments.Remove(department);
        await _uow.SaveChangesAsync(ct);
    }
}

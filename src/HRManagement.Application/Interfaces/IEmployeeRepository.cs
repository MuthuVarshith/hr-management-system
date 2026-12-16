using HRManagement.Application.Common;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;

namespace HRManagement.Application.Interfaces;

public interface IEmployeeRepository : IRepository<Employee>
{
    Task<Employee?> GetWithDepartmentAsync(int id, CancellationToken ct = default);

    Task<PagedResult<Employee>> SearchAsync(
        string? search, int? departmentId, EmployeeStatus? status, PageRequest page, CancellationToken ct = default);

    Task<bool> EmployeeNumberExistsAsync(string employeeNumber, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, int? excludingId = null, CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> GetByDepartmentAsync(int departmentId, CancellationToken ct = default);
}

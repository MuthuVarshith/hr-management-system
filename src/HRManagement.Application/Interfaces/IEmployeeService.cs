using HRManagement.Application.Common;
using HRManagement.Application.DTOs;
using HRManagement.Domain.Enums;

namespace HRManagement.Application.Interfaces;

public interface IEmployeeService
{
    Task<EmployeeResponse> CreateAsync(CreateEmployeeRequest request, CancellationToken ct = default);
    Task<EmployeeResponse> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct = default);
    Task<EmployeeResponse> GetByIdAsync(int id, CancellationToken ct = default);

    Task<PagedResult<EmployeeResponse>> SearchAsync(
        string? search, int? departmentId, EmployeeStatus? status, PageRequest page, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);
}

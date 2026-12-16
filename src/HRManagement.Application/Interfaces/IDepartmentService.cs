using HRManagement.Application.DTOs;

namespace HRManagement.Application.Interfaces;

public interface IDepartmentService
{
    Task<DepartmentResponse> CreateAsync(CreateDepartmentRequest request, CancellationToken ct = default);
    Task<DepartmentResponse> UpdateAsync(int id, UpdateDepartmentRequest request, CancellationToken ct = default);
    Task<DepartmentResponse> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<DepartmentResponse>> GetAllAsync(CancellationToken ct = default);
    Task<DepartmentResponse> AssignManagerAsync(int id, AssignManagerRequest request, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}

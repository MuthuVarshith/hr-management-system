using HRManagement.Domain.Entities;

namespace HRManagement.Application.Interfaces;

public interface IDepartmentRepository : IRepository<Department>
{
    Task<Department?> GetWithEmployeesAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Department>> GetAllAsync(CancellationToken ct = default);
    Task<bool> CodeExistsAsync(string code, int? excludingId = null, CancellationToken ct = default);
    Task<int> CountEmployeesAsync(int departmentId, CancellationToken ct = default);
}

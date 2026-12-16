using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.Infrastructure.Persistence.Repositories;

public class DepartmentRepository : Repository<Department>, IDepartmentRepository
{
    public DepartmentRepository(HrDbContext db) : base(db) { }

    public async Task<Department?> GetWithEmployeesAsync(int id, CancellationToken ct = default) =>
        await Db.Departments
            .Include(d => d.Employees)
            .Include(d => d.Manager)
            .FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task<IReadOnlyList<Department>> GetAllAsync(CancellationToken ct = default) =>
        await Db.Departments
            .Include(d => d.Employees)
            .Include(d => d.Manager)
            .OrderBy(d => d.Name)
            .ToListAsync(ct);

    public Task<bool> CodeExistsAsync(string code, int? excludingId = null, CancellationToken ct = default) =>
        Db.Departments.AnyAsync(d => d.Code == code && (excludingId == null || d.Id != excludingId), ct);

    public Task<int> CountEmployeesAsync(int departmentId, CancellationToken ct = default) =>
        Db.Employees.CountAsync(e => e.DepartmentId == departmentId, ct);
}

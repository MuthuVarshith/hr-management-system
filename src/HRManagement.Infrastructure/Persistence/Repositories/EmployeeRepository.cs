using HRManagement.Application.Common;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.Infrastructure.Persistence.Repositories;

public class EmployeeRepository : Repository<Employee>, IEmployeeRepository
{
    public EmployeeRepository(HrDbContext db) : base(db) { }

    public async Task<Employee?> GetWithDepartmentAsync(int id, CancellationToken ct = default) =>
        await Db.Employees
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<PagedResult<Employee>> SearchAsync(
        string? search, int? departmentId, EmployeeStatus? status, PageRequest page, CancellationToken ct = default)
    {
        var query = Db.Employees.Include(e => e.Department).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            // EF.Functions.Like keeps the filter in SQL. Using ToLower().Contains() would work but
            // forces a scan on some providers; Like maps to the provider's own pattern match.
            query = query.Where(e =>
                EF.Functions.Like(e.FirstName, $"%{term}%") ||
                EF.Functions.Like(e.LastName, $"%{term}%") ||
                EF.Functions.Like(e.Email, $"%{term}%") ||
                EF.Functions.Like(e.EmployeeNumber, $"%{term}%"));
        }

        if (departmentId is not null)
        {
            query = query.Where(e => e.DepartmentId == departmentId);
        }

        if (status is not null)
        {
            query = query.Where(e => e.Status == status);
        }

        // Counted before paging so TotalCount reflects the filter, not the page.
        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(e => e.EmployeeNumber)
            .Skip(page.Skip)
            .Take(page.SafePageSize)
            .ToListAsync(ct);

        return new PagedResult<Employee>
        {
            Items = items,
            Page = page.SafePage,
            PageSize = page.SafePageSize,
            TotalCount = total
        };
    }

    public Task<bool> EmployeeNumberExistsAsync(string employeeNumber, CancellationToken ct = default) =>
        Db.Employees.AnyAsync(e => e.EmployeeNumber == employeeNumber, ct);

    public Task<bool> EmailExistsAsync(string email, int? excludingId = null, CancellationToken ct = default) =>
        Db.Employees.AnyAsync(e => e.Email == email && (excludingId == null || e.Id != excludingId), ct);

    public async Task<IReadOnlyList<Employee>> GetByDepartmentAsync(int departmentId, CancellationToken ct = default) =>
        await Db.Employees
            .Where(e => e.DepartmentId == departmentId)
            .OrderBy(e => e.EmployeeNumber)
            .ToListAsync(ct);
}

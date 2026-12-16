using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.Infrastructure.Persistence.Repositories;

public class AttendanceRepository : Repository<AttendanceRecord>, IAttendanceRepository
{
    public AttendanceRepository(HrDbContext db) : base(db) { }

    public Task<AttendanceRecord?> GetForDateAsync(int employeeId, DateOnly workDate, CancellationToken ct = default) =>
        Db.AttendanceRecords.FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.WorkDate == workDate, ct);

    public async Task<IReadOnlyList<AttendanceRecord>> GetForEmployeeInRangeAsync(
        int employeeId, DateOnly start, DateOnly end, CancellationToken ct = default) =>
        await Db.AttendanceRecords
            .Where(a => a.EmployeeId == employeeId && a.WorkDate >= start && a.WorkDate <= end)
            .OrderBy(a => a.WorkDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AttendanceRecord>> GetInRangeAsync(
        DateOnly start, DateOnly end, CancellationToken ct = default) =>
        await Db.AttendanceRecords
            .Include(a => a.Employee)
            .Where(a => a.WorkDate >= start && a.WorkDate <= end)
            .OrderBy(a => a.WorkDate)
            .ToListAsync(ct);
}

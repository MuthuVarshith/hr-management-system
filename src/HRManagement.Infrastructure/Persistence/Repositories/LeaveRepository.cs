using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.Infrastructure.Persistence.Repositories;

public class LeaveRepository : Repository<LeaveRequest>, ILeaveRepository
{
    public LeaveRepository(HrDbContext db) : base(db) { }

    public async Task<IReadOnlyList<LeaveRequest>> GetForEmployeeAsync(int employeeId, CancellationToken ct = default) =>
        await Db.LeaveRequests
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.StartDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LeaveRequest>> GetPendingAsync(CancellationToken ct = default) =>
        await Db.LeaveRequests
            .Include(r => r.Employee)
            .Where(r => r.Status == LeaveStatus.Pending)
            .OrderBy(r => r.StartDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LeaveRequest>> GetOverlappingAsync(
        int employeeId, DateOnly start, DateOnly end, int? excludingId = null, CancellationToken ct = default) =>
        await Db.LeaveRequests
            .Where(r => r.EmployeeId == employeeId
                && (r.Status == LeaveStatus.Pending || r.Status == LeaveStatus.Approved)
                && (excludingId == null || r.Id != excludingId)
                && r.StartDate <= end && start <= r.EndDate)
            .ToListAsync(ct);

    public Task<LeaveBalance?> GetBalanceAsync(int employeeId, LeaveType type, int year, CancellationToken ct = default) =>
        Db.LeaveBalances.FirstOrDefaultAsync(
            b => b.EmployeeId == employeeId && b.LeaveType == type && b.Year == year, ct);

    public async Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(int employeeId, int year, CancellationToken ct = default) =>
        await Db.LeaveBalances
            .Where(b => b.EmployeeId == employeeId && b.Year == year)
            .OrderBy(b => b.LeaveType)
            .ToListAsync(ct);

    public async Task AddBalanceAsync(LeaveBalance balance, CancellationToken ct = default) =>
        await Db.LeaveBalances.AddAsync(balance, ct);

    /// <summary>Any request intersecting the window, so a request spanning its edge is included.</summary>
    public async Task<IReadOnlyList<LeaveRequest>> GetInRangeAsync(
        DateOnly start, DateOnly end, CancellationToken ct = default) =>
        await Db.LeaveRequests
            .Where(r => r.StartDate <= end && start <= r.EndDate)
            .OrderBy(r => r.StartDate)
            .ToListAsync(ct);
}

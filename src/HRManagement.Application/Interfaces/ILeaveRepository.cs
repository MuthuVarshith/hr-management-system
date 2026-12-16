using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;

namespace HRManagement.Application.Interfaces;

public interface ILeaveRepository : IRepository<LeaveRequest>
{
    Task<IReadOnlyList<LeaveRequest>> GetForEmployeeAsync(int employeeId, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveRequest>> GetPendingAsync(CancellationToken ct = default);

    /// <summary>Open (pending or approved) requests for this employee that intersect the given range.</summary>
    Task<IReadOnlyList<LeaveRequest>> GetOverlappingAsync(
        int employeeId, DateOnly start, DateOnly end, int? excludingId = null, CancellationToken ct = default);

    Task<LeaveBalance?> GetBalanceAsync(int employeeId, LeaveType type, int year, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveBalance>> GetBalancesAsync(int employeeId, int year, CancellationToken ct = default);
    Task AddBalanceAsync(LeaveBalance balance, CancellationToken ct = default);

    Task<IReadOnlyList<LeaveRequest>> GetInRangeAsync(DateOnly start, DateOnly end, CancellationToken ct = default);
}

using HRManagement.Domain.Entities;

namespace HRManagement.Application.Interfaces;

public interface IAttendanceRepository : IRepository<AttendanceRecord>
{
    Task<AttendanceRecord?> GetForDateAsync(int employeeId, DateOnly workDate, CancellationToken ct = default);

    Task<IReadOnlyList<AttendanceRecord>> GetForEmployeeInRangeAsync(
        int employeeId, DateOnly start, DateOnly end, CancellationToken ct = default);

    Task<IReadOnlyList<AttendanceRecord>> GetInRangeAsync(
        DateOnly start, DateOnly end, CancellationToken ct = default);
}

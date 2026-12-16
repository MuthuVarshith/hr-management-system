using HRManagement.Application.DTOs;

namespace HRManagement.Application.Interfaces;

public interface ILeaveService
{
    Task<LeaveRequestResponse> ApplyAsync(int employeeId, CreateLeaveRequest request, CancellationToken ct = default);
    Task<LeaveRequestResponse> DecideAsync(int leaveRequestId, LeaveDecisionRequest request, CancellationToken ct = default);
    Task<LeaveRequestResponse> CancelAsync(int leaveRequestId, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveRequestResponse>> GetHistoryAsync(int employeeId, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveRequestResponse>> GetPendingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LeaveBalanceResponse>> GetBalancesAsync(int employeeId, int year, CancellationToken ct = default);
}

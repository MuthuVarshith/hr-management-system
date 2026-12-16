using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class LeaveService : ILeaveService
{
    private readonly ILeaveRepository _leave;
    private readonly IEmployeeRepository _employees;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IUnitOfWork _uow;

    public LeaveService(
        ILeaveRepository leave,
        IEmployeeRepository employees,
        ICurrentUser currentUser,
        IClock clock,
        IUnitOfWork uow)
    {
        _leave = leave;
        _employees = employees;
        _currentUser = currentUser;
        _clock = clock;
        _uow = uow;
    }

    public async Task<LeaveRequestResponse> ApplyAsync(
        int employeeId, CreateLeaveRequest request, CancellationToken ct = default)
    {
        var employee = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        if (!employee.IsEmployed)
        {
            throw new BusinessRuleException("An employee who has left cannot apply for leave.");
        }

        if (request.StartDate < employee.DateOfJoining)
        {
            throw new BusinessRuleException("Leave cannot start before the employee's joining date.");
        }

        // Date-range and half-day rules live in the factory, so they are enforced identically
        // wherever a request is built, including the seeding path.
        var leaveRequest = LeaveRequest.Create(
            employeeId, request.LeaveType, request.StartDate, request.EndDate, request.IsHalfDay, request.Reason);

        var clashes = await _leave.GetOverlappingAsync(employeeId, request.StartDate, request.EndDate, null, ct);
        if (clashes.Count > 0)
        {
            var first = clashes[0];
            throw new ConflictException(
                $"Leave request {first.Id} ({first.StartDate:yyyy-MM-dd} to {first.EndDate:yyyy-MM-dd}) already covers these dates.");
        }

        // Checked on apply so the employee is told immediately, and checked again on approval
        // because another request may consume the balance in between.
        await EnsureBalanceCoversAsync(employeeId, leaveRequest, ct);

        await _leave.AddAsync(leaveRequest, ct);
        await _uow.SaveChangesAsync(ct);

        return leaveRequest.ToResponse();
    }

    public async Task<LeaveRequestResponse> DecideAsync(
        int leaveRequestId, LeaveDecisionRequest request, CancellationToken ct = default)
    {
        var leaveRequest = await _leave.GetByIdAsync(leaveRequestId, ct)
            ?? throw NotFoundException.For("LeaveRequest", leaveRequestId);

        var approverEmployeeId = _currentUser.EmployeeId
            ?? throw new ForbiddenException("The acting account is not linked to an employee record.");

        await using var _ = await _uow.BeginTransactionAsync(ct);
        try
        {
            // Status change and balance deduction must land together: an approved leave that did
            // not deduct is free leave, and a deduction without approval is a stolen day.
            leaveRequest.Decide(request.Decision, approverEmployeeId, request.Note);

            if (request.Decision == LeaveStatus.Approved)
            {
                await ConsumeBalanceAsync(leaveRequest, ct);
            }

            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        return leaveRequest.ToResponse();
    }

    public async Task<LeaveRequestResponse> CancelAsync(int leaveRequestId, CancellationToken ct = default)
    {
        var leaveRequest = await _leave.GetByIdAsync(leaveRequestId, ct)
            ?? throw NotFoundException.For("LeaveRequest", leaveRequestId);

        // An employee may cancel only their own leave; HR and Admin may cancel anyone's.
        if (!_currentUser.IsInRole(UserRole.HR) && !_currentUser.IsInRole(UserRole.Admin)
            && _currentUser.EmployeeId != leaveRequest.EmployeeId)
        {
            throw new ForbiddenException("You can only cancel your own leave requests.");
        }

        var wasApproved = leaveRequest.Status == LeaveStatus.Approved;

        await using var _ = await _uow.BeginTransactionAsync(ct);
        try
        {
            leaveRequest.Cancel();

            // Only an approved request ever consumed the balance, so only that one gives days back.
            if (wasApproved && leaveRequest.LeaveType != LeaveType.Unpaid)
            {
                var balance = await _leave.GetBalanceAsync(
                    leaveRequest.EmployeeId, leaveRequest.LeaveType, leaveRequest.StartDate.Year, ct);

                balance?.Restore(leaveRequest.WorkingDays);
            }

            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }

        return leaveRequest.ToResponse();
    }

    public async Task<IReadOnlyList<LeaveRequestResponse>> GetHistoryAsync(int employeeId, CancellationToken ct = default)
    {
        var requests = await _leave.GetForEmployeeAsync(employeeId, ct);
        return requests.Select(r => r.ToResponse()).ToList();
    }

    public async Task<IReadOnlyList<LeaveRequestResponse>> GetPendingAsync(CancellationToken ct = default)
    {
        var requests = await _leave.GetPendingAsync(ct);
        return requests.Select(r => r.ToResponse()).ToList();
    }

    public async Task<IReadOnlyList<LeaveBalanceResponse>> GetBalancesAsync(
        int employeeId, int year, CancellationToken ct = default)
    {
        _ = await _employees.GetByIdAsync(employeeId, ct) ?? throw NotFoundException.For("Employee", employeeId);

        var balances = await _leave.GetBalancesAsync(employeeId, year, ct);
        return balances.Select(b => b.ToResponse()).ToList();
    }

    /// <summary>Unpaid leave has no entitlement to exhaust, so it is never balance-checked.</summary>
    private async Task EnsureBalanceCoversAsync(int employeeId, LeaveRequest request, CancellationToken ct)
    {
        if (request.LeaveType == LeaveType.Unpaid)
        {
            return;
        }

        var balance = await _leave.GetBalanceAsync(employeeId, request.LeaveType, request.StartDate.Year, ct)
            ?? throw new BusinessRuleException(
                $"No {request.LeaveType} entitlement exists for {request.StartDate.Year}.");

        if (!balance.CanAbsorb(request.WorkingDays))
        {
            throw new BusinessRuleException(
                $"{request.LeaveType} balance for {balance.Year} has {balance.RemainingDays} day(s) remaining; {request.WorkingDays} requested.");
        }
    }

    private async Task ConsumeBalanceAsync(LeaveRequest request, CancellationToken ct)
    {
        if (request.LeaveType == LeaveType.Unpaid)
        {
            return;
        }

        var balance = await _leave.GetBalanceAsync(request.EmployeeId, request.LeaveType, request.StartDate.Year, ct)
            ?? throw new BusinessRuleException(
                $"No {request.LeaveType} entitlement exists for {request.StartDate.Year}.");

        balance.Consume(request.WorkingDays);
    }
}

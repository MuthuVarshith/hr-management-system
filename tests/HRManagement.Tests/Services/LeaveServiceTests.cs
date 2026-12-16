using FluentAssertions;
using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Application.Services;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;
using Moq;

namespace HRManagement.Tests.Services;

public class LeaveServiceTests
{
    private readonly Mock<ILeaveRepository> _leave = new();
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly FakeClock _clock = FakeClock.On(2026, 3, 1);

    private static readonly DateOnly Monday = new(2026, 3, 2);
    private static readonly DateOnly Tuesday = new(2026, 3, 3);

    public LeaveServiceTests()
    {
        _uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<IAsyncDisposable>());
    }

    private LeaveService CreateService(ICurrentUser? currentUser = null) =>
        new(_leave.Object, _employees.Object, currentUser ?? FakeCurrentUser.Hr(99), _clock, _uow.Object);

    private void HaveEmployee(int id = 1, EmployeeStatus status = EmployeeStatus.Active) =>
        _employees.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = id, Status = status, DateOfJoining = new DateOnly(2026, 1, 1) });

    private void HaveBalance(decimal entitled, decimal used, LeaveType type = LeaveType.Annual) =>
        _leave.Setup(r => r.GetBalanceAsync(1, type, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveBalance { EmployeeId = 1, LeaveType = type, Year = 2026, EntitledDays = entitled, UsedDays = used });

    private void HaveNoOverlaps() =>
        _leave.Setup(r => r.GetOverlappingAsync(
                It.IsAny<int>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<LeaveRequest>());

    private static CreateLeaveRequest Request(LeaveType type = LeaveType.Annual) =>
        new() { LeaveType = type, StartDate = Monday, EndDate = Tuesday, Reason = "Personal" };

    [Fact]
    public async Task Apply_stores_the_request_when_the_balance_covers_it()
    {
        HaveEmployee();
        HaveNoOverlaps();
        HaveBalance(18m, 0m);

        var result = await CreateService().ApplyAsync(1, Request());

        result.WorkingDays.Should().Be(2m);
        result.Status.Should().Be(LeaveStatus.Pending);
        _leave.Verify(r => r.AddAsync(It.IsAny<LeaveRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Apply_rejects_dates_already_covered_by_another_open_request()
    {
        HaveEmployee();
        HaveBalance(18m, 0m);
        _leave.Setup(r => r.GetOverlappingAsync(1, Monday, Tuesday, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new LeaveRequest { Id = 7, StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Approved }
            });

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*7*already covers*");
        _leave.Verify(r => r.AddAsync(It.IsAny<LeaveRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Apply_rejects_a_request_larger_than_the_remaining_balance()
    {
        HaveEmployee();
        HaveNoOverlaps();
        HaveBalance(18m, 17m); // one day left, two requested

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*1 day(s) remaining*");
        _leave.Verify(r => r.AddAsync(It.IsAny<LeaveRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Apply_does_not_balance_check_unpaid_leave()
    {
        HaveEmployee();
        HaveNoOverlaps();
        // Deliberately no balance row for Unpaid: it must not be looked up at all.

        var result = await CreateService().ApplyAsync(1, Request(LeaveType.Unpaid));

        result.LeaveType.Should().Be(LeaveType.Unpaid);
        _leave.Verify(r => r.GetBalanceAsync(
            It.IsAny<int>(), LeaveType.Unpaid, It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Apply_rejects_a_request_with_no_entitlement_row_for_that_year()
    {
        HaveEmployee();
        HaveNoOverlaps();
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LeaveBalance?)null);

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*No Annual entitlement*");
    }

    [Theory]
    [InlineData(EmployeeStatus.Resigned)]
    [InlineData(EmployeeStatus.Terminated)]
    public async Task Apply_rejects_an_employee_who_has_left(EmployeeStatus status)
    {
        HaveEmployee(status: status);

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*has left*");
    }

    [Fact]
    public async Task Apply_rejects_leave_starting_before_the_joining_date()
    {
        _employees.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 1, Status = EmployeeStatus.Active, DateOfJoining = new DateOnly(2026, 6, 1) });

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*before the employee's joining date*");
    }

    [Fact]
    public async Task Apply_404s_for_an_unknown_employee()
    {
        _employees.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Employee?)null);

        var act = () => CreateService().ApplyAsync(1, Request());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Decide_approves_and_deducts_the_balance_in_one_transaction()
    {
        var balance = new LeaveBalance { EmployeeId = 1, LeaveType = LeaveType.Annual, Year = 2026, EntitledDays = 18m };
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest
            {
                Id = 5, EmployeeId = 1, LeaveType = LeaveType.Annual,
                StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Pending
            });
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(balance);

        var result = await CreateService().DecideAsync(5, new LeaveDecisionRequest { Decision = LeaveStatus.Approved });

        result.Status.Should().Be(LeaveStatus.Approved);
        balance.UsedDays.Should().Be(2m);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Decide_does_not_touch_the_balance_when_rejecting()
    {
        var balance = new LeaveBalance { EmployeeId = 1, LeaveType = LeaveType.Annual, Year = 2026, EntitledDays = 18m };
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest
            {
                Id = 5, EmployeeId = 1, StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Pending
            });
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(balance);

        var result = await CreateService().DecideAsync(5, new LeaveDecisionRequest { Decision = LeaveStatus.Rejected });

        result.Status.Should().Be(LeaveStatus.Rejected);
        balance.UsedDays.Should().Be(0m);
    }

    [Fact]
    public async Task Decide_rolls_back_when_the_balance_cannot_absorb_the_approval()
    {
        // The balance was consumed by another request between apply and approve.
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest
            {
                Id = 5, EmployeeId = 1, StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Pending
            });
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveBalance
            {
                EmployeeId = 1, LeaveType = LeaveType.Annual, Year = 2026, EntitledDays = 18m, UsedDays = 17m
            });

        var act = () => CreateService().DecideAsync(5, new LeaveDecisionRequest { Decision = LeaveStatus.Approved });

        await act.Should().ThrowAsync<BusinessRuleException>();
        _uow.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Decide_refuses_an_account_with_no_employee_record()
    {
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest { Id = 5, EmployeeId = 1, Status = LeaveStatus.Pending });

        var admin = new FakeCurrentUser { UserId = 1, EmployeeId = null, Role = UserRole.Admin };

        var act = () => CreateService(admin).DecideAsync(5, new LeaveDecisionRequest { Decision = LeaveStatus.Approved });

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*not linked to an employee*");
    }

    [Fact]
    public async Task Cancel_returns_the_days_when_the_request_was_approved()
    {
        var balance = new LeaveBalance
        {
            EmployeeId = 1, LeaveType = LeaveType.Annual, Year = 2026, EntitledDays = 18m, UsedDays = 2m
        };
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest
            {
                Id = 5, EmployeeId = 1, StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Approved
            });
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(balance);

        var result = await CreateService().CancelAsync(5);

        result.Status.Should().Be(LeaveStatus.Cancelled);
        balance.UsedDays.Should().Be(0m);
    }

    [Fact]
    public async Task Cancel_does_not_credit_days_for_a_request_that_was_only_pending()
    {
        // A pending request never consumed the balance, so cancelling must not add days to it.
        var balance = new LeaveBalance
        {
            EmployeeId = 1, LeaveType = LeaveType.Annual, Year = 2026, EntitledDays = 18m, UsedDays = 4m
        };
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest
            {
                Id = 5, EmployeeId = 1, StartDate = Monday, EndDate = Tuesday, Status = LeaveStatus.Pending
            });
        _leave.Setup(r => r.GetBalanceAsync(1, LeaveType.Annual, 2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(balance);

        await CreateService().CancelAsync(5);

        balance.UsedDays.Should().Be(4m);
    }

    [Fact]
    public async Task Cancel_refuses_an_employee_cancelling_someone_elses_leave()
    {
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest { Id = 5, EmployeeId = 1, Status = LeaveStatus.Pending });

        var act = () => CreateService(FakeCurrentUser.Employee(2)).CancelAsync(5);

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*only cancel your own*");
    }

    [Fact]
    public async Task Cancel_allows_an_employee_to_cancel_their_own_leave()
    {
        _leave.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LeaveRequest { Id = 5, EmployeeId = 2, Status = LeaveStatus.Pending });

        var result = await CreateService(FakeCurrentUser.Employee(2)).CancelAsync(5);

        result.Status.Should().Be(LeaveStatus.Cancelled);
    }
}

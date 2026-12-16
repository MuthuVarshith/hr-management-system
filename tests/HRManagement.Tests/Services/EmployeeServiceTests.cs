using FluentAssertions;
using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Application.Services;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;
using Moq;

namespace HRManagement.Tests.Services;

public class EmployeeServiceTests
{
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IDepartmentRepository> _departments = new();
    private readonly Mock<ILeaveRepository> _leave = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly FakeClock _clock = FakeClock.On(2026, 3, 2);

    private EmployeeService CreateService() =>
        new(_employees.Object, _departments.Object, _leave.Object, _clock, _uow.Object);

    private static CreateEmployeeRequest Request() => new()
    {
        EmployeeNumber = "emp-0042",
        FirstName = "Asha",
        LastName = "Rao",
        Email = "Asha.Rao@Example.com",
        DateOfJoining = new DateOnly(2026, 3, 1),
        Designation = "Developer",
        DepartmentId = 3
    };

    private void HaveDepartment() =>
        _departments.Setup(r => r.GetByIdAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = 3, Name = "Engineering", Code = "ENG" });

    [Fact]
    public async Task Create_normalises_the_employee_number_and_email()
    {
        HaveDepartment();

        var result = await CreateService().CreateAsync(Request());

        result.EmployeeNumber.Should().Be("EMP-0042");
        result.Email.Should().Be("asha.rao@example.com");
    }

    [Fact]
    public async Task Create_seeds_a_leave_balance_for_each_entitled_type()
    {
        // Without this a new joiner cannot apply for leave at all.
        HaveDepartment();

        await CreateService().CreateAsync(Request());

        _leave.Verify(r => r.AddBalanceAsync(
            It.Is<LeaveBalance>(b => b.LeaveType == LeaveType.Annual && b.EntitledDays == 18m),
            It.IsAny<CancellationToken>()), Times.Once);
        _leave.Verify(r => r.AddBalanceAsync(
            It.Is<LeaveBalance>(b => b.LeaveType == LeaveType.Sick), It.IsAny<CancellationToken>()), Times.Once);
        _leave.Verify(r => r.AddBalanceAsync(
            It.Is<LeaveBalance>(b => b.LeaveType == LeaveType.Casual), It.IsAny<CancellationToken>()), Times.Once);

        // Unpaid has no entitlement, so no row is created for it.
        _leave.Verify(r => r.AddBalanceAsync(
            It.Is<LeaveBalance>(b => b.LeaveType == LeaveType.Unpaid), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_employee_number()
    {
        HaveDepartment();
        _employees.Setup(r => r.EmployeeNumberExistsAsync("EMP-0042", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => CreateService().CreateAsync(Request());

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*EMP-0042*already in use*");
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_email()
    {
        HaveDepartment();
        _employees.Setup(r => r.EmailExistsAsync("asha.rao@example.com", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var act = () => CreateService().CreateAsync(Request());

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already assigned*");
    }

    [Fact]
    public async Task Create_404s_for_an_unknown_department()
    {
        _departments.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Department?)null);

        var act = () => CreateService().CreateAsync(Request());

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("*Department*");
    }

    [Fact]
    public async Task Create_rejects_a_joining_date_far_in_the_future()
    {
        HaveDepartment();
        var request = Request() with { DateOfJoining = new DateOnly(2028, 1, 1) };

        var act = () => CreateService().CreateAsync(request);

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*year in the future*");
    }

    [Fact]
    public async Task Update_allows_an_employee_to_keep_their_own_email()
    {
        // The duplicate check must exclude the row being updated, or every save would conflict.
        _employees.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 7, DepartmentId = 3, Email = "asha.rao@example.com" });
        _employees.Setup(r => r.EmailExistsAsync("asha.rao@example.com", 7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _employees.Setup(r => r.GetWithDepartmentAsync(7, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 7, DepartmentId = 3, Email = "asha.rao@example.com", FirstName = "Asha" });

        var result = await CreateService().UpdateAsync(7, new UpdateEmployeeRequest
        {
            FirstName = "Asha",
            LastName = "Rao",
            Email = "asha.rao@example.com",
            Designation = "Senior Developer",
            DepartmentId = 3,
            Status = EmployeeStatus.Active
        });

        result.Email.Should().Be("asha.rao@example.com");
    }
}

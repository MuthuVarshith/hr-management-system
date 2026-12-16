using FluentAssertions;
using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Application.Services;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;
using Moq;

namespace HRManagement.Tests.Services;

public class DepartmentServiceTests
{
    private readonly Mock<IDepartmentRepository> _departments = new();
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    private DepartmentService CreateService() => new(_departments.Object, _employees.Object, _uow.Object);

    [Fact]
    public async Task Create_upper_cases_the_code()
    {
        var result = await CreateService().CreateAsync(new CreateDepartmentRequest { Name = "Engineering", Code = "eng" });

        result.Code.Should().Be("ENG");
    }

    [Fact]
    public async Task Create_rejects_a_duplicate_code()
    {
        _departments.Setup(r => r.CodeExistsAsync("ENG", null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => CreateService().CreateAsync(new CreateDepartmentRequest { Name = "Engineering", Code = "ENG" });

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already in use*");
    }

    [Fact]
    public async Task Delete_refuses_a_department_that_still_has_staff()
    {
        // Cascading would orphan every employee record; the caller must reassign them first.
        _departments.Setup(r => r.GetByIdAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = 3, Name = "Engineering", Code = "ENG" });
        _departments.Setup(r => r.CountEmployeesAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(4);

        var act = () => CreateService().DeleteAsync(3);

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*still has 4 employee(s)*");
        _departments.Verify(r => r.Remove(It.IsAny<Department>()), Times.Never);
    }

    [Fact]
    public async Task Delete_removes_an_empty_department()
    {
        var department = new Department { Id = 3, Name = "Engineering", Code = "ENG" };
        _departments.Setup(r => r.GetByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(department);
        _departments.Setup(r => r.CountEmployeesAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(0);

        await CreateService().DeleteAsync(3);

        _departments.Verify(r => r.Remove(department), Times.Once);
    }

    [Fact]
    public async Task AssignManager_rejects_an_employee_from_a_different_department()
    {
        _departments.Setup(r => r.GetByIdAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Department { Id = 3, Name = "Engineering", Code = "ENG" });
        _employees.Setup(r => r.GetByIdAsync(11, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 11, DepartmentId = 9, Status = EmployeeStatus.Active });

        var act = () => CreateService().AssignManagerAsync(3, new AssignManagerRequest { EmployeeId = 11 });

        await act.Should().ThrowAsync<BusinessRuleException>();
    }
}

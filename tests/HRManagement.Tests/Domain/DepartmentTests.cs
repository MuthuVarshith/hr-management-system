using FluentAssertions;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Tests.Domain;

public class DepartmentTests
{
    [Fact]
    public void AssignManager_accepts_an_employee_of_that_department()
    {
        var department = new Department { Id = 5, Name = "Engineering", Code = "ENG" };
        var employee = new Employee { Id = 11, DepartmentId = 5, Status = EmployeeStatus.Active };

        department.AssignManager(employee);

        department.ManagerEmployeeId.Should().Be(11);
    }

    [Fact]
    public void AssignManager_refuses_an_employee_from_another_department()
    {
        var department = new Department { Id = 5, Name = "Engineering", Code = "ENG" };
        var outsider = new Employee { Id = 11, DepartmentId = 9, Status = EmployeeStatus.Active };

        var act = () => department.AssignManager(outsider);

        act.Should().Throw<BusinessRuleException>().WithMessage("*cannot manage*");
        department.ManagerEmployeeId.Should().BeNull();
    }

    [Theory]
    [InlineData(EmployeeStatus.Resigned)]
    [InlineData(EmployeeStatus.Terminated)]
    public void AssignManager_refuses_someone_who_has_left(EmployeeStatus status)
    {
        var department = new Department { Id = 5, Name = "Engineering", Code = "ENG" };
        var leaver = new Employee { Id = 11, DepartmentId = 5, Status = status };

        var act = () => department.AssignManager(leaver);

        act.Should().Throw<BusinessRuleException>().WithMessage("*left the company*");
    }
}

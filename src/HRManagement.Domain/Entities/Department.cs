using HRManagement.Domain.Exceptions;

namespace HRManagement.Domain.Entities;

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    /// <summary>The employee who manages this department, if one is assigned.</summary>
    public int? ManagerEmployeeId { get; set; }
    public Employee? Manager { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Employee> Employees { get; set; } = new List<Employee>();

    /// <summary>
    /// A manager must belong to the department they manage, otherwise the reporting line in every
    /// report is a lie. Checked here rather than in the service so it holds for any caller.
    /// </summary>
    public void AssignManager(Employee employee)
    {
        if (employee.DepartmentId != Id)
        {
            throw new BusinessRuleException(
                $"Employee {employee.Id} belongs to department {employee.DepartmentId} and cannot manage department {Id}.");
        }

        if (employee.Status is Enums.EmployeeStatus.Resigned or Enums.EmployeeStatus.Terminated)
        {
            throw new BusinessRuleException($"Employee {employee.Id} has left the company and cannot be a manager.");
        }

        ManagerEmployeeId = employee.Id;
    }
}

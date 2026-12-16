using HRManagement.Application.Interfaces;
using HRManagement.Domain.Enums;

namespace HRManagement.Tests;

public class FakeCurrentUser : ICurrentUser
{
    public int? UserId { get; set; }
    public int? EmployeeId { get; set; }
    public UserRole? Role { get; set; }

    public bool IsInRole(UserRole role) => Role == role;

    public static FakeCurrentUser Hr(int employeeId) =>
        new() { UserId = 1, EmployeeId = employeeId, Role = UserRole.HR };

    public static FakeCurrentUser Employee(int employeeId) =>
        new() { UserId = 2, EmployeeId = employeeId, Role = UserRole.Employee };
}

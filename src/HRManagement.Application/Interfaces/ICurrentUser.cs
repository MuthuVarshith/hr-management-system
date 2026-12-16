using HRManagement.Domain.Enums;

namespace HRManagement.Application.Interfaces;

/// <summary>The caller behind the current request, read from the validated JWT.</summary>
public interface ICurrentUser
{
    int? UserId { get; }
    int? EmployeeId { get; }
    UserRole? Role { get; }
    bool IsInRole(UserRole role);
}

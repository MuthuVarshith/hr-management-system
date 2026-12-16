using HRManagement.Domain.Enums;

namespace HRManagement.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Employee;

    /// <summary>
    /// Links a login to a personnel record. Null for Admin accounts that administer the system
    /// without being staff, which is why this is nullable rather than required.
    /// </summary>
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

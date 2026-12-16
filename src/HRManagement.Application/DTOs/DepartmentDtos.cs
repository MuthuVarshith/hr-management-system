using System.ComponentModel.DataAnnotations;

namespace HRManagement.Application.DTOs;

public record CreateDepartmentRequest
{
    [Required, MaxLength(120)]
    public string Name { get; init; } = string.Empty;

    [Required, MaxLength(16)]
    public string Code { get; init; } = string.Empty;
}

public record UpdateDepartmentRequest
{
    [Required, MaxLength(120)]
    public string Name { get; init; } = string.Empty;
}

public record AssignManagerRequest
{
    [Required]
    public int EmployeeId { get; init; }
}

public record DepartmentResponse
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public int? ManagerEmployeeId { get; init; }
    public string? ManagerName { get; init; }
    public int EmployeeCount { get; init; }
}

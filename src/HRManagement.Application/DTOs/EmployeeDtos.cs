using System.ComponentModel.DataAnnotations;
using HRManagement.Domain.Enums;

namespace HRManagement.Application.DTOs;

public record CreateEmployeeRequest
{
    [Required, MaxLength(32)]
    public string EmployeeNumber { get; init; } = string.Empty;

    [Required, MaxLength(80)]
    public string FirstName { get; init; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = string.Empty;

    [Phone, MaxLength(32)]
    public string? Phone { get; init; }

    [Required]
    public DateOnly DateOfJoining { get; init; }

    [Required, MaxLength(120)]
    public string Designation { get; init; } = string.Empty;

    [Required]
    public int DepartmentId { get; init; }

    public EmployeeStatus Status { get; init; } = EmployeeStatus.Probation;
}

public record UpdateEmployeeRequest
{
    [Required, MaxLength(80)]
    public string FirstName { get; init; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; init; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = string.Empty;

    [Phone, MaxLength(32)]
    public string? Phone { get; init; }

    [Required, MaxLength(120)]
    public string Designation { get; init; } = string.Empty;

    [Required]
    public int DepartmentId { get; init; }

    [Required]
    public EmployeeStatus Status { get; init; }
}

public record EmployeeResponse
{
    public int Id { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public DateOnly DateOfJoining { get; init; }
    public string Designation { get; init; } = string.Empty;
    public EmployeeStatus Status { get; init; }
    public int DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
}

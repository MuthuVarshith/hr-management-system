using System.ComponentModel.DataAnnotations;
using HRManagement.Domain.Enums;

namespace HRManagement.Application.DTOs;

public record CreateLeaveRequest
{
    [Required]
    public LeaveType LeaveType { get; init; }

    [Required]
    public DateOnly StartDate { get; init; }

    [Required]
    public DateOnly EndDate { get; init; }

    public bool IsHalfDay { get; init; }

    [Required, MaxLength(500)]
    public string Reason { get; init; } = string.Empty;
}

public record LeaveDecisionRequest
{
    /// <summary>Approved or Rejected; any other value is refused by the domain.</summary>
    [Required]
    public LeaveStatus Decision { get; init; }

    [MaxLength(500)]
    public string? Note { get; init; }
}

public record LeaveRequestResponse
{
    public int Id { get; init; }
    public int EmployeeId { get; init; }
    public string? EmployeeName { get; init; }
    public LeaveType LeaveType { get; init; }
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public bool IsHalfDay { get; init; }
    public decimal WorkingDays { get; init; }
    public string Reason { get; init; } = string.Empty;
    public LeaveStatus Status { get; init; }
    public int? DecidedByEmployeeId { get; init; }
    public DateTime? DecidedAtUtc { get; init; }
    public string? DecisionNote { get; init; }
    public DateTime RequestedAtUtc { get; init; }
}

public record LeaveBalanceResponse
{
    public LeaveType LeaveType { get; init; }
    public int Year { get; init; }
    public decimal EntitledDays { get; init; }
    public decimal UsedDays { get; init; }
    public decimal RemainingDays { get; init; }
}

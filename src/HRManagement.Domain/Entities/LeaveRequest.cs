using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Domain.Entities;

public class LeaveRequest
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public LeaveType LeaveType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>Only meaningful for a single-day request; validated in <see cref="Create"/>.</summary>
    public bool IsHalfDay { get; set; }

    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;

    public int? DecidedByEmployeeId { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }

    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Weekends are not deducted from a leave balance, so a Friday-to-Monday request costs two
    /// days, not four. shortcut: public holidays are not modelled, so a request spanning one is
    /// over-counted by a day; add a Holidays table when the company calendar is available.
    /// </summary>
    public decimal WorkingDays
    {
        get
        {
            if (IsHalfDay)
            {
                return 0.5m;
            }

            var days = 0;
            for (var d = StartDate; d <= EndDate; d = d.AddDays(1))
            {
                if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                {
                    days++;
                }
            }

            return days;
        }
    }

    public bool IsOpen => Status is LeaveStatus.Pending or LeaveStatus.Approved;

    /// <summary>Two requests clash when their date ranges intersect at all.</summary>
    public bool Overlaps(DateOnly start, DateOnly end) => StartDate <= end && start <= EndDate;

    public static LeaveRequest Create(
        int employeeId, LeaveType leaveType, DateOnly startDate, DateOnly endDate, bool isHalfDay, string reason)
    {
        if (endDate < startDate)
        {
            throw new BusinessRuleException("Leave end date cannot be before the start date.");
        }

        if (isHalfDay && startDate != endDate)
        {
            throw new BusinessRuleException("A half-day leave must start and end on the same date.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new BusinessRuleException("A reason is required for a leave request.");
        }

        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveType = leaveType,
            StartDate = startDate,
            EndDate = endDate,
            IsHalfDay = isHalfDay,
            Reason = reason.Trim()
        };

        // A request made up entirely of weekend dates would deduct nothing and approve nothing,
        // so it is rejected as a mistake rather than stored as a no-op.
        if (request.WorkingDays == 0)
        {
            throw new BusinessRuleException("The requested dates contain no working days.");
        }

        return request;
    }

    public void Decide(LeaveStatus decision, int decidedByEmployeeId, string? note)
    {
        if (decision is not (LeaveStatus.Approved or LeaveStatus.Rejected))
        {
            throw new BusinessRuleException($"{decision} is not a decision an approver can record.");
        }

        if (Status != LeaveStatus.Pending)
        {
            throw new BusinessRuleException($"Leave request {Id} is already {Status} and cannot be decided again.");
        }

        if (decidedByEmployeeId == EmployeeId)
        {
            throw new ForbiddenException("An employee cannot decide their own leave request.");
        }

        Status = decision;
        DecidedByEmployeeId = decidedByEmployeeId;
        DecidedAtUtc = DateTime.UtcNow;
        DecisionNote = note;
    }

    public void Cancel()
    {
        if (Status == LeaveStatus.Cancelled)
        {
            throw new ConflictException($"Leave request {Id} is already cancelled.");
        }

        if (Status == LeaveStatus.Rejected)
        {
            throw new BusinessRuleException("A rejected leave request cannot be cancelled.");
        }

        Status = LeaveStatus.Cancelled;
    }
}

using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Domain.Entities;

/// <summary>One row per employee, leave type and calendar year.</summary>
public class LeaveBalance
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public LeaveType LeaveType { get; set; }
    public int Year { get; set; }

    public decimal EntitledDays { get; set; }
    public decimal UsedDays { get; set; }

    public decimal RemainingDays => EntitledDays - UsedDays;

    /// <summary>
    /// Unpaid leave is deliberately not balance-checked: it has no entitlement to exhaust, which
    /// is the whole point of it, so callers must not gate an unpaid request on this method.
    /// </summary>
    public bool CanAbsorb(decimal days) => LeaveType == LeaveType.Unpaid || days <= RemainingDays;

    public void Consume(decimal days)
    {
        if (days <= 0)
        {
            throw new BusinessRuleException("Days consumed must be greater than zero.");
        }

        if (!CanAbsorb(days))
        {
            throw new BusinessRuleException(
                $"{LeaveType} balance for {Year} has {RemainingDays} day(s) remaining; {days} requested.");
        }

        UsedDays += days;
    }

    /// <summary>Returns days to the balance when an approved leave is later cancelled.</summary>
    public void Restore(decimal days)
    {
        if (days <= 0)
        {
            throw new BusinessRuleException("Days restored must be greater than zero.");
        }

        // Clamped at zero so a double-cancel cannot manufacture entitlement out of nothing.
        UsedDays = Math.Max(0, UsedDays - days);
    }
}

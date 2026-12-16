namespace HRManagement.Application.Interfaces;

/// <summary>
/// Attendance and leave decisions depend on the current instant, so it is injected rather than
/// read from DateTime.UtcNow, letting tests pin a date instead of sleeping or skewing the clock.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
    DateOnly Today => DateOnly.FromDateTime(UtcNow);
}

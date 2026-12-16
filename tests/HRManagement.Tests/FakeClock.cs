using HRManagement.Application.Interfaces;

namespace HRManagement.Tests;

/// <summary>
/// A real class rather than a Moq stub: IClock.Today is a default interface member, which Moq
/// cannot intercept reliably, so tests that pin a date need a concrete implementation.
/// </summary>
public class FakeClock : IClock
{
    public FakeClock(DateTime utcNow) => UtcNow = utcNow;

    public DateTime UtcNow { get; set; }

    public static FakeClock On(int year, int month, int day, int hour = 9, int minute = 0) =>
        new(new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc));
}

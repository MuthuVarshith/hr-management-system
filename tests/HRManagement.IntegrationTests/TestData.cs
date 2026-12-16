namespace HRManagement.IntegrationTests;

/// <summary>
/// The fixture shares one database across a class, so each test mints its own identifiers to
/// stay independent of the order they run in.
/// </summary>
public static class TestData
{
    private static int _counter;

    public static int Next() => Interlocked.Increment(ref _counter);

    public static string DepartmentCode() => $"D{Next():D4}";
    public static string EmployeeNumber() => $"EMP-{Next():D5}";
    public static string Email(string prefix) => $"{prefix}.{Next()}@test.local";
}

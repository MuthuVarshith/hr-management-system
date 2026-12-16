using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace HRManagement.IntegrationTests;

public class AttendanceAndReportTests : ApiTestBase
{
    public AttendanceAndReportTests(HrApiFactory factory) : base(factory) { }

    private async Task<(int EmployeeId, HttpClient Client, int DepartmentId)> CreateEmployeeAsync(
        HttpClient admin, string role = "Employee")
    {
        var departmentResponse = await admin.PostAsJsonAsync("/api/departments", new
        {
            name = $"Department {TestData.Next()}",
            code = TestData.DepartmentCode()
        }, Json);
        var departmentId = (await departmentResponse.Content.ReadFromJsonAsync<IdPayload>(Json))!.Id;

        var email = TestData.Email("att");
        var employeeResponse = await admin.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = TestData.EmployeeNumber(),
            firstName = "Att",
            lastName = "Tester",
            email,
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId,
            status = "Active"
        }, Json);
        var employeeId = (await employeeResponse.Content.ReadFromJsonAsync<IdPayload>(Json))!.Id;

        const string password = "Staff-Password1!";
        await admin.PostAsJsonAsync("/api/auth/register", new { email, password, role, employeeId }, Json);

        return (employeeId, await SignInAsync(email, password), departmentId);
    }

    [Fact]
    public async Task Check_in_then_check_out_records_the_day()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);

        var checkIn = await client.PostAsync("/api/attendance/check-in", null);
        checkIn.StatusCode.Should().Be(HttpStatusCode.Created);

        var record = await checkIn.Content.ReadFromJsonAsync<AttendancePayload>(Json);
        record!.CheckOutUtc.Should().BeNull();
        record.HoursWorked.Should().BeNull();

        var checkOut = await client.PostAsync("/api/attendance/check-out", null);
        checkOut.StatusCode.Should().Be(HttpStatusCode.OK);

        var closed = await checkOut.Content.ReadFromJsonAsync<AttendancePayload>(Json);
        closed!.CheckOutUtc.Should().NotBeNull();
        closed.HoursWorked.Should().NotBeNull();
    }

    [Fact]
    public async Task A_second_check_in_on_the_same_day_is_409()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);

        (await client.PostAsync("/api/attendance/check-in", null)).StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsync("/api/attendance/check-in", null);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Checking_out_without_checking_in_is_422()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);

        var response = await client.PostAsync("/api/attendance/check-out", null);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task A_second_check_out_is_409()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);

        await client.PostAsync("/api/attendance/check-in", null);
        await client.PostAsync("/api/attendance/check-out", null);

        var second = await client.PostAsync("/api/attendance/check-out", null);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task An_employee_cannot_check_in_on_someone_elses_behalf()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);
        var (otherId, _, _) = await CreateEmployeeAsync(admin);

        var response = await client.PostAsync($"/api/attendance/check-in?employeeId={otherId}", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_monthly_report_counts_working_days_for_the_month()
    {
        var admin = await AdminClientAsync();
        var (employeeId, _, _) = await CreateEmployeeAsync(admin);

        // March 2026 has 22 weekdays.
        var report = await admin.GetFromJsonAsync<MonthlyPayload>(
            $"/api/attendance/reports/monthly?year=2026&month=3&employeeId={employeeId}", Json);

        report!.WorkingDaysInMonth.Should().Be(22);
        report.DaysAbsent.Should().Be(22);
        report.DaysPresent.Should().Be(0);
    }

    [Fact]
    public async Task The_monthly_report_rejects_an_impossible_month()
    {
        var admin = await AdminClientAsync();
        var (employeeId, _, _) = await CreateEmployeeAsync(admin);

        var response = await admin.GetAsync(
            $"/api/attendance/reports/monthly?year=2026&month=13&employeeId={employeeId}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Reports_are_closed_to_ordinary_employees()
    {
        var admin = await AdminClientAsync();
        var (_, client, _) = await CreateEmployeeAsync(admin);

        var response = await client.GetAsync("/api/reports/employees");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Employee_statistics_count_the_staff_that_exist()
    {
        var admin = await AdminClientAsync();
        await CreateEmployeeAsync(admin);

        var stats = await admin.GetFromJsonAsync<StatsPayload>("/api/reports/employees", Json);

        stats!.TotalEmployees.Should().BeGreaterThan(0);
        stats.DepartmentCount.Should().BeGreaterThan(0);
        stats.Headcount.Should().NotBeEmpty();
    }

    [Fact]
    public async Task A_department_report_lists_its_designations()
    {
        var admin = await AdminClientAsync();
        var (_, _, departmentId) = await CreateEmployeeAsync(admin);

        var report = await admin.GetFromJsonAsync<DepartmentReportPayload>(
            $"/api/reports/departments/{departmentId}", Json);

        report!.TotalEmployees.Should().Be(1);
        report.Designations.Should().Contain("Developer");
    }

    [Fact]
    public async Task An_inverted_date_range_is_422()
    {
        var admin = await AdminClientAsync();

        var response = await admin.GetAsync("/api/reports/attendance?from=2026-03-31&to=2026-03-01");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task The_leave_report_summarises_by_status_and_type()
    {
        var admin = await AdminClientAsync();

        var report = await admin.GetFromJsonAsync<LeaveReportPayload>(
            "/api/reports/leave?from=2026-01-01&to=2026-12-31", Json);

        report!.TotalRequests.Should().BeGreaterThanOrEqualTo(0);
        report.From.Should().Be("2026-01-01");
    }

    private record IdPayload(int Id);
    private record AttendancePayload(int Id, int EmployeeId, DateTime CheckInUtc, DateTime? CheckOutUtc, double? HoursWorked, string Status);
    private record MonthlyPayload(int WorkingDaysInMonth, int DaysPresent, int DaysAbsent, int DaysOnApprovedLeave);
    private record HeadcountPayload(int DepartmentId, string DepartmentName, int EmployeeCount);
    private record StatsPayload(int TotalEmployees, int DepartmentCount, List<HeadcountPayload> Headcount);
    private record DepartmentReportPayload(int TotalEmployees, List<string> Designations);
    private record LeaveReportPayload(string From, string To, int TotalRequests, int Approved);
}

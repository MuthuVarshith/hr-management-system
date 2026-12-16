using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace HRManagement.IntegrationTests;

public class LeaveWorkflowTests : ApiTestBase
{
    public LeaveWorkflowTests(HrApiFactory factory) : base(factory) { }

    // March 2026: the 2nd is a Monday, the 7th and 8th are the weekend.
    private const string Mon2 = "2026-03-02";
    private const string Tue3 = "2026-03-03";

    private async Task<Staff> CreateStaffAsync(HttpClient admin, string role, string firstName)
    {
        var departmentResponse = await admin.PostAsJsonAsync("/api/departments", new
        {
            name = $"Department {TestData.Next()}",
            code = TestData.DepartmentCode()
        }, Json);
        var departmentId = (await departmentResponse.Content.ReadFromJsonAsync<IdPayload>(Json))!.Id;

        var email = TestData.Email(firstName.ToLowerInvariant());

        var employeeResponse = await admin.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = TestData.EmployeeNumber(),
            firstName,
            lastName = "Tester",
            email,
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId,
            status = "Active"
        }, Json);
        employeeResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var employeeId = (await employeeResponse.Content.ReadFromJsonAsync<IdPayload>(Json))!.Id;

        const string password = "Staff-Password1!";
        var register = await admin.PostAsJsonAsync("/api/auth/register", new
        {
            email, password, role, employeeId
        }, Json);
        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var client = await SignInAsync(email, password);
        return new Staff(employeeId, email, client);
    }

    private static object Apply(string start, string end, string type = "Annual", bool halfDay = false) => new
    {
        leaveType = type,
        startDate = start,
        endDate = end,
        isHalfDay = halfDay,
        reason = "Personal"
    };

    [Fact]
    public async Task Apply_approve_and_cancel_moves_the_balance_both_ways()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Asha");
        var hr = await CreateStaffAsync(admin, "HR", "Priya");

        var before = await GetAnnualBalanceAsync(employee.Client);
        before.RemainingDays.Should().Be(18m);

        // Applying alone must not consume the balance: only an approval does.
        var applied = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        applied.StatusCode.Should().Be(HttpStatusCode.Created);

        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);
        request!.Status.Should().Be("Pending");
        request.WorkingDays.Should().Be(2m);

        (await GetAnnualBalanceAsync(employee.Client)).RemainingDays.Should().Be(18m);

        var approved = await hr.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request.Id}/decision", new { decision = "Approved", note = "Fine" }, Json);
        approved.StatusCode.Should().Be(HttpStatusCode.OK);
        (await approved.Content.ReadFromJsonAsync<LeavePayload>(Json))!.Status.Should().Be("Approved");

        (await GetAnnualBalanceAsync(employee.Client)).RemainingDays.Should().Be(16m);

        var cancelled = await employee.Client.PostAsync($"/api/leave/requests/{request.Id}/cancel", null);
        cancelled.StatusCode.Should().Be(HttpStatusCode.OK);

        // Cancelling an approved request returns the days.
        (await GetAnnualBalanceAsync(employee.Client)).RemainingDays.Should().Be(18m);
    }

    [Fact]
    public async Task An_employee_cannot_reach_the_decision_endpoint()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Ravi");

        var applied = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);

        var response = await employee.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request!.Id}/decision", new { decision = "Approved" }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Hr_cannot_approve_their_own_leave_even_though_the_role_allows_the_endpoint()
    {
        // The role check passes here; the domain rule is what stops it.
        var admin = await AdminClientAsync();
        var hr = await CreateStaffAsync(admin, "HR", "Meena");

        var applied = await hr.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        applied.StatusCode.Should().Be(HttpStatusCode.Created);
        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);

        var response = await hr.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request!.Id}/decision", new { decision = "Approved" }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("own leave request");
    }

    [Fact]
    public async Task A_second_request_covering_the_same_dates_is_409()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Nikhil");

        var first = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var overlapping = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Tue3, "2026-03-04"), Json);

        overlapping.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_request_larger_than_the_remaining_balance_is_422()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Divya");

        // 18 days entitled; 2026-03-02 to 2026-04-10 is 30 working days.
        var response = await employee.Client.PostAsJsonAsync(
            "/api/leave/requests", Apply(Mon2, "2026-04-10"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).Should().Contain("remaining");
    }

    [Fact]
    public async Task A_weekend_only_request_is_422()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Sahana");

        var response = await employee.Client.PostAsJsonAsync(
            "/api/leave/requests", Apply("2026-03-07", "2026-03-08"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).Should().Contain("no working days");
    }

    [Fact]
    public async Task A_half_day_deducts_half_a_day()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Kiran");
        var hr = await CreateStaffAsync(admin, "HR", "Latha");

        var applied = await employee.Client.PostAsJsonAsync(
            "/api/leave/requests", Apply(Mon2, Mon2, halfDay: true), Json);
        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);
        request!.WorkingDays.Should().Be(0.5m);

        await hr.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request.Id}/decision", new { decision = "Approved" }, Json);

        (await GetAnnualBalanceAsync(employee.Client)).RemainingDays.Should().Be(17.5m);
    }

    [Fact]
    public async Task Unpaid_leave_is_allowed_beyond_any_entitlement()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Imran");

        // Far longer than the 18-day annual entitlement, and there is no Unpaid balance row.
        var response = await employee.Client.PostAsJsonAsync(
            "/api/leave/requests", Apply(Mon2, "2026-04-10", type: "Unpaid"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task An_employee_cannot_read_another_employees_leave_history()
    {
        var admin = await AdminClientAsync();
        var asha = await CreateStaffAsync(admin, "Employee", "Asha2");
        var ravi = await CreateStaffAsync(admin, "Employee", "Ravi2");

        var response = await ravi.Client.GetAsync($"/api/leave/requests?employeeId={asha.EmployeeId}");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Hr_can_read_another_employees_leave_history()
    {
        var admin = await AdminClientAsync();
        var asha = await CreateStaffAsync(admin, "Employee", "Asha3");
        var hr = await CreateStaffAsync(admin, "HR", "Priya3");

        var response = await hr.Client.GetAsync($"/api/leave/requests?employeeId={asha.EmployeeId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_numeric_decision_is_accepted_as_well_as_the_name()
    {
        // The string form is what clients send; the numeric form must not silently break.
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Numeric");
        var hr = await CreateStaffAsync(admin, "HR", "NumericHr");

        var applied = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);

        var response = await hr.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request!.Id}/decision", new { decision = 2 }, Json); // 2 = Rejected

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<LeavePayload>(Json))!.Status.Should().Be("Rejected");
    }

    [Fact]
    public async Task A_meaningless_decision_value_is_rejected()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Bogus");
        var hr = await CreateStaffAsync(admin, "HR", "BogusHr");

        var applied = await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);
        var request = await applied.Content.ReadFromJsonAsync<LeavePayload>(Json);

        var response = await hr.Client.PostAsJsonAsync(
            $"/api/leave/requests/{request!.Id}/decision", new { decision = "Pending" }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Pending_requests_are_visible_to_hr()
    {
        var admin = await AdminClientAsync();
        var employee = await CreateStaffAsync(admin, "Employee", "Visible");
        var hr = await CreateStaffAsync(admin, "HR", "VisibleHr");

        await employee.Client.PostAsJsonAsync("/api/leave/requests", Apply(Mon2, Tue3), Json);

        var pending = await hr.Client.GetFromJsonAsync<List<LeavePayload>>("/api/leave/requests/pending", Json);

        pending!.Should().Contain(r => r.EmployeeId == employee.EmployeeId && r.Status == "Pending");
    }

    private static async Task<BalancePayload> GetAnnualBalanceAsync(HttpClient client)
    {
        var balances = await client.GetFromJsonAsync<List<BalancePayload>>("/api/leave/balances?year=2026", Json);
        return balances!.Single(b => b.LeaveType == "Annual");
    }

    private record Staff(int EmployeeId, string Email, HttpClient Client);
    private record IdPayload(int Id);
    private record LeavePayload(int Id, int EmployeeId, string LeaveType, decimal WorkingDays, string Status);
    private record BalancePayload(string LeaveType, int Year, decimal EntitledDays, decimal UsedDays, decimal RemainingDays);
}

using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace HRManagement.IntegrationTests;

public class EmployeeCrudTests : ApiTestBase
{
    public EmployeeCrudTests(HrApiFactory factory) : base(factory) { }

    private async Task<int> CreateDepartmentAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/departments", new
        {
            name = $"Department {TestData.Next()}",
            code = TestData.DepartmentCode()
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<DepartmentPayload>(Json);
        return body!.Id;
    }

    [Fact]
    public async Task Full_create_read_update_delete_cycle()
    {
        var client = await AdminClientAsync();
        var departmentId = await CreateDepartmentAsync(client);
        var number = TestData.EmployeeNumber();
        var email = TestData.Email("asha");

        var created = await client.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = number,
            firstName = "Asha",
            lastName = "Rao",
            email,
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId,
            status = "Active"
        }, Json);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var employee = await created.Content.ReadFromJsonAsync<EmployeePayload>(Json);
        employee!.FullName.Should().Be("Asha Rao");
        employee.Status.Should().Be("Active");

        var fetched = await client.GetFromJsonAsync<EmployeePayload>($"/api/employees/{employee.Id}", Json);
        fetched!.Email.Should().Be(email.ToLowerInvariant());

        var updated = await client.PutAsJsonAsync($"/api/employees/{employee.Id}", new
        {
            firstName = "Asha",
            lastName = "Rao",
            email,
            designation = "Senior Developer",
            departmentId,
            status = "Active"
        }, Json);

        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<EmployeePayload>(Json))!.Designation.Should().Be("Senior Developer");

        var deleted = await client.DeleteAsync($"/api/employees/{employee.Id}");
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var gone = await client.GetAsync($"/api/employees/{employee.Id}");
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Creating_an_employee_with_a_duplicate_number_is_409()
    {
        var client = await AdminClientAsync();
        var departmentId = await CreateDepartmentAsync(client);
        var number = TestData.EmployeeNumber();

        object Body(string email) => new
        {
            employeeNumber = number,
            firstName = "A",
            lastName = "B",
            email,
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId
        };

        var first = await client.PostAsJsonAsync("/api/employees", Body(TestData.Email("one")), Json);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync("/api/employees", Body(TestData.Email("two")), Json);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task An_invalid_body_is_400_before_any_business_rule_runs()
    {
        var client = await AdminClientAsync();

        var response = await client.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = "",
            firstName = "",
            lastName = "B",
            email = "not-an-email",
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId = 1
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_unknown_department_is_404()
    {
        var client = await AdminClientAsync();

        var response = await client.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = TestData.EmployeeNumber(),
            firstName = "A",
            lastName = "B",
            email = TestData.Email("ghost"),
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId = 987654
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Search_pages_the_results_and_clamps_an_oversized_page_size()
    {
        var client = await AdminClientAsync();
        var departmentId = await CreateDepartmentAsync(client);

        for (var i = 0; i < 3; i++)
        {
            await client.PostAsJsonAsync("/api/employees", new
            {
                employeeNumber = TestData.EmployeeNumber(),
                firstName = "Paged",
                lastName = $"Person{i}",
                email = TestData.Email("paged"),
                dateOfJoining = "2026-01-05",
                designation = "Developer",
                departmentId
            }, Json);
        }

        var page = await client.GetFromJsonAsync<PagedPayload>(
            $"/api/employees?departmentId={departmentId}&page=1&pageSize=2", Json);

        page!.Items.Should().HaveCount(2);
        page.TotalCount.Should().Be(3);
        page.TotalPages.Should().Be(2);
        page.HasNext.Should().BeTrue();

        // 5000 is clamped to the 100 maximum rather than honoured.
        var clamped = await client.GetFromJsonAsync<PagedPayload>(
            $"/api/employees?departmentId={departmentId}&pageSize=5000", Json);

        clamped!.PageSize.Should().Be(100);
    }

    [Fact]
    public async Task Deleting_a_department_that_still_has_staff_is_409()
    {
        var client = await AdminClientAsync();
        var departmentId = await CreateDepartmentAsync(client);

        await client.PostAsJsonAsync("/api/employees", new
        {
            employeeNumber = TestData.EmployeeNumber(),
            firstName = "Stay",
            lastName = "Put",
            email = TestData.Email("stay"),
            dateOfJoining = "2026-01-05",
            designation = "Developer",
            departmentId
        }, Json);

        var response = await client.DeleteAsync($"/api/departments/{departmentId}");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    private record DepartmentPayload(int Id, string Name, string Code, int EmployeeCount);
    private record EmployeePayload(int Id, string EmployeeNumber, string FullName, string Email, string Designation, string Status);
    private record PagedPayload(List<EmployeePayload> Items, int Page, int PageSize, int TotalCount, int TotalPages, bool HasNext);
}

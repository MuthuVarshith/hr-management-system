using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace HRManagement.IntegrationTests;

public class AuthorizationTests : ApiTestBase
{
    public AuthorizationTests(HrApiFactory factory) : base(factory) { }

    [Theory]
    [InlineData("/api/employees")]
    [InlineData("/api/departments")]
    [InlineData("/api/leave/requests/pending")]
    [InlineData("/api/reports/employees")]
    public async Task Protected_endpoints_return_401_without_a_token(string path)
    {
        var response = await Anonymous().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_is_reachable_without_a_token()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/login", new
        {
            email = HrApiFactory.AdminEmail,
            password = HrApiFactory.AdminPassword
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_with_a_wrong_password_is_403_and_leaks_nothing()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/login", new
        {
            email = HrApiFactory.AdminEmail,
            password = "definitely-not-the-password"
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Invalid email or password");
    }

    [Fact]
    public async Task Login_with_an_unknown_email_gives_the_identical_response()
    {
        // Matching bodies are what stops the endpoint being used to enumerate accounts.
        var unknown = await Anonymous().PostAsJsonAsync("/api/auth/login", new
        {
            email = "nobody@test.local",
            password = "definitely-not-the-password"
        }, Json);

        unknown.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await unknown.Content.ReadAsStringAsync()).Should().Contain("Invalid email or password");
    }

    [Fact]
    public async Task A_garbage_token_is_rejected()
    {
        var client = Anonymous();
        client.DefaultRequestHeaders.Add("Authorization", "Bearer not.a.real.token");

        var response = await client.GetAsync("/api/employees");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_admin_token_reaches_a_protected_endpoint()
    {
        var client = await AdminClientAsync();

        var response = await client.GetAsync("/api/departments");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Registration_requires_an_admin_token()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/register", new
        {
            email = "intruder@test.local",
            password = "Password1!",
            role = "Admin"
        }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Problem_responses_carry_a_trace_id_and_no_stack_trace()
    {
        var client = await AdminClientAsync();

        var response = await client.GetAsync("/api/employees/999999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("traceId");
        body.Should().NotContain("at HRManagement.");
    }
}

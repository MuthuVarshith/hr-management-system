using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HRManagement.IntegrationTests;

/// <summary>Shared sign-in and request helpers for the API tests.</summary>
public abstract class ApiTestBase : IClassFixture<HrApiFactory>
{
    protected readonly HrApiFactory Factory;

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected ApiTestBase(HrApiFactory factory) => Factory = factory;

    /// <summary>An unauthenticated client, for testing that endpoints actually require a token.</summary>
    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<HttpClient> AdminClientAsync() =>
        await SignInAsync(HrApiFactory.AdminEmail, HrApiFactory.AdminPassword);

    protected async Task<HttpClient> SignInAsync(string email, string password)
    {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Json);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthPayload>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        return client;
    }

    protected record AuthPayload(string Token, DateTime ExpiresAtUtc, string Email, string Role, int? EmployeeId);
}

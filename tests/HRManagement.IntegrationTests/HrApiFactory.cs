using System.Data.Common;
using HRManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace HRManagement.IntegrationTests;

/// <summary>
/// Hosts the real application - the same Program, middleware, authentication and controllers that
/// ship - over an in-memory SQLite database. The connection is held open for the fixture's life
/// because SQLite discards an in-memory database as soon as its last connection closes.
/// </summary>
public class HrApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-Test-Password1!";

    private DbConnection? _connection;

    /// <summary>
    /// Set as environment variables rather than through ConfigureAppConfiguration because the
    /// application reads builder.Configuration while CreateBuilder runs, which is before the
    /// factory's configuration sources are applied. These are the same Jwt__ and Seed__ variables
    /// the startup error message tells an operator to set.
    /// </summary>
    static HrApiFactory()
    {
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "integration-test-signing-key-at-least-32-chars-long");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "HRManagement");
        Environment.SetEnvironmentVariable("Jwt__Audience", "HRManagement.Clients");
        Environment.SetEnvironmentVariable("Seed__AdminEmail", AdminEmail);
        Environment.SetEnvironmentVariable("Seed__AdminPassword", AdminPassword);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not Development: this exercises the strict configuration path, where a missing signing
        // key is meant to stop the process rather than be generated.
        builder.UseEnvironment(Environments.Staging);

        builder.ConfigureServices(services =>
        {
            // Drop the provider the application registered and substitute SQLite. EF Core 9+ also keeps
            // the provider in IDbContextOptionsConfiguration, which must go too or both providers register.
            var descriptors = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<HrDbContext>)
                            || d.ServiceType == typeof(IDbContextOptionsConfiguration<HrDbContext>)
                            || d.ServiceType == typeof(DbContextOptions)
                            || d.ServiceType == typeof(HrDbContext))
                .ToList();

            foreach (var descriptor in descriptors)
            {
                services.Remove(descriptor);
            }

            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            services.AddDbContext<HrDbContext>(options => options.UseSqlite(_connection));
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        await DisposeAsync();
    }
}

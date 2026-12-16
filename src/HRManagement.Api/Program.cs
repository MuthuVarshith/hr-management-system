using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using HRManagement.Api.Middleware;
using HRManagement.Api.Security;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Infrastructure;
using HRManagement.Infrastructure.Persistence;
using HRManagement.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    // Enums are accepted and returned as names. Integer-only binding once caused a client posting
    // "status": "Approved" to get a 400 before the request reached any business rule.
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "HR Management API",
        Version = "v1",
        Description = "Employees, departments, leave, attendance and reporting."
    });

    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token from /api/auth/login. Swagger adds the Bearer prefix.",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };

    options.AddSecurityDefinition("Bearer", scheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = Array.Empty<string>() });

    var xmlPath = Path.Combine(AppContext.BaseDirectory, "HRManagement.Api.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddHrInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

// No signing key is committed to source control. In Development one is generated per run so a
// fresh clone starts with `dotnet run`; tokens stop working when the process restarts, which is
// correct for a throwaway key. Outside Development a missing key is a deployment mistake and the
// process refuses to start, rather than failing with a 500 on the first login.
if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Jwt:SigningKey is missing or shorter than 32 characters. Set it via user-secrets " +
            "(dotnet user-secrets set \"Jwt:SigningKey\" \"<32+ char value>\") or the " +
            "Jwt__SigningKey environment variable before starting the API.");
    }

    jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    Console.WriteLine("[dev] No Jwt:SigningKey configured - generated an ephemeral one for this run.");
}

builder.Services.Configure<JwtOptions>(options =>
{
    options.Issuer = jwt.Issuer;
    options.Audience = jwt.Audience;
    options.SigningKey = jwt.SigningKey;
    options.ExpiryMinutes = jwt.ExpiryMinutes;
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            // Default is five minutes, which lets an expired token keep working; tokens here are
            // short-lived, so the window is closed entirely.
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// First in the pipeline so it catches anything thrown further down, including in auth.
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await SeedAsync(app);

app.Run();

static async Task SeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();

    // Migrations are the deployment path; EnsureCreated covers the in-memory SQLite used by the
    // integration tests, where there is no migration history to apply.
    if (db.Database.IsRelational() && db.Database.GetPendingMigrations().Any())
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }

    if (await db.Users.AnyAsync())
    {
        return;
    }

    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

    var adminEmail = config["Seed:AdminEmail"];
    var adminPassword = config["Seed:AdminPassword"];

    // No seed password is committed either. In Development one is generated and printed once,
    // so a fresh clone has a usable admin without a credential living in the repository.
    if (string.IsNullOrWhiteSpace(adminPassword) && app.Environment.IsDevelopment())
    {
        adminEmail = string.IsNullOrWhiteSpace(adminEmail) ? "admin@hrmanagement.local" : adminEmail;
        adminPassword = $"Dev-{Convert.ToBase64String(RandomNumberGenerator.GetBytes(12))}!";
        Console.WriteLine($"[dev] Seeded admin: {adminEmail} / {adminPassword}");
        Console.WriteLine("[dev] Generated for this run only. Set Seed:AdminPassword in user-secrets to keep one.");
    }

    if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
    {
        return;
    }

    db.Users.Add(new User
    {
        Email = adminEmail.ToLowerInvariant(),
        PasswordHash = hasher.Hash(adminPassword),
        Role = UserRole.Admin
    });

    await db.SaveChangesAsync();
}

/// <summary>Exposed so WebApplicationFactory can host this exact application in tests.</summary>
public partial class Program { }

using FluentAssertions;
using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Application.Services;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;
using Moq;

namespace HRManagement.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IEmployeeRepository> _employees = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    public AuthServiceTests()
    {
        _hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hashed");
        _tokens.Setup(t => t.CreateToken(It.IsAny<User>()))
            .Returns(("token", DateTime.UtcNow.AddHours(1)));
    }

    private AuthService CreateService() =>
        new(_users.Object, _employees.Object, _hasher.Object, _tokens.Object, _uow.Object);

    [Fact]
    public async Task Register_rejects_an_email_that_is_already_registered()
    {
        _users.Setup(r => r.EmailExistsAsync("a@b.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "A@B.com", Password = "Password1!", Role = UserRole.Admin
        });

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Register_requires_an_employee_link_for_a_non_admin_role()
    {
        var act = () => CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "hr@b.com", Password = "Password1!", Role = UserRole.HR, EmployeeId = null
        });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*EmployeeId is required*");
    }

    [Fact]
    public async Task Register_allows_an_admin_with_no_employee_record()
    {
        var result = await CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "admin@b.com", Password = "Password1!", Role = UserRole.Admin
        });

        result.Role.Should().Be(UserRole.Admin);
        result.EmployeeId.Should().BeNull();
    }

    [Fact]
    public async Task Register_refuses_a_login_for_an_employee_who_has_left()
    {
        _employees.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Employee { Id = 5, Status = EmployeeStatus.Resigned });

        var act = () => CreateService().RegisterAsync(new RegisterRequest
        {
            Email = "x@b.com", Password = "Password1!", Role = UserRole.Employee, EmployeeId = 5
        });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*has left*");
    }

    [Fact]
    public async Task Login_returns_the_same_error_for_an_unknown_email_as_for_a_wrong_password()
    {
        _users.Setup(r => r.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var act = () => CreateService().LoginAsync(new LoginRequest { Email = "nobody@b.com", Password = "whatever" });

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("Invalid email or password.");
    }

    [Fact]
    public async Task Login_still_verifies_a_hash_when_the_user_does_not_exist()
    {
        // Skipping the hash would make a missing account measurably faster to probe.
        _users.Setup(r => r.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        try
        {
            await CreateService().LoginAsync(new LoginRequest { Email = "nobody@b.com", Password = "whatever" });
        }
        catch (ForbiddenException)
        {
            // expected
        }

        _hasher.Verify(h => h.Verify("whatever", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Login_rejects_a_wrong_password_with_the_same_message()
    {
        _users.Setup(r => r.GetByEmailAsync("a@b.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 1, Email = "a@b.com", PasswordHash = "stored", Role = UserRole.Employee });
        _hasher.Setup(h => h.Verify("wrong", "stored")).Returns(false);

        var act = () => CreateService().LoginAsync(new LoginRequest { Email = "a@b.com", Password = "wrong" });

        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("Invalid email or password.");
    }

    [Fact]
    public async Task Login_issues_a_token_for_valid_credentials()
    {
        _users.Setup(r => r.GetByEmailAsync("a@b.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = 1, Email = "a@b.com", PasswordHash = "stored", Role = UserRole.HR, EmployeeId = 9 });
        _hasher.Setup(h => h.Verify("right", "stored")).Returns(true);

        var result = await CreateService().LoginAsync(new LoginRequest { Email = "a@b.com", Password = "right" });

        result.Token.Should().Be("token");
        result.Role.Should().Be(UserRole.HR);
        result.EmployeeId.Should().Be(9);
    }
}

using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Entities;
using HRManagement.Domain.Enums;
using HRManagement.Domain.Exceptions;

namespace HRManagement.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IEmployeeRepository _employees;
    private readonly IPasswordHasher _hasher;
    private readonly ITokenService _tokens;
    private readonly IUnitOfWork _uow;

    public AuthService(
        IUserRepository users,
        IEmployeeRepository employees,
        IPasswordHasher hasher,
        ITokenService tokens,
        IUnitOfWork uow)
    {
        _users = users;
        _employees = employees;
        _hasher = hasher;
        _tokens = tokens;
        _uow = uow;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _users.EmailExistsAsync(email, ct))
        {
            throw new ConflictException("An account with that email already exists.");
        }

        // Every role except Admin acts on behalf of a person, so the link is mandatory there:
        // an HR or Employee login with no personnel record cannot apply for or approve leave.
        if (request.Role != UserRole.Admin)
        {
            if (request.EmployeeId is null)
            {
                throw new BusinessRuleException($"An EmployeeId is required for the {request.Role} role.");
            }

            var employee = await _employees.GetByIdAsync(request.EmployeeId.Value, ct)
                ?? throw NotFoundException.For("Employee", request.EmployeeId.Value);

            if (!employee.IsEmployed)
            {
                throw new BusinessRuleException("Cannot create a login for an employee who has left.");
            }
        }

        var user = new User
        {
            Email = email,
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            EmployeeId = request.EmployeeId
        };

        await _users.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);

        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailAsync(email, ct);

        // An unknown email and a wrong password return the same error, and the hash is verified
        // against a dummy when the user is missing so the timing does not reveal which it was.
        if (user is null)
        {
            _hasher.Verify(request.Password, DummyHash);
            throw new ForbiddenException("Invalid email or password.");
        }

        if (!_hasher.Verify(request.Password, user.PasswordHash))
        {
            throw new ForbiddenException("Invalid email or password.");
        }

        return BuildResponse(user);
    }

    /// <summary>A real BCrypt hash of a value nobody holds, used only to equalise login timing.</summary>
    private const string DummyHash = "$2a$12$C6UzMDM.H6dfI/f/IKcEe.5Dpr6SxJKaQ1Ff.hJBHkqM7eYmQMH3C";

    private AuthResponse BuildResponse(User user)
    {
        var (token, expires) = _tokens.CreateToken(user);

        return new AuthResponse
        {
            Token = token,
            ExpiresAtUtc = expires,
            Email = user.Email,
            Role = user.Role,
            EmployeeId = user.EmployeeId
        };
    }
}

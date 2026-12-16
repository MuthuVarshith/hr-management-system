using System.Security.Claims;
using HRManagement.Application.Interfaces;
using HRManagement.Domain.Enums;
using HRManagement.Infrastructure.Security;

namespace HRManagement.Api.Security;

/// <summary>Reads the acting caller from the validated JWT on the current request.</summary>
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public int? UserId => ParseInt(Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value);

    public int? EmployeeId => ParseInt(Principal?.FindFirst(JwtTokenService.EmployeeIdClaim)?.Value);

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Principal?.FindFirst(ClaimTypes.Role)?.Value, out var role) ? role : null;

    public bool IsInRole(UserRole role) => Role == role;

    private static int? ParseInt(string? value) => int.TryParse(value, out var parsed) ? parsed : null;
}

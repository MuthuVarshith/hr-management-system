using HRManagement.Domain.Entities;

namespace HRManagement.Application.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) CreateToken(User user);
}

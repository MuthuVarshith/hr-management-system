using HRManagement.Application.Interfaces;

namespace HRManagement.Infrastructure.Security;

public class PasswordHasher : IPasswordHasher
{
    /// <summary>
    /// 12 rounds: slow enough to make offline cracking expensive, fast enough that a login stays
    /// well under a second on modest hardware.
    /// </summary>
    private const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string hash)
    {
        // A malformed stored hash must read as "wrong password", not crash the login endpoint.
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}

namespace HRManagement.Domain.Exceptions;

/// <summary>Raised when the caller is authenticated but not allowed to act on this resource.</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}

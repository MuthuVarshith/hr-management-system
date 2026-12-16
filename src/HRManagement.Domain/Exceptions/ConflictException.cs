namespace HRManagement.Domain.Exceptions;

/// <summary>Raised when a request collides with existing state, e.g. a duplicate key.</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}

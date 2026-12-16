namespace HRManagement.Domain.Exceptions;

/// <summary>Raised when a request is well-formed but breaks a domain rule.</summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}

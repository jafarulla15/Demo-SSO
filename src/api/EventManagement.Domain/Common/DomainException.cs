namespace EventManagement.Domain.Common;

/// <summary>Thrown when a business invariant would be violated. Mapped to HTTP 422 by the API.</summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }

    public DomainException() { }

    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}

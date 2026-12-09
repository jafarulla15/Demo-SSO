namespace EventManagement.Application.Common.Exceptions;

/// <summary>A grid/search request referenced an unknown column or operator. Mapped to HTTP 400 by the API.</summary>
public sealed class InvalidQueryException : Exception
{
    public InvalidQueryException(string message) : base(message) { }

    public InvalidQueryException() { }

    public InvalidQueryException(string message, Exception innerException) : base(message, innerException) { }
}

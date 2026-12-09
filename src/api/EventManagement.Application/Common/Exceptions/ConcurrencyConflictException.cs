namespace EventManagement.Application.Common.Exceptions;

/// <summary>The record was changed by someone else since it was read. Mapped to HTTP 409 by the API.</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The record was modified by another user. Reload it and try again.") { }

    public ConcurrencyConflictException(string message) : base(message) { }

    public ConcurrencyConflictException(string message, Exception innerException) : base(message, innerException) { }
}

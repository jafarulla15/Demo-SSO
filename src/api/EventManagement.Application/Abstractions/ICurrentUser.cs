namespace EventManagement.Application.Abstractions;

/// <summary>The authenticated caller, resolved from the validated access token.</summary>
public interface ICurrentUser
{
    /// <summary>The OIDC <c>sub</c> claim. Null for unauthenticated/background work.</summary>
    string? UserId { get; }

    /// <summary>A human-readable identifier (email / preferred_username) for audit columns.</summary>
    string UserName { get; }
}

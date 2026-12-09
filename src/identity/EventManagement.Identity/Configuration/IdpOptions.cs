namespace EventManagement.Identity.Configuration;

/// <summary>Bound from the <c>Idp</c> configuration section.</summary>
public sealed class IdpOptions
{
    public const string SectionName = "Idp";

    /// <summary>Roles granted to every newly registered user. Empty in production (read-only by default).</summary>
    public IReadOnlyList<string> DefaultRoles { get; init; } = [];

    /// <summary>Users registering with one of these emails receive the Admin role. No passwords in config.</summary>
    public IReadOnlyList<string> BootstrapAdminEmails { get; init; } = [];

    /// <summary>Origins of SPAs allowed to call the token/userinfo endpoints from the browser.</summary>
    public IReadOnlyList<string> CorsOrigins { get; init; } = [];

    public bool MigrateOnStartup { get; init; }

    public int AccessTokenLifetimeMinutes { get; init; } = 15;
    public int RefreshTokenLifetimeHours { get; init; } = 8;

    /// <summary>PFX used to sign tokens. Required outside Development.</summary>
    public CertificateOptions? SigningCertificate { get; init; }

    /// <summary>PFX used to encrypt tokens (identity/refresh tokens, codes). Required outside Development.</summary>
    public CertificateOptions? EncryptionCertificate { get; init; }

    public IReadOnlyList<ApiScopeOptions> ApiScopes { get; init; } = [];

    public IReadOnlyList<ClientOptions> Clients { get; init; } = [];
}

public sealed class CertificateOptions
{
    public string Path { get; init; } = string.Empty;

    /// <summary>Supply via a secret store / environment variable, never appsettings.json.</summary>
    public string? Password { get; init; }
}

/// <summary>An OAuth scope that grants access to one or more API resources (audiences).</summary>
public sealed class ApiScopeOptions
{
    public string Name { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public IReadOnlyList<string> Resources { get; init; } = [];
}

/// <summary>A public (browser) client using Authorization Code + PKCE.</summary>
public sealed class ClientOptions
{
    public string ClientId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public IReadOnlyList<string> RedirectUris { get; init; } = [];
    public IReadOnlyList<string> PostLogoutRedirectUris { get; init; } = [];

    /// <summary>API scopes (from <see cref="IdpOptions.ApiScopes"/>) this client may request.</summary>
    public IReadOnlyList<string> ApiScopes { get; init; } = [];
}

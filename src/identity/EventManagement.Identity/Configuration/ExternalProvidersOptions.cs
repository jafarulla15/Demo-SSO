namespace EventManagement.Identity.Configuration;

/// <summary>
/// External identity providers, bound from the <c>Authentication</c> section
/// (<c>Authentication:Google:ClientId</c>, <c>Authentication:Microsoft:ClientSecret</c>, ...).
/// A provider is enabled only when both ClientId and ClientSecret are set. Secrets come from user-secrets / vault.
/// </summary>
public sealed class ExternalProvidersOptions
{
    public const string SectionName = "Authentication";

    public ExternalProviderOptions Google { get; init; } = new() { TrustEmail = true };

    public ExternalProviderOptions Microsoft { get; init; } = new();

    /// <summary>Origins the login page may redirect a form POST to (needed by the CSP form-action directive).</summary>
    public IEnumerable<string> EnabledOrigins()
    {
        if (Google.IsConfigured)
        {
            yield return "https://accounts.google.com";
        }

        if (Microsoft.IsConfigured)
        {
            yield return "https://login.microsoftonline.com";
            yield return "https://login.live.com";
        }
    }
}

public sealed class ExternalProviderOptions
{
    public string? ClientId { get; init; }

    /// <summary>Never in appsettings.json: use <c>dotnet user-secrets</c> or a vault.</summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// Treat the email returned by this provider as verified. Controls (a) whether new accounts start confirmed and
    /// (b) whether the login may be linked to an existing local account with the same email.
    /// Google: true (only verified emails are accepted, see <c>email_verified</c>).
    /// Microsoft: false by default, because work/school tenants can assert unverified emails ("nOAuth").
    /// Enable only with <see cref="TenantId"/> = <c>consumers</c> or a single trusted tenant.
    /// </summary>
    public bool TrustEmail { get; init; }

    /// <summary>Microsoft only: <c>common</c> (default), <c>consumers</c>, <c>organizations</c> or a tenant GUID.</summary>
    public string TenantId { get; init; } = "common";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

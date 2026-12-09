using System.ComponentModel.DataAnnotations;

namespace EventManagement.Api.Security;

/// <summary>Bound from the <c>Auth</c> configuration section. Validated at startup.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Base URL of the Identity Provider (token issuer), e.g. https://localhost:5001/.</summary>
    [Required, Url]
    public string Authority { get; init; } = string.Empty;

    /// <summary>Expected <c>aud</c> claim, i.e. the resource name registered in the IdP.</summary>
    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>The OAuth scope a client must have been granted to call this API.</summary>
    [Required]
    public string RequiredScope { get; init; } = string.Empty;

    /// <summary>Must stay <c>true</c> outside local development.</summary>
    public bool RequireHttpsMetadata { get; init; } = true;
}

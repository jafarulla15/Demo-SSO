using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace EventManagement.Api.Security;

internal static class AuthenticationExtensions
{
    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()
                   ?? throw new InvalidOperationException("The 'Auth' configuration section is missing.");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Signing keys are discovered from {Authority}/.well-known/openid-configuration and rotated automatically.
                options.Authority = auth.Authority;
                options.Audience = auth.Audience;
                options.RequireHttpsMetadata = auth.RequireHttpsMetadata;
                options.MapInboundClaims = false; // keep JWT claim names ("sub", "role") as issued
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    // Only accept access tokens (RFC 9068), never ID tokens sent as bearer tokens.
                    ValidTypes = ["at+jwt"],
                };
            });

        services.AddAuthorizationBuilder()
            // Deny by default: every endpoint requires an authenticated caller unless marked [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.EventsRead, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx.User, auth.RequiredScope)))
            .AddPolicy(Policies.EventsWrite, p => p
                .RequireAuthenticatedUser()
                .RequireAssertion(ctx => HasScope(ctx.User, auth.RequiredScope))
                .RequireRole(Roles.Admin, Roles.EventManager));

        return services;
    }

    /// <summary>The <c>scope</c> claim may be a single space-delimited string or repeated claims.</summary>
    private static bool HasScope(System.Security.Claims.ClaimsPrincipal user, string scope)
        => user.FindAll("scope")
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope, StringComparer.Ordinal);
}

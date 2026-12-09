using EventManagement.Identity.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace EventManagement.Identity.Configuration;

/// <summary>
/// Idempotently synchronises roles, API scopes and OIDC clients from configuration on startup.
/// Configuration is the source of truth: re-deploying with changed redirect URIs updates the client.
/// </summary>
internal sealed partial class IdentitySeeder(
    IServiceProvider services,
    IOptions<IdpOptions> options,
    ILogger<IdentitySeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var idp = options.Value;

        // Schema migration (Development) runs in Program.cs BEFORE the host starts, because other hosted
        // services (Data Protection key ring) read the database as soon as they start.
        await SeedRolesAsync(sp.GetRequiredService<RoleManager<IdentityRole>>());
        await SeedScopesAsync(sp.GetRequiredService<IOpenIddictScopeManager>(), idp, cancellationToken);
        await SeedClientsAsync(sp.GetRequiredService<IOpenIddictApplicationManager>(), idp, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }
    }

    private async Task SeedScopesAsync(IOpenIddictScopeManager manager, IdpOptions idp, CancellationToken ct)
    {
        foreach (var apiScope in idp.ApiScopes)
        {
            var descriptor = new OpenIddictScopeDescriptor { Name = apiScope.Name, DisplayName = apiScope.DisplayName };
            foreach (var resource in apiScope.Resources)
            {
                descriptor.Resources.Add(resource);
            }

            var existing = await manager.FindByNameAsync(apiScope.Name, ct);
            if (existing is null)
            {
                await manager.CreateAsync(descriptor, ct);
            }
            else
            {
                await manager.UpdateAsync(existing, descriptor, ct);
            }

            LogSynced(logger, "scope", apiScope.Name);
        }
    }

    private async Task SeedClientsAsync(IOpenIddictApplicationManager manager, IdpOptions idp, CancellationToken ct)
    {
        foreach (var client in idp.Clients)
        {
            var descriptor = new OpenIddictApplicationDescriptor
            {
                ClientId = client.ClientId,
                DisplayName = client.DisplayName,
                // Browser apps cannot keep a secret: public client + mandatory PKCE.
                ClientType = ClientTypes.Public,
                // First-party app: no consent screen.
                ConsentType = ConsentTypes.Implicit,
                Permissions =
                {
                    Permissions.Endpoints.Authorization,
                    Permissions.Endpoints.Token,
                    Permissions.Endpoints.EndSession,
                    Permissions.GrantTypes.AuthorizationCode,
                    Permissions.GrantTypes.RefreshToken,
                    Permissions.ResponseTypes.Code,
                    Permissions.Scopes.Email,
                    Permissions.Scopes.Profile,
                    Permissions.Scopes.Roles,
                },
                Requirements = { Requirements.Features.ProofKeyForCodeExchange },
            };

            foreach (var apiScope in client.ApiScopes)
            {
                descriptor.Permissions.Add(Permissions.Prefixes.Scope + apiScope);
            }

            foreach (var uri in client.RedirectUris)
            {
                descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
            }

            foreach (var uri in client.PostLogoutRedirectUris)
            {
                descriptor.PostLogoutRedirectUris.Add(new Uri(uri, UriKind.Absolute));
            }

            var existing = await manager.FindByClientIdAsync(client.ClientId, ct);
            if (existing is null)
            {
                await manager.CreateAsync(descriptor, ct);
            }
            else
            {
                await manager.UpdateAsync(existing, descriptor, ct);
            }

            LogSynced(logger, "client", client.ClientId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Synchronised OpenIddict {Kind} '{Name}' from configuration")]
    private static partial void LogSynced(ILogger logger, string kind, string name);
}

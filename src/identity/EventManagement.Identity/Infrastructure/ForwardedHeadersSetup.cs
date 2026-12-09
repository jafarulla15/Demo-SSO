using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace EventManagement.Identity.Infrastructure;

/// <summary>
/// Builds forwarded-header options from configuration (<c>ForwardedHeaders:KnownProxies</c>, <c>:KnownNetworks</c>).
/// Only listed proxies are trusted. Kept per-service (no shared project) because each service deploys independently.
/// </summary>
internal static class ForwardedHeadersSetup
{
    public static ForwardedHeadersOptions Build(IConfiguration configuration)
    {
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
        };

        foreach (var proxy in configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
        {
            options.KnownProxies.Add(IPAddress.Parse(proxy));
        }

        foreach (var network in configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }

        return options;
    }
}

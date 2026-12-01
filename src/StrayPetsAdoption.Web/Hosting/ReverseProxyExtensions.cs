using Microsoft.AspNetCore.HttpOverrides;

namespace StrayPetsAdoption.Web.Hosting;

public static class ReverseProxyExtensions
{
    /// <summary>
    /// Recovers the visitor's address and https scheme behind a proxy or tunnel. The host header is never taken from
    /// a forwarded header.
    /// </summary>
    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        var proxy = configuration.GetSection(ReverseProxyOptions.SectionName).Get<ReverseProxyOptions>() ?? new();
        if (proxy.ForwardLimit < 1)
        {
            throw new InvalidOperationException("ReverseProxy:ForwardLimit must be at least 1.");
        }

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = proxy.ForwardLimit;

            if (proxy.TrustAllProxies)
            {
                // Empty lists mean every sender is trusted.
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
                return;
            }

            foreach (var network in proxy.KnownNetworks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.TryParse(network, out var parsed)
                    ? parsed
                    : throw new InvalidOperationException($"ReverseProxy:KnownNetworks contains '{network}', which is not a network."));
            }
        });
    }
}

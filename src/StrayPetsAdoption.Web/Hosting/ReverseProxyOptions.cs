namespace StrayPetsAdoption.Web.Hosting;

/// <summary>Bound from "ReverseProxy". By default only proxies on this machine are trusted.</summary>
public class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>Trust whichever proxy connects. Safe only when the app cannot be reached except through the platform's proxy.</summary>
    public bool TrustAllProxies { get; set; }

    /// <summary>Extra trusted proxy networks in CIDR form, such as 10.0.0.0/8.</summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>How many proxies in front of the app append to the forwarded headers.</summary>
    public int ForwardLimit { get; set; } = 1;
}

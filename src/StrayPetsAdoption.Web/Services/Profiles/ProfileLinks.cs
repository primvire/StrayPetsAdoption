namespace StrayPetsAdoption.Web.Services.Profiles;

public static class ProfileLimits
{
    public const int Bio = 1000;
    public const int City = 100;
    public const int ServiceArea = 200;
    public const int Url = 300;
}

/// <summary>Which links a profile may show, and how they are checked.</summary>
public static class ProfileLinks
{
    public static readonly string[] Facebook = ["facebook.com", "fb.com"];
    public static readonly string[] Instagram = ["instagram.com"];
    public static readonly string[] TikTok = ["tiktok.com"];

    /// <summary>
    /// Returns the normalized address of an <c>https://</c> link, or null if it is not one. With hosts given, the
    /// link must be on one of them or their subdomains. Sign-in details in the address are refused, because
    /// <c>https://facebook.com@example.net</c> would open example.net.
    /// </summary>
    public static string? Normalize(string? value, params string[] allowedHosts)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)
            || text.Length > ProfileLimits.Url
            || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || uri.HostNameType != UriHostNameType.Dns
            || !uri.Host.Contains('.'))
        {
            return null;
        }

        var host = uri.IdnHost.ToLowerInvariant();
        if (allowedHosts.Length > 0 && !allowedHosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal)))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }
}

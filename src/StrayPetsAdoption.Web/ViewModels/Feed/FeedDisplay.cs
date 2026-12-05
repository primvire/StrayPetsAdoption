using Microsoft.AspNetCore.Html;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.ViewModels.Feed;

/// <summary>Wording for the community feed: post times, avatars and icons.</summary>
public static class FeedDisplay
{
    /// <summary>A short post time like Facebook's: "Just now", "5 min", "3 h", "Yesterday", "4 d", then the date.</summary>
    public static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var age = now - at;
        return age.TotalMinutes switch
        {
            < 1 => "Just now",
            < 60 => $"{(int)age.TotalMinutes} min",
            < 60 * 24 => $"{(int)age.TotalHours} h",
            < 60 * 48 => "Yesterday",
            < 60 * 24 * 7 => $"{(int)age.TotalDays} d",
            _ => at.Year == now.Year ? at.ToString("MMM d") : at.ToString("MMM d, yyyy"),
        };
    }

    /// <summary>Up to two initials for an avatar without a photo: "Juan Dela Cruz" is "JC".</summary>
    public static string Initials(string? name)
    {
        var words = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var letters = words.Take(1).Concat(words.Skip(1).TakeLast(1))
            .Select(w => char.IsLetterOrDigit(w[0]) ? char.ToUpperInvariant(w[0]).ToString() : string.Empty);
        var text = string.Concat(letters);
        return text.Length > 0 ? text : "?";
    }

    /// <summary>The avatar's photo, or null for initials.</summary>
    public static string? AvatarUrl(ApplicationUser? user) => user?.Profile?.AvatarUrl;

    /// <summary>
    /// An inline icon, decorative unless given a label. The shapes are constants of this class, never user text.
    /// </summary>
    public static IHtmlContent Icon(string name, string? label = null, string cssClass = "icon")
    {
        var body = Shapes.TryGetValue(name, out var shape) ? shape : string.Empty;
        var a11y = label is null ? "aria-hidden=\"true\" focusable=\"false\"" : $"role=\"img\" aria-label=\"{System.Net.WebUtility.HtmlEncode(label)}\"";
        return new HtmlString(
            $"<svg class=\"{cssClass}\" viewBox=\"0 0 24 24\" width=\"20\" height=\"20\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" {a11y}>{body}</svg>");
    }

    private static readonly Dictionary<string, string> Shapes = new()
    {
        ["home"] = "<path d=\"M3 10.5 12 3l9 7.5\"/><path d=\"M5 9.5V21h14V9.5\"/><path d=\"M10 21v-6h4v6\"/>",
        ["search"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"m20 20-3.5-3.5\"/>",
        ["paw"] = "<g fill=\"currentColor\" stroke=\"none\"><circle cx=\"5.5\" cy=\"10\" r=\"2.2\"/><circle cx=\"9.5\" cy=\"5.5\" r=\"2.2\"/><circle cx=\"14.5\" cy=\"5.5\" r=\"2.2\"/><circle cx=\"18.5\" cy=\"10\" r=\"2.2\"/><path d=\"M12 11.5c-3 0-6.2 4-6.2 6.6 0 1.6 1.2 2.6 2.8 2.6 1.3 0 2.1-.7 3.4-.7s2.1.7 3.4.7c1.6 0 2.8-1 2.8-2.6 0-2.6-3.2-6.6-6.2-6.6z\"/></g>",
        ["heart"] = "<path d=\"M12 20s-7.5-4.6-9.3-9.4A5 5 0 0 1 12 6.6a5 5 0 0 1 9.3 4C19.5 15.4 12 20 12 20z\"/>",
        ["message"] = "<path d=\"M21 11.5a8.5 8.5 0 0 1-12.3 7.6L3 20.5l1.4-5.2A8.5 8.5 0 1 1 21 11.5z\"/>",
        ["share"] = "<path d=\"M4 13v6a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-6\"/><path d=\"M12 3v12\"/><path d=\"m7 8 5-5 5 5\"/>",
        ["book"] = "<path d=\"M3 5h6a3 3 0 0 1 3 3v12a2 2 0 0 0-2-2H3z\"/><path d=\"M21 5h-6a3 3 0 0 0-3 3v12a2 2 0 0 1 2-2h7z\"/>",
        ["plus"] = "<path d=\"M12 5v14M5 12h14\"/>",
        ["menu"] = "<path d=\"M4 6h16M4 12h16M4 18h16\"/>",
        ["pin"] = "<path d=\"M12 21s-7-6.2-7-11a7 7 0 0 1 14 0c0 4.8-7 11-7 11z\"/><circle cx=\"12\" cy=\"10\" r=\"2.5\"/>",
        ["alert"] = "<path d=\"M10.3 3.9 2.4 17.5A2 2 0 0 0 4.1 20.5h15.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z\"/><path d=\"M12 9v4M12 17h.01\"/>",
        ["grid"] = "<rect x=\"3.5\" y=\"3.5\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"13.5\" y=\"3.5\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"3.5\" y=\"13.5\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"13.5\" y=\"13.5\" width=\"7\" height=\"7\" rx=\"1.5\"/>",
        ["camera"] = "<rect x=\"3\" y=\"6.5\" width=\"18\" height=\"13.5\" rx=\"2\"/><circle cx=\"12\" cy=\"13\" r=\"3.5\"/><path d=\"m8.5 6.5 1.5-2.5h4l1.5 2.5\"/>",
        ["clipboard"] = "<rect x=\"5\" y=\"4\" width=\"14\" height=\"17\" rx=\"2\"/><path d=\"M9 3h6v3H9z\"/><path d=\"M9 11h6M9 15h4\"/>",
        ["shield"] = "<path d=\"M12 3 4.5 6v5.5c0 4.6 3.2 8.2 7.5 9.5 4.3-1.3 7.5-4.9 7.5-9.5V6z\"/><path d=\"m9 12 2 2 4-4\"/>",
        ["user"] = "<circle cx=\"12\" cy=\"8\" r=\"4\"/><path d=\"M4 21a8 8 0 0 1 16 0\"/>",
        ["sliders"] = "<path d=\"M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1\"/><circle cx=\"15\" cy=\"6\" r=\"2\"/><circle cx=\"9\" cy=\"12\" r=\"2\"/><circle cx=\"17\" cy=\"18\" r=\"2\"/>",
        ["cat"] = "<path d=\"M5 4.5 8.5 8h7L19 4.5V13a7 7 0 0 1-14 0z\"/><path d=\"M9.5 12.5h.01M14.5 12.5h.01M11 16h2\"/>",
        ["dog"] = "<path d=\"M7.5 5 3.5 8.5l1.8 5\"/><path d=\"m16.5 5 4 3.5-1.8 5\"/><path d=\"M7.5 5h9v9a4.5 4.5 0 0 1-9 0z\"/><path d=\"M10.3 11h.01M13.7 11h.01M11 15h2\"/>",
        ["bulb"] = "<path d=\"M9 18h6M10 21h4\"/><path d=\"M12 3a6 6 0 0 0-3.6 10.8c.7.5 1.1 1.3 1.1 2.2h5c0-.9.4-1.7 1.1-2.2A6 6 0 0 0 12 3z\"/>",
        ["logout"] = "<path d=\"M15 4h4v16h-4\"/><path d=\"m10 8-4 4 4 4\"/><path d=\"M6 12h10\"/>",
        ["chevron"] = "<path d=\"m6 9 6 6 6-6\"/>",
        ["info"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 11v5M12 8h.01\"/>",
        // Social links on profiles: simple outline marks drawn for this site, in the same style as the other icons.
        ["facebook"] = "<path d=\"M14.5 8.5H17V5h-2.5A4 4 0 0 0 10.5 9v2.5H8V15h2.5v6H14v-6h2.6l.6-3.5H14V9.5a1 1 0 0 1 1-1z\"/>",
        ["instagram"] = "<rect x=\"3.5\" y=\"3.5\" width=\"17\" height=\"17\" rx=\"5\"/><circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M17 7h.01\"/>",
        ["tiktok"] = "<path d=\"M13.5 3v11.6a3.6 3.6 0 1 1-3.6-3.6\"/><path d=\"M13.5 3c.4 2.9 2.3 4.8 5.2 5\"/>",
        ["globe"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M3 12h18\"/><path d=\"M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z\"/>",
        // Show and hide password.
        ["eye"] = "<path d=\"M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/>",
        ["eye-slash"] = "<path d=\"M10.6 5.1A9.9 9.9 0 0 1 12 5c6.4 0 10 7 10 7a17.6 17.6 0 0 1-2.9 3.9\"/><path d=\"M6.6 6.6C3.8 8.4 2 12 2 12s3.6 7 10 7a9.6 9.6 0 0 0 5.4-1.6\"/><path d=\"M9.9 9.9a3 3 0 0 0 4.2 4.2\"/><path d=\"m3 3 18 18\"/>",
        ["star"] = "<path d=\"m12 3 2.8 5.7 6.2.9-4.5 4.4 1.1 6.2L12 17.3 6.4 20.2l1.1-6.2L3 9.6l6.2-.9z\"/>",
    };
}

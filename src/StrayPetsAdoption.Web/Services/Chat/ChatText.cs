using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace StrayPetsAdoption.Web.Services.Chat;

/// <summary>
/// Turns a chat message into safe HTML: everything is encoded, line breaks are kept, and only https:// addresses
/// become links. wwwroot/js/chat.js does the same in the browser for messages that arrive while the page is open.
/// </summary>
public static partial class ChatText
{
    public const string LinkRel = "nofollow noopener noreferrer ugc";

    public static IHtmlContent ToHtml(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return HtmlString.Empty;
        }

        var html = new StringBuilder();
        var position = 0;
        foreach (Match match in HttpsLink().Matches(text))
        {
            html.Append(WebUtility.HtmlEncode(text[position..match.Index]));
            var url = TrimTrailingPunctuation(match.Value);
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0)
            {
                var encoded = WebUtility.HtmlEncode(url);
                html.Append($"<a href=\"{encoded}\" target=\"_blank\" rel=\"{LinkRel}\">{encoded}</a>");
            }
            else
            {
                html.Append(WebUtility.HtmlEncode(url));
            }

            position = match.Index + url.Length;
        }

        html.Append(WebUtility.HtmlEncode(text[position..]));
        return new HtmlString(html.ToString().Replace("\r\n", "\n").Replace("\n", "<br>"));
    }

    /// <summary>"See https://example.org." links to https://example.org, without the full stop.</summary>
    private static string TrimTrailingPunctuation(string url) => url.TrimEnd('.', ',', '!', '?', ';', ':', ')', '\'', '"');

    [GeneratedRegex(@"https://[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex HttpsLink();
}

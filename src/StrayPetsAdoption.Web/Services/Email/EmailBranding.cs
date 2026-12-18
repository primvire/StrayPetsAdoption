using System.Reflection;

namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>
/// Shared FurEver branding and inline sender avatar embedded in every outgoing HTML email template.
/// </summary>
public static class EmailBranding
{
    private const string AvatarResourceName = "StrayPetsAdoption.Web.EmailAvatar.png";

    public const string AvatarContentId = "furever-avatar@furever.local";

    public const string AvatarCidUrl = "cid:" + AvatarContentId;

    private static readonly Lazy<byte[]> AvatarBytes = new(ReadEmbeddedAvatar);

    public static byte[] LoadAvatarBytes() => AvatarBytes.Value;

    /// <summary>Wraps inner email HTML in the consistent FurEver card with the embedded paw avatar header.</summary>
    public static string WrapHtml(string innerHtml) => $"""
        <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; color: #1d1d1b; max-width: 560px; margin: 0 auto; padding: 24px; background: #ffffff; border: 1px solid #e7e2cf; border-radius: 12px;">
          <table role="presentation" cellpadding="0" cellspacing="0" style="border-collapse: collapse; margin: 0 0 18px; width: 100%; border-bottom: 1px solid #e7e2cf; padding-bottom: 14px;">
            <tr>
              <td style="width: 48px; padding: 0 12px 14px 0; vertical-align: middle;">
                <img src="{AvatarCidUrl}" width="40" height="40" alt="FurEver" style="display: block; width: 40px; height: 40px; border-radius: 50%; border: 0;" />
              </td>
              <td style="padding: 0 0 14px; vertical-align: middle;">
                <div style="font-size: 16px; font-weight: 700; color: #1256c4; line-height: 1.2;">FurEver</div>
                <div style="font-size: 12px; color: #5b5a55; line-height: 1.3;">Stray Pets Adoption</div>
              </td>
            </tr>
          </table>
          <div style="font-size: 15px; line-height: 1.55; color: #1d1d1b;">
            {innerHtml}
          </div>
        </div>
        """;

    private static byte[] ReadEmbeddedAvatar()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(AvatarResourceName)
            ?? throw new InvalidOperationException($"Embedded email avatar '{AvatarResourceName}' was not found.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

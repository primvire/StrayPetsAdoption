using System.Net.Mail;

namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Bound from "Email". SMTP keeps its own sender address, in <see cref="SmtpOptions"/>.</summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Auto, Resend, Smtp or Log; see <see cref="EmailSelection"/>.</summary>
    public string? Provider { get; set; }

    /// <summary>An address, or "Name &lt;address&gt;".</summary>
    public string? FromAddress { get; set; }

    public string? FromName { get; set; } = "Stray Pets Adoption Platform";

    /// <summary>The sender as "Name &lt;address&gt;", or null when there is no valid address.</summary>
    public string? FormatFrom()
    {
        if (!MailAddress.TryCreate(FromAddress?.Trim(), out var from))
        {
            return null;
        }

        var name = string.IsNullOrWhiteSpace(from.DisplayName) ? FromName?.Trim() : from.DisplayName;
        return string.IsNullOrEmpty(name) ? from.Address : $"{name} <{from.Address}>";
    }
}

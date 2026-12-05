namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>
/// Bound from "Resend". The API key is a secret: supply it as the RESEND_API_KEY environment variable
/// (or Resend:ApiKey in user secrets), never in appsettings.json.
/// </summary>
public class ResendOptions
{
    public const string SectionName = "Resend";

    /// <summary>The conventional environment variable Resend's own tools read.</summary>
    public const string ApiKeyVariable = "RESEND_API_KEY";

    public string? ApiKey { get; set; }

    /// <summary>An address on a domain verified in Resend, such as no-reply@example.com.</summary>
    public string? FromAddress { get; set; }

    public string FromName { get; set; } = "Stray Pets Adoption Platform";

    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    public bool IsConfigured => HasApiKey && !string.IsNullOrWhiteSpace(FromAddress);

    /// <summary>Reads the "Resend" section, taking the key from RESEND_API_KEY when the section has none.</summary>
    public static ResendOptions From(IConfiguration configuration)
    {
        var options = configuration.GetSection(SectionName).Get<ResendOptions>() ?? new ResendOptions();
        if (!options.HasApiKey)
        {
            options.ApiKey = configuration[ApiKeyVariable];
        }

        return options;
    }
}

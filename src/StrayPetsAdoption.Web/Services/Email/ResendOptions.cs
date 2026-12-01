namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Bound from "Resend". Supply the key with user-secrets or environment variables only.</summary>
public class ResendOptions
{
    public const string SectionName = "Resend";

    private string? _apiKey;

    public string? ApiKey
    {
        get => _apiKey;
        set => _apiKey = value?.Trim();
    }

    public bool HasKey => !string.IsNullOrEmpty(ApiKey);

    /// <summary>The key goes into an HTTP header, so it must be one run of printable ASCII.</summary>
    public bool HasValidKey => HasKey && ApiKey!.All(character => character is > ' ' and <= '~');
}

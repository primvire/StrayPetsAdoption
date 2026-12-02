namespace StrayPetsAdoption.Web.Services.Notifications;

/// <summary>Bound from "Site".</summary>
public class SiteOptions
{
    public const string SectionName = "Site";

    /// <summary>
    /// The address members open the site at, used for links in emails. Taken from settings, never from the
    /// request, so a forged Host header cannot put someone else's link in an email.
    /// </summary>
    public string BaseUrl { get; set; } = "http://localhost:5172";
}

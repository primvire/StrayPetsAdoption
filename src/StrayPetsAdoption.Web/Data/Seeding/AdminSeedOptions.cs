namespace StrayPetsAdoption.Web.Data.Seeding;

/// <summary>Bound from "AdminSeed". Supply values with user-secrets or environment variables only.</summary>
public class AdminSeedOptions
{
    public const string SectionName = "AdminSeed";

    public string? Email { get; set; }

    public string? Password { get; set; }

    public string FullName { get; set; } = "Platform Administrator";
}

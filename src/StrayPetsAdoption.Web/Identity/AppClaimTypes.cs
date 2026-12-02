namespace StrayPetsAdoption.Web.Identity;

public static class AppClaimTypes
{
    public const string VerifiedBadge = "verified_badge";

    /// <summary>The member's first name, shown in the navbar.</summary>
    public const string FirstName = "first_name";

    /// <summary>The first word of a full name, at most 24 characters; "My profile" when the name is blank.</summary>
    public static string FirstNameOf(string? fullName)
    {
        const int maxLength = 24;
        var first = fullName?.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return first is null ? "My profile" : first.Length <= maxLength ? first : first[..(maxLength - 1)] + "…";
    }
}

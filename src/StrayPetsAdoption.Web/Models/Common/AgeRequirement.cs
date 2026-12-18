namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>Minimum age policy for FurEver accounts (18+ years old).</summary>
public static class AgeRequirement
{
    public const int MinimumAgeYears = 18;

    public const string RequiredMessage = "Enter your date of birth.";

    public const string UnderageMessage = "You must be at least 18 years old to register an account on FurEver.";

    public const string InvalidMessage = "Enter a valid date of birth.";

    public static DateOnly LatestEligibleDateOfBirth(DateOnly today) => today.AddYears(-MinimumAgeYears);

    public static bool IsEligible(DateOnly dateOfBirth, DateOnly today, out string? error)
    {
        if (dateOfBirth > today || dateOfBirth.Year < 1900)
        {
            error = InvalidMessage;
            return false;
        }

        if (dateOfBirth > LatestEligibleDateOfBirth(today))
        {
            error = UnderageMessage;
            return false;
        }

        error = null;
        return true;
    }
}

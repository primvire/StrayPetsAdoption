namespace StrayPetsAdoption.Web.Services.HappyTails;

/// <summary>
/// Dates as members in the Philippines see them. Philippine Standard Time is UTC+8 all year (no daylight saving),
/// so a fixed offset is exact and does not depend on the server's time zone data.
/// </summary>
public static class PhilippineTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    public static DateOnly DateOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(Offset).DateTime);

    public static DateOnly Today(TimeProvider timeProvider) => DateOf(timeProvider.GetUtcNow());

    /// <summary>"3 days", "5 months", "1 year and 2 months": how long a pet has been home, for the badge.</summary>
    public static string TimeInForeverHome(DateOnly adopted, DateOnly today)
    {
        if (today <= adopted)
        {
            return "Just arrived";
        }

        var months = ((today.Year - adopted.Year) * 12) + today.Month - adopted.Month - (today.Day < adopted.Day ? 1 : 0);
        if (months < 1)
        {
            var days = today.DayNumber - adopted.DayNumber;
            return days == 1 ? "1 day" : $"{days} days";
        }

        var years = months / 12;
        var rest = months % 12;
        static string Plural(int n, string unit) => n == 1 ? $"1 {unit}" : $"{n} {unit}s";
        return years == 0 ? Plural(rest, "month")
            : rest == 0 ? Plural(years, "year")
            : $"{Plural(years, "year")} and {Plural(rest, "month")}";
    }
}

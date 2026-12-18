namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>
/// One page the server agreed to load. Whatever the request asked for, the number is at least 1 and the size
/// is between 1 and <see cref="MaxPageSize"/>, so no request can make a query read the whole table.
/// </summary>
public readonly record struct PageRequest
{
    public const int DefaultPageSize = 25;

    public const int MaxPageSize = 100;

    private PageRequest(int number, int size)
    {
        Number = number;
        Size = size;
    }

    public int Number { get; }

    public int Size { get; }

    /// <param name="number">The page asked for; missing, zero or negative means the first.</param>
    /// <param name="size">The page size asked for; missing or below 1 means <paramref name="defaultSize"/>.</param>
    /// <param name="defaultSize">This list's usual page size.</param>
    public static PageRequest Of(int? number, int? size = null, int defaultSize = DefaultPageSize)
    {
        var fallback = Math.Clamp(defaultSize, 1, MaxPageSize);
        var chosen = size is > 0 ? Math.Min(size.Value, MaxPageSize) : fallback;
        return new PageRequest(number is > 0 ? number.Value : 1, chosen);
    }
}

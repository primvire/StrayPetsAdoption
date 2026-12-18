namespace StrayPetsAdoption.Web.Services.Pets;

public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int PageNumber, int TotalPages)
{
    public static PagedResult<T> Empty { get; } = new([], 0, 1, 1);

    /// <summary>The page size the rows were loaded with; 0 when the producer did not say.</summary>
    public int PageSize { get; init; }

    /// <summary>1-based position of the first row on this page, 0 when there are none.</summary>
    public int FirstItem => Items.Count == 0 ? 0 : (PageNumber - 1) * PageSize + 1;

    /// <summary>1-based position of the last row on this page, 0 when there are none.</summary>
    public int LastItem => Items.Count == 0 ? 0 : FirstItem + Items.Count - 1;
}

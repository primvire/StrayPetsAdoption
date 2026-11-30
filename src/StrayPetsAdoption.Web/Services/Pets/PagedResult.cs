namespace StrayPetsAdoption.Web.Services.Pets;

public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int PageNumber, int TotalPages)
{
    public static PagedResult<T> Empty { get; } = new([], 0, 1, 1);
}

using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Data;

/// <summary>Global query filters. Queries see filtered data unless they opt out by name.</summary>
public static class QueryFilters
{
    /// <summary>Hides pets removed by an administrator; see <see cref="Pet.IsRemovedByAdmin"/>.</summary>
    public const string HideRemovedPets = nameof(HideRemovedPets);

    /// <summary>
    /// For administrators, and for owners and adopters who must still see their own removed listings and the
    /// applications for them. Never use it for public pages.
    /// </summary>
    public static IQueryable<T> IncludingRemovedPets<T>(this IQueryable<T> query)
        where T : class => query.IgnoreQueryFilters([HideRemovedPets]);
}

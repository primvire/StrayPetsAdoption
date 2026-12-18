namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

/// <summary>
/// The page numbers a pager shows: always the first and last, and up to <c>radius</c> either side of the
/// current page. A gap of two or more pages is a <c>null</c> (shown as an ellipsis), so the list stays short
/// however many pages there are; a gap of one page shows that page.
/// </summary>
public static class PageWindow
{
    public static IReadOnlyList<int?> For(int current, int totalPages, int radius = 2)
    {
        if (totalPages <= 1)
        {
            return [];
        }

        current = Math.Clamp(current, 1, totalPages);
        var shown = new SortedSet<int> { 1, totalPages };
        for (var page = Math.Max(1, current - radius); page <= Math.Min(totalPages, current + radius); page++)
        {
            shown.Add(page);
        }

        var pages = new List<int?>();
        int? previous = null;
        foreach (var page in shown)
        {
            // An ellipsis never stands for a single page: that page is shown instead.
            if (previous is { } last && page - last == 2)
            {
                pages.Add(last + 1);
            }
            else if (previous is { } before && page - before > 2)
            {
                pages.Add(null);
            }

            pages.Add(page);
            previous = page;
        }

        return pages;
    }
}

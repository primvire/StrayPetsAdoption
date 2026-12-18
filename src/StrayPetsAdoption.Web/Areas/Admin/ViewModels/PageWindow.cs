namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

/// <summary>
/// The page numbers a pager shows: always the first and last, and up to <c>radius</c> either side of the
/// current page. A gap between them is a <c>null</c> (shown as an ellipsis), so the list stays short however
/// many pages there are.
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
        var pages = new List<int?>();
        int? previous = null;
        for (var page = 1; page <= totalPages; page++)
        {
            var shown = page == 1 || page == totalPages || Math.Abs(page - current) <= radius;
            if (!shown)
            {
                // Jump straight to the next shown page instead of walking every hidden one.
                page = page < current ? current - radius - 1 : totalPages - 1;
                continue;
            }

            if (previous is { } last && page - last > 1)
            {
                pages.Add(null);
            }

            pages.Add(page);
            previous = page;
        }

        return pages;
    }
}

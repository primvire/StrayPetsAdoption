using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

/// <summary>
/// What the audit log page asked for, already made safe: an unknown action means all actions, the search is
/// trimmed to <see cref="MaxSearchLength"/> characters (blank means none), and the page is a capped
/// <see cref="PageRequest"/>. Build one with <see cref="Create"/>; the constructor is not public.
/// </summary>
public sealed record AuditLogQuery
{
    public const int MaxSearchLength = 100;

    /// <summary>The page sizes the page offers; any other size up to the cap is still honored.</summary>
    public static IReadOnlyList<int> PageSizeChoices { get; } = [25, 50, 100];

    private AuditLogQuery(ModerationAction? action, string? search, PageRequest page)
    {
        Action = action;
        Search = search;
        Page = page;
    }

    public ModerationAction? Action { get; }

    public string? Search { get; }

    public PageRequest Page { get; }

    public static AuditLogQuery Create(ModerationAction? action = null, string? search = null, int? page = null, int? pageSize = null)
    {
        var chosen = action is { } a && Enum.IsDefined(a) ? a : (ModerationAction?)null;
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (text is { Length: > MaxSearchLength })
        {
            text = text[..MaxSearchLength].TrimEnd();
        }

        return new AuditLogQuery(chosen, text, PageRequest.Of(page, pageSize, ModerationHistory.AuditPageSize));
    }
}

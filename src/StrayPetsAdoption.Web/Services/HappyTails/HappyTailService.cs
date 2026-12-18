using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.HappyTails;

public interface IHappyTailService
{
    // ---- Adopters

    /// <summary>The adopter's approved adoption and its story; null for anyone else or any other status.</summary>
    Task<HappyTailDraft?> FindDraftAsync(int applicationId, string adopterId);

    /// <summary>Creates or edits the story; either way it waits for review. A photo is required the first time.</summary>
    Task<HappyTailSaveResult> SaveAsync(int applicationId, string adopterId, HappyTailInput input, IFormFile? photo);

    Task<bool> HasStoryAsync(int applicationId);

    // ---- The public

    Task<HappyTailGallery> SearchAsync(HappyTailSearch search);

    Task<HappyTailCard?> FindPublicAsync(int storyId);

    /// <summary>Published stories of pets the rescuer listed, newest first, for their public profile.</summary>
    Task<IReadOnlyList<HappyTailCard>> ForRescuerAsync(string rescuerId);

    Task<ImpactStats> StatsAsync();

    // ---- Administrators

    Task<PagedResult<HappyTailStory>> QueueAsync(HappyTailStatus status, int pageNumber);

    Task<IReadOnlyDictionary<HappyTailStatus, int>> CountsAsync();

    /// <param name="rowVersion">The version the administrator reviewed; a newer edit makes this a conflict.</param>
    Task<ModerationResult> ApproveAsync(int storyId, string adminId, string? note, byte[] rowVersion);

    Task<ModerationResult> HideAsync(int storyId, string adminId, string? note, byte[] rowVersion);

    /// <summary>Makes the story "Story of the Week", replacing the current one.</summary>
    Task<ModerationResult> FeatureAsync(int storyId, string adminId);

    Task<ModerationResult> UnfeatureAsync(int storyId, string adminId);
}

public class HappyTailService(
    ApplicationDbContext db,
    IPhotoStorage photos,
    IAdoptionNotifier notifier,
    TimeProvider timeProvider) : IHappyTailService
{
    public const int GalleryPageSize = 9;
    public const int QueuePageSize = 20;
    public const int ProfileLimit = 12;

    /// <summary>The PSGC region whose four districts the gallery offers together as "Metro Manila".</summary>
    public const string NcrRegion = "NCR (National Capital Region)";
    public const string MetroManila = "Metro Manila";

    private const string PhotoRequired = "Add an \"after\" photo of your pet in their new home.";

    // ---- Adopters

    public async Task<HappyTailDraft?> FindDraftAsync(int applicationId, string adopterId)
    {
        var application = await db.AdoptionApplications
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(a => a.Pet)
            .Include(a => a.Adopter)
            .Include(a => a.Conversation)
            .Include(a => a.HappyTail)
            .SingleOrDefaultAsync(a => a.Id == applicationId && a.AdopterId == adopterId && a.Status == ApplicationStatus.Approved);
        if (application is null || application.Adopter!.IsSuspended)
        {
            return null;
        }

        var approvedAt = application.Conversation?.CreatedAt ?? application.UpdatedAt;
        return new HappyTailDraft(
            application, application.Pet!, application.HappyTail,
            PhilippineTime.DateOf(application.CreatedAt), PhilippineTime.DateOf(approvedAt));
    }

    public async Task<HappyTailSaveResult> SaveAsync(int applicationId, string adopterId, HappyTailInput input, IFormFile? photo)
    {
        var draft = await FindDraftAsync(applicationId, adopterId);
        if (draft is null)
        {
            return HappyTailSaveResult.NotFound;
        }

        var title = input.Title?.Trim() ?? string.Empty;
        var body = input.StoryBody?.Trim() ?? string.Empty;
        var today = PhilippineTime.Today(timeProvider);
        string? error = title.Length switch
        {
            < 3 => "Give your story a title of at least 3 characters.",
            > HappyTailStory.MaxTitleLength => $"The title can have at most {HappyTailStory.MaxTitleLength} characters.",
            _ => body.Length switch
            {
                < HappyTailStory.MinBodyLength => $"Tell the story in at least {HappyTailStory.MinBodyLength} characters.",
                > HappyTailStory.MaxBodyLength => $"The story can have at most {HappyTailStory.MaxBodyLength} characters.",
                _ => input.AdoptedDate < draft.EarliestDate || input.AdoptedDate > today
                    ? $"The adoption date must be between {draft.EarliestDate:MMMM d, yyyy} and today."
                    : null,
            },
        };
        if (error is not null)
        {
            return new HappyTailSaveResult(null, error);
        }

        if (photo is null && draft.Story?.AfterPhotoUrl is null)
        {
            return new HappyTailSaveResult(null, PhotoRequired);
        }

        string? newPhoto = null;
        if (photo is not null)
        {
            var upload = await photos.SaveAsync(photo, PhotoCategory.Stories);
            if (upload.Error is not null)
            {
                return new HappyTailSaveResult(null, upload.Error);
            }

            newPhoto = upload.Url;
        }

        var story = await db.HappyTailStories.SingleOrDefaultAsync(s => s.AdoptionApplicationId == applicationId);
        var oldPhoto = story?.AfterPhotoUrl;
        if (story is null)
        {
            story = HappyTailStory.Submit(draft.Application, title, body, newPhoto, input.AdoptedDate);
            db.HappyTailStories.Add(story);
        }
        else
        {
            story.Edit(title, body, newPhoto ?? oldPhoto, input.AdoptedDate);
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            photos.Delete(newPhoto);
            if (ex.IsUniqueViolation())
            {
                // Submitted twice at once: the first one was saved.
                return new HappyTailSaveResult(null, "Your story was already shared. Reload the page to edit it.");
            }

            throw;
        }

        // Only after the save, so the story never points at a deleted file.
        if (newPhoto is not null && oldPhoto is not null)
        {
            photos.Delete(oldPhoto);
        }

        return new HappyTailSaveResult(story.Id, null);
    }

    public Task<bool> HasStoryAsync(int applicationId) =>
        db.HappyTailStories.AnyAsync(s => s.AdoptionApplicationId == applicationId);

    // ---- The public

    /// <summary>The one definition of a public story: approved, its adopter not suspended, its listing not removed.</summary>
    private IQueryable<HappyTailStory> PublicStories => db.HappyTailStories
        .AsNoTracking()
        .Where(s => s.IsApprovedForPublic && !s.SubmittedBy!.IsSuspended && !s.Pet!.IsRemovedByAdmin);

    private static IQueryable<HappyTailStory> ForCards(IQueryable<HappyTailStory> stories) => stories
        .Include(s => s.Pet!.Rescuer)
        .Include(s => s.SubmittedBy)
        .OrderByDescending(s => s.ReviewedAt)
        .ThenByDescending(s => s.Id);

    public async Task<HappyTailGallery> SearchAsync(HappyTailSearch search)
    {
        var query = PublicStories;
        if (!string.IsNullOrWhiteSpace(search.Search))
        {
            var text = search.Search.Trim();
            query = query.Where(s => s.Title.Contains(text) || s.StoryBody.Contains(text) || s.Pet!.Name.Contains(text));
        }

        var province = search.Province?.Trim();
        if (!string.IsNullOrEmpty(province))
        {
            query = province == MetroManila
                ? query.Where(s => s.Pet!.Region == NcrRegion)
                : query.Where(s => s.Pet!.Province == province);
        }

        var cityOptions = await CitiesAsync(province);
        if (!string.IsNullOrWhiteSpace(search.City))
        {
            var city = search.City.Trim();
            query = query.Where(s => s.Pet!.CityOrMunicipality == city);
        }

        var page = await ForCards(query).ToPagedResultAsync(search.PageNumber, GalleryPageSize);
        var featured = page.PageNumber == 1 && !search.IsFiltered
            ? await ForCards(PublicStories.Where(s => s.IsFeatured)).FirstOrDefaultAsync()
            : null;

        return new HappyTailGallery(
            new PagedResult<HappyTailCard>(page.Items.Select(ToCard).ToList(), page.TotalCount, page.PageNumber, page.TotalPages),
            featured is null ? null : ToCard(featured),
            await StatsAsync(),
            await ProvincesAsync(),
            cityOptions);
    }

    public async Task<HappyTailCard?> FindPublicAsync(int storyId)
    {
        var story = await ForCards(PublicStories.Where(s => s.Id == storyId)).SingleOrDefaultAsync();
        return story is null ? null : ToCard(story);
    }

    public async Task<IReadOnlyList<HappyTailCard>> ForRescuerAsync(string rescuerId) =>
        (await ForCards(PublicStories.Where(s => s.Pet!.RescuerId == rescuerId)).Take(ProfileLimit).ToListAsync())
            .Select(ToCard)
            .ToList();

    public async Task<ImpactStats> StatsAsync() => new(
        await db.Pets.IncludingRemovedPets().CountAsync(p => p.Species == PetSpecies.Cat && p.Status == PetStatus.Adopted),
        await db.Users.CountAsync(u => (u.Role == UserRole.Rescuer || u.Role == UserRole.Shelter)
            && !u.IsSuspended
            && u.IdVerificationStatus == IdVerificationStatus.Approved
            && (u.Role != UserRole.Shelter || u.ShelterVerificationStatus == ShelterVerificationStatus.Approved)
            && db.Pets.Any(p => p.RescuerId == u.Id && !p.IsArchived)),
        await PublicStories.CountAsync());

    /// <summary>Provinces that have a public story; the NCR districts appear as one "Metro Manila".</summary>
    private async Task<IReadOnlyList<string>> ProvincesAsync()
    {
        var places = await PublicStories
            .Where(s => s.Pet!.Province != null)
            .Select(s => new { s.Pet!.Region, s.Pet.Province })
            .Distinct()
            .ToListAsync();
        return places
            .Select(p => p.Region == NcrRegion ? MetroManila : p.Province!)
            .Distinct()
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<IReadOnlyList<string>> CitiesAsync(string? province)
    {
        if (string.IsNullOrEmpty(province))
        {
            return [];
        }

        var stories = province == MetroManila
            ? PublicStories.Where(s => s.Pet!.Region == NcrRegion)
            : PublicStories.Where(s => s.Pet!.Province == province);
        var cities = await stories
            .Where(s => s.Pet!.CityOrMunicipality != null)
            .Select(s => s.Pet!.CityOrMunicipality!)
            .Distinct()
            .ToListAsync();
        return cities.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static HappyTailCard ToCard(HappyTailStory story)
    {
        var pet = story.Pet!;
        var rescuer = pet.Rescuer!;
        return new HappyTailCard(
            story.Id,
            story.Title,
            story.StoryBody,
            pet.Name,
            pet.PhotoUrl,
            story.AfterPhotoUrl,
            story.AdoptedDate,
            AppClaimTypes.FirstNameOf(story.SubmittedBy!.FullName),
            rescuer.DisplayName,
            rescuer.IsSuspended ? null : rescuer.Id,
            pet.Location,
            story.IsFeatured);
    }

    // ---- Administrators

    private static IQueryable<HappyTailStory> WithStatus(IQueryable<HappyTailStory> stories, HappyTailStatus status) => status switch
    {
        HappyTailStatus.Published => stories.Where(s => s.IsApprovedForPublic),
        HappyTailStatus.Hidden => stories.Where(s => !s.IsApprovedForPublic && s.ReviewedAt != null),
        _ => stories.Where(s => !s.IsApprovedForPublic && s.ReviewedAt == null),
    };

    public async Task<PagedResult<HappyTailStory>> QueueAsync(HappyTailStatus status, int pageNumber)
    {
        var query = WithStatus(db.HappyTailStories.IncludingRemovedPets().AsNoTracking(), status)
            .Include(s => s.Pet!.Rescuer)
            .Include(s => s.SubmittedBy);

        // The queue is worked oldest first; reviewed stories are listed newest first.
        var ordered = status == HappyTailStatus.PendingReview
            ? query.OrderBy(s => s.UpdatedAt).ThenBy(s => s.Id)
            : query.OrderByDescending(s => s.IsFeatured).ThenByDescending(s => s.ReviewedAt).ThenByDescending(s => s.Id);
        return await ordered.ToPagedResultAsync(pageNumber, QueuePageSize);
    }

    public async Task<IReadOnlyDictionary<HappyTailStatus, int>> CountsAsync()
    {
        var counts = new Dictionary<HappyTailStatus, int>();
        foreach (var status in Enum.GetValues<HappyTailStatus>())
        {
            counts[status] = await WithStatus(db.HappyTailStories, status).CountAsync();
        }

        return counts;
    }

    public Task<ModerationResult> ApproveAsync(int storyId, string adminId, string? note, byte[] rowVersion) =>
        ReviewAsync(storyId, adminId, note, rowVersion, ModerationAction.HappyTailApproved,
            story => story.TryApprove(adminId, note, timeProvider.GetUtcNow()));

    public Task<ModerationResult> HideAsync(int storyId, string adminId, string? note, byte[] rowVersion) =>
        ReviewAsync(storyId, adminId, note, rowVersion, ModerationAction.HappyTailHidden,
            story => story.TryHide(adminId, note, timeProvider.GetUtcNow()));

    private async Task<ModerationResult> ReviewAsync(
        int storyId, string adminId, string? note, byte[] rowVersion, ModerationAction action, Func<HappyTailStory, bool> change)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > HappyTailStory.MaxNoteLength)
        {
            return ModerationResult.NotAllowed;
        }

        var story = await db.HappyTailStories.SingleOrDefaultAsync(s => s.Id == storyId);
        if (story is null)
        {
            return ModerationResult.NotFound;
        }

        if (!story.RowVersion.AsSpan().SequenceEqual(rowVersion))
        {
            return ModerationResult.Conflict;
        }

        // Also checked by the database when saving, in case the adopter edits at this moment.
        db.Entry(story).Property(s => s.RowVersion).OriginalValue = rowVersion;
        if (!change(story))
        {
            return ModerationResult.NotAllowed;
        }

        Log(story, adminId, action, note);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ModerationResult.Conflict;
        }

        // After the save: the decision stands even if the email cannot be sent.
        await notifier.HappyTailReviewedAsync(storyId);
        return ModerationResult.Success;
    }

    public async Task<ModerationResult> FeatureAsync(int storyId, string adminId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var story = await db.HappyTailStories.SingleOrDefaultAsync(s => s.Id == storyId);
        if (story is null)
        {
            return ModerationResult.NotFound;
        }

        if (!story.IsApprovedForPublic || story.IsFeatured)
        {
            return ModerationResult.NotAllowed;
        }

        // Two saves, so the database's one-featured-story index never sees two at once.
        foreach (var current in await db.HappyTailStories.Where(s => s.IsFeatured).ToListAsync())
        {
            current.TryUnfeature();
        }

        await db.SaveChangesAsync();
        story.TryFeature();
        Log(story, adminId, ModerationAction.HappyTailFeatured, "Story of the Week");
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return ModerationResult.Conflict; // another administrator featured a story at the same moment
        }

        await transaction.CommitAsync();
        return ModerationResult.Success;
    }

    public async Task<ModerationResult> UnfeatureAsync(int storyId, string adminId)
    {
        var story = await db.HappyTailStories.SingleOrDefaultAsync(s => s.Id == storyId);
        if (story is null)
        {
            return ModerationResult.NotFound;
        }

        if (!story.TryUnfeature())
        {
            return ModerationResult.NotAllowed;
        }

        Log(story, adminId, ModerationAction.HappyTailUnfeatured, "No longer Story of the Week");
        await db.SaveChangesAsync();
        return ModerationResult.Success;
    }

    private void Log(HappyTailStory story, string adminId, ModerationAction action, string? note) =>
        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            Action = action,
            TargetUserId = story.SubmittedByUserId,
            PetId = story.PetId,
            Reason = note ?? "No note.",
        });
}

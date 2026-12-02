using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Guides;
using StrayPetsAdoption.Web.Services.HappyTails;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Tests;

/// <summary>Happy Tails: who may write one, moderation, what the public sees, and the dashboards.</summary>
public class HappyTailTests : IDisposable
{
    private const string Body = "Mingming hid under the bed for two days. Now she sleeps on my pillow and greets me at the door every evening.";

    private readonly TestDatabase _database = new();
    private readonly StoryPhotos _photos = new();

    private static HappyTailInput Input(string title = "From street to sofa", string body = Body) =>
        new(title, body, new DateOnly(2026, 12, 1));

    // ---- Who may write

    [Fact]
    public async Task Only_the_adopter_of_an_approved_adoption_may_write_one()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var (chosen, waiting) = (await _database.AddUserAsync(UserRole.Adopter), await _database.AddUserAsync(UserRole.Adopter));
        var other = await _database.AddPetAsync(rescuer, "Bantay");
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, chosen.Id, Samples.Application);
            await _database.Applications(db).ApplyAsync(other.Id, waiting.Id, Samples.Application);
            await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, chosen.Id), rescuer.Id);
        }

        var approved = await _database.GetApplicationIdAsync(pet.Id, chosen.Id);
        var pending = await _database.GetApplicationIdAsync(other.Id, waiting.Id);
        await using var context = _database.CreateContext();
        var service = Stories(context);

        var draft = await service.FindDraftAsync(approved, chosen.Id);
        Assert.NotNull(draft);
        Assert.Null(draft.Story);
        Assert.Equal(new DateOnly(2026, 12, 1), draft.ApprovedDate);
        Assert.Null(await service.FindDraftAsync(approved, waiting.Id));
        Assert.Null(await service.FindDraftAsync(approved, rescuer.Id));
        Assert.Null(await service.FindDraftAsync(pending, waiting.Id));
        Assert.Equal(HappyTailSaveResult.NotFound, await service.SaveAsync(pending, waiting.Id, Input(), Photo()));
    }

    [Fact]
    public async Task A_suspended_adopter_cannot_write_one()
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();
        await SetSuspendedAsync(adopter, true);

        await using var db = _database.CreateContext();
        Assert.Null(await Stories(db).FindDraftAsync(applicationId, adopter));
    }

    [Theory]
    [InlineData("ab", Body, "Give your story a title of at least 3 characters.")]
    [InlineData("Home", "Too short.", "Tell the story in at least 50 characters.")]
    public async Task Title_and_story_lengths_are_checked(string title, string body, string error)
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();

        var result = await SaveAsync(applicationId, adopter, Input(title, body), Photo());

        Assert.Equal(error, result.Error);
        Assert.Empty(_photos.Saved);
    }

    [Fact]
    public async Task The_adoption_date_must_be_between_applying_and_today()
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();

        Assert.StartsWith("The adoption date must be between", (await SaveAsync(applicationId, adopter, Input() with { AdoptedDate = new DateOnly(2026, 11, 30) }, Photo())).Error);
        Assert.StartsWith("The adoption date must be between", (await SaveAsync(applicationId, adopter, Input() with { AdoptedDate = new DateOnly(2026, 12, 2) }, Photo())).Error);
        _database.Clock.Advance(TimeSpan.FromDays(40));
        Assert.True((await SaveAsync(applicationId, adopter, Input() with { AdoptedDate = new DateOnly(2027, 1, 10) }, Photo())).Succeeded);
    }

    [Fact]
    public async Task The_first_story_needs_an_after_photo_in_the_stories_folder()
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();

        Assert.Equal("Add an \"after\" photo of your pet in their new home.", (await SaveAsync(applicationId, adopter, Input(), photo: null)).Error);
        _photos.Reject = true;
        Assert.Equal(StoryPhotos.Error, (await SaveAsync(applicationId, adopter, Input(), Photo())).Error);
        _photos.Reject = false;

        var result = await SaveAsync(applicationId, adopter, Input("  From street to sofa  "), Photo());

        Assert.True(result.Succeeded);
        var story = await StoryAsync(result.StoryId!.Value);
        Assert.Equal("From street to sofa", story.Title);
        Assert.StartsWith("/uploads/stories/", story.AfterPhotoUrl);
        Assert.Equal(HappyTailStatus.PendingReview, story.Status);
        Assert.Equal(adopter, story.SubmittedByUserId);
        Assert.Equal([PhotoCategory.Stories], _photos.Categories);
    }

    [Fact]
    public async Task One_story_per_adoption_and_editing_keeps_or_replaces_the_photo()
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();
        var first = await SaveAsync(applicationId, adopter, Input(), Photo());
        var photo = (await StoryAsync(first.StoryId!.Value)).AfterPhotoUrl;

        var edited = await SaveAsync(applicationId, adopter, Input("Still a sofa queen"), photo: null);
        Assert.Equal(first.StoryId, edited.StoryId);
        Assert.Equal(photo, (await StoryAsync(first.StoryId.Value)).AfterPhotoUrl);
        Assert.Empty(_photos.Deleted);

        await SaveAsync(applicationId, adopter, Input(), Photo());
        Assert.Equal([photo], _photos.Deleted);
        await using var db = _database.CreateContext();
        Assert.Equal(1, await db.HappyTailStories.CountAsync());
    }

    [Fact]
    public async Task The_database_allows_one_story_per_adoption()
    {
        var (applicationId, adopter, _, _) = await AdoptedAsync();
        await SaveAsync(applicationId, adopter, Input(), Photo());

        await using var db = _database.CreateContext();
        var application = await db.AdoptionApplications.SingleAsync(a => a.Id == applicationId);
        db.HappyTailStories.Add(HappyTailStory.Submit(application, "Again", Body, "/uploads/stories/x.png", new DateOnly(2026, 12, 1)));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---- Moderation

    [Fact]
    public async Task Approval_publishes_records_and_emails_once()
    {
        var (storyId, _, petId) = await SubmittedAsync();
        Assert.Null(await FindPublicAsync(storyId));

        Assert.Equal(ModerationResult.Success, await ApproveAsync(storyId, "Lovely!"));
        Assert.Equal(ModerationResult.NotAllowed, await ApproveAsync(storyId));

        var card = await FindPublicAsync(storyId);
        Assert.NotNull(card);
        Assert.Equal("Mingming", card.PetName);
        Assert.StartsWith("Adopter", card.AdopterFirstName);
        Assert.DoesNotContain(" ", card.AdopterFirstName);
        Assert.Equal([storyId], _database.Notifier.HappyTailReviews);
        await using var db = _database.CreateContext();
        var log = await db.ModerationLogs.SingleAsync(l => l.Action == ModerationAction.HappyTailApproved);
        Assert.Equal((petId, "Lovely!"), (log.PetId!.Value, log.Reason));
    }

    [Fact]
    public async Task Hiding_with_a_note_asks_for_a_revision()
    {
        var (storyId, _, _) = await SubmittedAsync();

        Assert.Equal(ModerationResult.Success, await HideAsync(storyId, "Please remove your street name."));

        var story = await StoryAsync(storyId);
        Assert.Equal((HappyTailStatus.Hidden, "Please remove your street name."), (story.Status, story.ModerationNote));
        Assert.Equal(ModerationResult.NotAllowed, await HideAsync(storyId));
        Assert.Equal([storyId], _database.Notifier.HappyTailReviews);
        Assert.Equal(ModerationResult.NotAllowed, await ApproveAsync(storyId, new string('x', 501)));
    }

    [Fact]
    public async Task Editing_a_published_story_sends_it_back_for_review()
    {
        var (storyId, applicationId, _) = await SubmittedAsync();
        await ApproveAsync(storyId);
        await FeatureAsync(storyId);

        var (_, adopter, _, _) = await AdoptionOfStoryAsync(storyId);
        await SaveAsync(applicationId, adopter, Input("New title"), photo: null);

        var story = await StoryAsync(storyId);
        Assert.Equal(HappyTailStatus.PendingReview, story.Status);
        Assert.False(story.IsFeatured);
        Assert.Null(story.ModerationNote);
        Assert.Null(await FindPublicAsync(storyId));
    }

    [Fact]
    public async Task An_edit_made_while_the_admin_reads_is_not_approved_unseen()
    {
        var (storyId, applicationId, _) = await SubmittedAsync();
        var seen = (await StoryAsync(storyId)).RowVersion;
        var (_, adopter, _, _) = await AdoptionOfStoryAsync(storyId);
        await SaveAsync(applicationId, adopter, Input("Changed after the admin opened it"), photo: null);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ModerationResult.Conflict, await Stories(db).ApproveAsync(storyId, _database.Admin.Id, null, seen));
            Assert.Equal(ModerationResult.Conflict, await Stories(db).HideAsync(storyId, _database.Admin.Id, null, seen));
        }

        Assert.Equal(HappyTailStatus.PendingReview, (await StoryAsync(storyId)).Status);
        Assert.Empty(_database.Notifier.HappyTailReviews);
    }

    [Fact]
    public async Task Only_one_published_story_is_the_story_of_the_week()
    {
        var (first, _, _) = await SubmittedAsync();
        var (second, _, _) = await SubmittedAsync("Bantay");
        Assert.Equal(ModerationResult.NotAllowed, await FeatureAsync(first)); // not published yet
        await ApproveAsync(first);
        await ApproveAsync(second);

        Assert.Equal(ModerationResult.Success, await FeatureAsync(first));
        Assert.Equal(ModerationResult.Success, await FeatureAsync(second));

        Assert.False((await StoryAsync(first)).IsFeatured);
        Assert.True((await StoryAsync(second)).IsFeatured);
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ModerationResult.Success, await Stories(db).UnfeatureAsync(second, _database.Admin.Id));
            Assert.Equal(ModerationResult.NotAllowed, await Stories(db).UnfeatureAsync(second, _database.Admin.Id));
        }

        await FeatureAsync(first);
        await HideAsync(first);
        Assert.False((await StoryAsync(first)).IsFeatured);
    }

    [Fact]
    public async Task The_database_allows_only_one_featured_story()
    {
        var (first, _, _) = await SubmittedAsync();
        var (second, _, _) = await SubmittedAsync("Bantay");
        await ApproveAsync(first);
        await ApproveAsync(second);
        await FeatureAsync(first);

        await using var db = _database.CreateContext();
        (await db.HappyTailStories.SingleAsync(s => s.Id == second)).TryFeature();

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task The_queue_tabs_and_counts_follow_the_status()
    {
        var (pending, _, _) = await SubmittedAsync();
        var (published, _, _) = await SubmittedAsync("Bantay");
        var (hidden, _, _) = await SubmittedAsync("Muning");
        await ApproveAsync(published);
        await HideAsync(hidden);

        await using var db = _database.CreateContext();
        var service = Stories(db);
        Assert.Equal([pending], (await service.QueueAsync(HappyTailStatus.PendingReview, 1)).Items.Select(s => s.Id));
        Assert.Equal([published], (await service.QueueAsync(HappyTailStatus.Published, 1)).Items.Select(s => s.Id));
        Assert.Equal([hidden], (await service.QueueAsync(HappyTailStatus.Hidden, 1)).Items.Select(s => s.Id));
        Assert.Equal([1, 1, 1], (await service.CountsAsync()).Values);
    }

    // ---- The public

    [Fact]
    public async Task A_suspended_adopters_story_is_hidden_but_kept()
    {
        var (storyId, _, _) = await SubmittedAsync();
        await ApproveAsync(storyId);
        var (_, adopter, rescuer, _) = await AdoptionOfStoryAsync(storyId);

        await SetSuspendedAsync(adopter, true);
        Assert.Null(await FindPublicAsync(storyId));
        await using (var db = _database.CreateContext())
        {
            Assert.Empty((await Stories(db).SearchAsync(new HappyTailSearch(null, null, null))).Results.Items);
            Assert.Empty(await Stories(db).ForRescuerAsync(rescuer));
            Assert.Equal(0, (await Stories(db).StatsAsync()).PublishedHappyTails);
        }

        await SetSuspendedAsync(adopter, false);
        Assert.NotNull(await FindPublicAsync(storyId));
    }

    [Fact]
    public async Task A_suspended_rescuer_is_named_but_not_linked()
    {
        var (storyId, _, _) = await SubmittedAsync();
        await ApproveAsync(storyId);
        var (_, _, rescuer, _) = await AdoptionOfStoryAsync(storyId);
        Assert.Equal(rescuer, (await FindPublicAsync(storyId))!.RescuerId);

        await SetSuspendedAsync(rescuer, true);

        var card = await FindPublicAsync(storyId);
        Assert.NotNull(card);
        Assert.Null(card.RescuerId);
    }

    [Fact]
    public async Task Gallery_search_and_location_filters()
    {
        var (manila, _, _) = await SubmittedAsync("Mingming", title: "Sofa queen");
        var (cavite, _, petId) = await SubmittedAsync("Bantay", title: "Garden guard");
        await MovePetAsync(petId, "CALABARZON", "Cavite", "City of Dasmariñas");
        await ApproveAsync(manila);
        await ApproveAsync(cavite);

        async Task<IEnumerable<int>> Find(string? search = null, string? province = null, string? city = null)
        {
            await using var db = _database.CreateContext();
            return (await Stories(db).SearchAsync(new HappyTailSearch(search, province, city))).Results.Items.Select(c => c.Id);
        }

        Assert.Equal([cavite, manila], await Find());
        Assert.Equal([manila], await Find("Sofa"));
        Assert.Equal([cavite], await Find("Bantay"));
        Assert.Equal([manila, cavite], (await Find("pillow")).Order());
        Assert.Equal([manila], await Find(province: "Metro Manila"));
        Assert.Equal([cavite], await Find(province: "Cavite"));
        Assert.Equal([cavite], await Find(province: "Cavite", city: "City of Dasmariñas"));
        Assert.Empty(await Find(province: "Cavite", city: "Quezon City"));

        await using var context = _database.CreateContext();
        var gallery = await Stories(context).SearchAsync(new HappyTailSearch(null, "Metro Manila", null));
        Assert.Equal(["Cavite", "Metro Manila"], gallery.Provinces);
        Assert.Equal(["Quezon City"], gallery.Cities);
    }

    [Fact]
    public async Task The_featured_story_is_spotlighted_on_the_first_unfiltered_page()
    {
        var (storyId, _, _) = await SubmittedAsync();
        await ApproveAsync(storyId);
        await using (var db = _database.CreateContext())
        {
            Assert.Null((await Stories(db).SearchAsync(new HappyTailSearch(null, null, null))).Featured);
        }

        await FeatureAsync(storyId);

        await using var context = _database.CreateContext();
        Assert.Equal(storyId, (await Stories(context).SearchAsync(new HappyTailSearch(null, null, null))).Featured?.Id);
        Assert.Null((await Stories(context).SearchAsync(new HappyTailSearch("sofa", null, null))).Featured);
    }

    [Fact]
    public async Task Impact_stats_count_adopted_cats_active_rescuers_and_public_stories()
    {
        var (storyId, _, _) = await SubmittedAsync();
        var (_, _, dogId) = await SubmittedAsync("Bantay");
        await using (var db = _database.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE Pets SET Species = 'Dog' WHERE Id = {0}", dogId);
        }

        await ApproveAsync(storyId);
        var idle = await _database.AddUserAsync(UserRole.Shelter); // verified ID, no shelter certificate, no listings
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        await _database.AddPetAsync(suspended);

        await using var context = _database.CreateContext();
        Assert.Equal(new ImpactStats(CatsAdopted: 1, ActiveRescuers: 2, PublishedHappyTails: 1), await Stories(context).StatsAsync());
    }

    [Fact]
    public async Task A_rescuers_profile_lists_only_their_published_stories()
    {
        var (mine, _, _) = await SubmittedAsync();
        var (unpublished, _, _) = await SubmittedAsync("Bantay");
        var (theirs, _, _) = await SubmittedAsync("Muning");
        await ApproveAsync(mine);
        await ApproveAsync(theirs);
        var (_, _, rescuer, _) = await AdoptionOfStoryAsync(mine);
        var (_, _, rescuerOfUnpublished, _) = await AdoptionOfStoryAsync(unpublished);

        await using var db = _database.CreateContext();
        Assert.Equal([mine], (await Stories(db).ForRescuerAsync(rescuer)).Select(c => c.Id));
        Assert.Empty(await Stories(db).ForRescuerAsync(rescuerOfUnpublished));
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", "Just arrived")]
    [InlineData("2026-12-01", "2026-12-02", "1 day")]
    [InlineData("2026-12-01", "2026-12-31", "30 days")]
    [InlineData("2026-12-31", "2027-01-31", "1 month")]
    [InlineData("2026-01-15", "2026-07-14", "5 months")]
    [InlineData("2025-01-15", "2026-01-15", "1 year")]
    [InlineData("2024-03-01", "2026-05-02", "2 years and 2 months")]
    public void Time_in_forever_home(string adopted, string today, string expected)
    {
        Assert.Equal(expected, PhilippineTime.TimeInForeverHome(DateOnly.Parse(adopted), DateOnly.Parse(today)));
    }

    [Fact]
    public void Dates_follow_philippine_time()
    {
        Assert.Equal(new DateOnly(2026, 12, 2), PhilippineTime.DateOf(new DateTimeOffset(2026, 12, 1, 16, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 1), PhilippineTime.DateOf(new DateTimeOffset(2026, 12, 1, 15, 59, 0, TimeSpan.Zero)));
    }

    // ---- Emails

    [Fact]
    public async Task Review_emails_are_encoded_and_link_to_the_story_or_the_edit_page()
    {
        var (storyId, applicationId, _) = await SubmittedAsync(title: "<b>Home</b>");
        var sender = new CapturingSender();
        await ApproveAsync(storyId, "Great <i>photo</i>");
        await using (var db = _database.CreateContext())
        {
            Assert.True(await Notifier(db, sender).HappyTailReviewedAsync(storyId));
        }

        var published = Assert.Single(sender.Sent);
        Assert.Equal("Your Happy Tail about Mingming is published", published.Subject);
        Assert.Contains($"https://site.example/HappyTails/{storyId}", published.Body);
        Assert.Contains("&lt;b&gt;Home&lt;/b&gt;", published.HtmlBody);
        Assert.Contains("Great &lt;i&gt;photo&lt;/i&gt;", published.HtmlBody);
        Assert.DoesNotContain("<i>", published.HtmlBody);

        await HideAsync(storyId, "Please crop the photo.");
        await using (var db = _database.CreateContext())
        {
            await Notifier(db, sender).HappyTailReviewedAsync(storyId);
        }

        var revision = sender.Sent[^1];
        Assert.Equal("Your Happy Tail about Mingming needs changes", revision.Subject);
        Assert.Contains($"https://site.example/HappyTails/Share/{applicationId}", revision.Body);
        Assert.Contains("Please crop the photo.", revision.Body);
    }

    [Fact]
    public async Task No_review_email_while_pending_or_to_a_suspended_adopter()
    {
        var (storyId, _, _) = await SubmittedAsync();
        var sender = new CapturingSender();
        await using (var db = _database.CreateContext())
        {
            Assert.False(await Notifier(db, sender).HappyTailReviewedAsync(storyId));
        }

        await ApproveAsync(storyId);
        var (_, adopter, _, _) = await AdoptionOfStoryAsync(storyId);
        await SetSuspendedAsync(adopter, true);
        await using (var db = _database.CreateContext())
        {
            Assert.False(await Notifier(db, sender).HappyTailReviewedAsync(storyId));
        }

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task The_approval_email_reminds_the_adopter_to_share_a_happy_tail()
    {
        var (applicationId, _, _, _) = await AdoptedAsync();
        var sender = new CapturingSender();

        await using (var db = _database.CreateContext())
        {
            Assert.True(await Notifier(db, sender).ApprovedAsync(applicationId));
        }

        var email = Assert.Single(sender.Sent);
        Assert.Contains("In about 30 days", email.Body);
        Assert.Contains($"Share a Happy Tail: https://site.example/HappyTails/Share/{applicationId}", email.Body);
        Assert.Contains($"<a href=\"https://site.example/HappyTails/Share/{applicationId}\">Share a Happy Tail</a>", email.HtmlBody);
    }

    // ---- Dashboards

    [Fact]
    public async Task Rescuer_summary_counts_what_is_waiting()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var cat = await _database.AddPetAsync(rescuer);
        await _database.AddPetAsync(rescuer, "Muning");
        var dog = await _database.AddPetAsync(rescuer, "Bantay");
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE Pets SET Species = 'Dog' WHERE Id = {0}", dog.Id);
            await _database.Applications(db).ApplyAsync(cat.Id, adopter.Id, Samples.Application);
            await _database.Applications(db).ApplyAsync(dog.Id, adopter.Id, Samples.Application);
        }

        await using var context = _database.CreateContext();
        var summary = await Dashboards(context).ForRescuerAsync(rescuer.Id);
        Assert.Equal(new RescuerSummary(PendingApplications: 2, UnreadMessages: 0, AvailableCats: 1), summary);
        Assert.True(summary.NeedsAction);
        Assert.False((await Dashboards(context).ForRescuerAsync(adopter.Id)).NeedsAction);
    }

    [Fact]
    public async Task Admin_summary_counts_pending_stories_suspensions_and_active_listings()
    {
        await SubmittedAsync(); // one pet adopted, its story pending
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await _database.AddPetAsync(rescuer, "Open");
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        await _database.AddPetAsync(suspended, "Hidden");

        await using var db = _database.CreateContext();
        Assert.Equal(new AdminSummary(PendingHappyTails: 1, SuspendedUsers: 1, ActiveListings: 1), await Dashboards(db).ForAdminAsync());
    }

    [Fact]
    public void The_guide_content_is_complete()
    {
        Assert.Equal(6, AdoptionGuide.Steps.Count);
        Assert.True(AdoptionGuide.Readiness.Count >= 6);
        Assert.Equal(AdoptionGuide.Readiness.Count, AdoptionGuide.Readiness.Select(r => r.Id).Distinct().Count());
        Assert.Contains(AdoptionGuide.CareTips, t => t.Topic.Contains("Kapon"));
        Assert.Contains(AdoptionGuide.CareTips, t => t.Topic.Contains("Indoor"));
    }

    // ---- Helpers

    private HappyTailService Stories(ApplicationDbContext db) => new(db, _photos, _database.Notifier, _database.Clock);

    private DashboardService Dashboards(ApplicationDbContext db) =>
        new(db, new ChatService(db, _photos, _database.Notifier, _database.Clock));

    private static AdoptionNotifier Notifier(ApplicationDbContext db, IEmailSender sender) => new(
        db, sender, Options.Create(new SiteOptions { BaseUrl = "https://site.example/" }), NullLogger<AdoptionNotifier>.Instance);

    private static FakeFile Photo() => new(fileName: "after.png");

    private async Task<HappyTailSaveResult> SaveAsync(int applicationId, string adopterId, HappyTailInput input, IFormFile? photo)
    {
        await using var db = _database.CreateContext();
        return await Stories(db).SaveAsync(applicationId, adopterId, input, photo);
    }

    private async Task<HappyTailCard?> FindPublicAsync(int storyId)
    {
        await using var db = _database.CreateContext();
        return await Stories(db).FindPublicAsync(storyId);
    }

    private async Task<HappyTailStory> StoryAsync(int storyId)
    {
        await using var db = _database.CreateContext();
        return await db.HappyTailStories.AsNoTracking().SingleAsync(s => s.Id == storyId);
    }

    private async Task<ModerationResult> ApproveAsync(int storyId, string? note = null)
    {
        var version = (await StoryAsync(storyId)).RowVersion;
        await using var db = _database.CreateContext();
        return await Stories(db).ApproveAsync(storyId, _database.Admin.Id, note, version);
    }

    private async Task<ModerationResult> HideAsync(int storyId, string? note = null)
    {
        var version = (await StoryAsync(storyId)).RowVersion;
        await using var db = _database.CreateContext();
        return await Stories(db).HideAsync(storyId, _database.Admin.Id, note, version);
    }

    private async Task<ModerationResult> FeatureAsync(int storyId)
    {
        await using var db = _database.CreateContext();
        return await Stories(db).FeatureAsync(storyId, _database.Admin.Id);
    }

    /// <returns>An approved adoption: application, adopter, rescuer and pet.</returns>
    private async Task<(int ApplicationId, string Adopter, string Rescuer, int PetId)> AdoptedAsync(string petName = "Mingming")
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, petName);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
            Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, adopter.Id), rescuer.Id));
        }

        return (await _database.GetApplicationIdAsync(pet.Id, adopter.Id), adopter.Id, rescuer.Id, pet.Id);
    }

    /// <returns>A story waiting for review: story, application and pet.</returns>
    private async Task<(int StoryId, int ApplicationId, int PetId)> SubmittedAsync(string petName = "Mingming", string title = "From street to sofa")
    {
        var (applicationId, adopter, _, petId) = await AdoptedAsync(petName);
        var result = await SaveAsync(applicationId, adopter, Input(title), Photo());
        Assert.True(result.Succeeded, result.Error);
        return (result.StoryId!.Value, applicationId, petId);
    }

    private async Task<(int ApplicationId, string Adopter, string Rescuer, int PetId)> AdoptionOfStoryAsync(int storyId)
    {
        await using var db = _database.CreateContext();
        var story = await db.HappyTailStories.IncludingRemovedPets().Include(s => s.Pet).SingleAsync(s => s.Id == storyId);
        return (story.AdoptionApplicationId, story.SubmittedByUserId, story.Pet!.RescuerId, story.PetId);
    }

    private async Task MovePetAsync(int petId, string region, string province, string city)
    {
        await using var db = _database.CreateContext();
        var pet = await db.Pets.SingleAsync(p => p.Id == petId);
        pet.Region = region;
        pet.Province = province;
        pet.CityOrMunicipality = city;
        pet.Location = $"{city}, {province}";
        await db.SaveChangesAsync();
    }

    private async Task SetSuspendedAsync(string userId, bool suspended)
    {
        await using var db = _database.CreateContext();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        if (suspended)
        {
            user.TrySuspend("Test");
        }
        else
        {
            user.TryReinstate();
        }

        await db.SaveChangesAsync();
    }

    public void Dispose() => _database.Dispose();

    private sealed class CapturingSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class StoryPhotos : IPhotoStorage
    {
        public const string Error = "The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.";

        public bool Reject { get; set; }

        public List<PhotoCategory> Categories { get; } = [];

        public List<string> Saved { get; } = [];

        public List<string?> Deleted { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            if (Reject)
            {
                return Task.FromResult(PhotoSaveResult.Invalid(Error));
            }

            Categories.Add(category);
            var url = $"{LocalPhotoStorage.UrlPrefix(category)}{Guid.NewGuid():N}.png";
            Saved.Add(url);
            return Task.FromResult(PhotoSaveResult.Saved(url));
        }

        public void Delete(string? url) => Deleted.Add(url);

        public string? PrivateFilePath(string? url) => null;
    }
}

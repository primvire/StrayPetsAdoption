using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>The email to the rescuer on a new application and to the adopter on approval.</summary>
public class AdoptionEmailTests : IDisposable
{
    private const string Hostile = "<script>alert('x')</script> & <a href=\"https://evil.example\">click</a>";

    private readonly TestDatabase _database = new();
    private readonly CapturingSender _sender = new();

    [Fact]
    public async Task Applying_notifies_the_rescuer_once_after_saving()
    {
        var (petId, adopterId, _) = await SetUpAsync();

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
            Assert.Equal(ApplyResult.AlreadyPending, await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application));
        }

        Assert.Equal([await _database.GetApplicationIdAsync(petId, adopterId)], _database.Notifier.NewApplications);
        Assert.Empty(_database.Notifier.Approvals);
    }

    [Fact]
    public async Task Approving_notifies_only_the_chosen_adopter()
    {
        var (petId, chosen, rescuer) = await SetUpAsync();
        var other = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, chosen, Samples.Application);
            await _database.Applications(db).ApplyAsync(petId, other, Samples.Application);
        }

        var chosenId = await _database.GetApplicationIdAsync(petId, chosen);
        await using (var db = _database.CreateContext())
        {
            await _database.Reviews(db).ApproveAsync(chosenId, rescuer);
            await _database.Reviews(db).RejectAsync(await _database.GetApplicationIdAsync(petId, other), rescuer);
        }

        Assert.Equal([chosenId], _database.Notifier.Approvals);
    }

    [Fact]
    public async Task Rescuer_email_summarizes_the_form_with_every_member_value_encoded()
    {
        var (petId, adopterId, _) = await SetUpAsync(petName: "Mingming <b>", adopterName: Hostile);
        var details = Samples.Application with
        {
            Reason = Hostile,
            LivingSituation = "Condo\nwith a balcony",
            OtherPets = "1 cat",
            Address = Samples.Address with { StreetAddress = Hostile },
        };
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, details);
        }

        Assert.True(await NotifierAsync().NewApplicationAsync(await _database.GetApplicationIdAsync(petId, adopterId)));

        var email = Assert.Single(_sender.Sent);
        Assert.EndsWith("@test.example", email.To);
        Assert.Equal("New adoption application for Mingming <b>", email.Subject);
        Assert.Contains($"listing #{petId}", email.Body);
        Assert.Contains("Barangay Burol I, City of Dasmariñas, Cavite, Region IV-A (CALABARZON), 4114", email.Body);
        Assert.Contains("09171234567", email.Body);
        Assert.Contains($"https://site.example/ApplicationReviews?petId={petId}", email.Body);

        var html = email.HtmlBody!;
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<a href=\"https://evil.example\"", html);
        Assert.DoesNotContain("Mingming <b>", html);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &lt;a href=&quot;https://evil.example&quot;&gt;", html);
        Assert.Contains("Mingming &lt;b&gt;", html);
        Assert.Contains("Condo\nwith a balcony", html);
        Assert.Contains("1 cat", html);
        Assert.Contains("City of Dasmari&#241;as", html); // "ñ" as an HTML character reference
    }

    [Fact]
    public async Task Approval_email_congratulates_with_next_steps_and_a_link()
    {
        var (petId, adopterId, rescuer) = await SetUpAsync();
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
            await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(petId, adopterId), rescuer);
        }

        Assert.True(await NotifierAsync().ApprovedAsync(await _database.GetApplicationIdAsync(petId, adopterId)));

        var email = Assert.Single(_sender.Sent);
        Assert.Equal("Your application to adopt Mingming was approved", email.Subject);
        Assert.StartsWith("Congratulations", email.Body);
        Assert.Contains("Next steps:", email.Body);
        var conversationId = await ConversationIdAsync(await _database.GetApplicationIdAsync(petId, adopterId));
        Assert.Contains($"Open the chat: https://site.example/Messages/{conversationId}", email.Body);
        Assert.Contains($"<a href=\"https://site.example/Messages/{conversationId}\">Open the chat</a>", email.HtmlBody);
    }

    [Fact]
    public async Task New_chat_message_email_names_the_sender_but_not_the_text()
    {
        var (petId, adopterId, rescuer) = await SetUpAsync(petName: "Mingming <b>");
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
            await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(petId, adopterId), rescuer);
        }

        var conversationId = await ConversationIdAsync(await _database.GetApplicationIdAsync(petId, adopterId));
        long messageId;
        await using (var db = _database.CreateContext())
        {
            var conversation = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.AdoptionConversations, c => c.Id == conversationId);
            var message = conversation.Post(adopterId, "My secret address is 12 Rizal St.", null, null, _database.Clock.GetUtcNow());
            await db.SaveChangesAsync();
            messageId = message.Id;
        }

        Assert.True(await NotifierAsync().NewChatMessageAsync(messageId));

        var email = Assert.Single(_sender.Sent);
        Assert.EndsWith("@test.example", email.To);
        Assert.NotEqual(email.To, (await _database.GetPetAsync(petId)).RescuerId);
        Assert.Equal("New message about Mingming <b>", email.Subject);
        Assert.Contains($"https://site.example/Messages/{conversationId}", email.Body);
        Assert.DoesNotContain("Rizal", email.Body + email.HtmlBody);
        Assert.Contains("Mingming &lt;b&gt;", email.HtmlBody);
    }

    [Fact]
    public async Task A_failed_email_is_logged_and_reported_but_never_thrown()
    {
        var (petId, adopterId, _) = await SetUpAsync();
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
        }

        _sender.Fail = true;
        Assert.False(await NotifierAsync().NewApplicationAsync(await _database.GetApplicationIdAsync(petId, adopterId)));
        Assert.False(await NotifierAsync().NewApplicationAsync(applicationId: 999));
    }

    [Fact]
    public void Line_breaks_in_a_pet_name_cannot_add_email_headers()
    {
        var composer = new AdoptionEmailComposer("https://site.example");
        var pet = new Web.Models.Entities.Pet
        {
            Name = "Cat\r\nBcc: someone@example.com", Species = PetSpecies.Cat, AgeMonths = 1, Sex = PetSex.Male,
            Size = PetSize.Small, HealthStatus = "OK", Story = "S", Location = "L", RescuerId = "r",
        };
        var person = new Web.Models.Entities.ApplicationUser { FullName = "A", Email = "a@test.example" };

        var email = composer.Approved(pet, person, person, "/x");

        Assert.DoesNotContain('\n', email.Subject);
        Assert.DoesNotContain('\r', email.Subject);
    }

    [Fact]
    public async Task Verification_emails_are_encoded_and_never_include_document_filenames()
    {
        var adopter = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer, verified: false);
        const string secretIdFile = "secret-id-999.png.enc";
        const string secretCertFile = "secret-cert-888.pdf.enc";

        await using (var db = _database.CreateContext())
        {
            var a = await db.Users.SingleAsync(u => u.Id == adopter.Id);
            a.FullName = Hostile;
            a.TrySubmitValidId(secretIdFile);
            a.TryReviewValidId(_database.Admin.Id, rejectionReason: null, _database.Clock.GetUtcNow());

            var r = await db.Users.SingleAsync(u => u.Id == rescuer.Id);
            r.TrySubmitValidId(secretIdFile);
            r.TryReviewValidId(_database.Admin.Id, rejectionReason: null, _database.Clock.GetUtcNow());
            r.TrySubmitShelterCertificate("Kind\nShelter", secretCertFile);
            await db.SaveChangesAsync();
        }

        Assert.True(await NotifierAsync().VerificationReviewedAsync(adopter.Id, VerificationDocumentType.ValidId, approved: true, rejectionReason: null));
        Assert.True(await NotifierAsync().VerificationReviewedAsync(rescuer.Id, VerificationDocumentType.ValidId, approved: true, rejectionReason: null));
        Assert.True(await NotifierAsync().VerificationReviewedAsync(rescuer.Id, VerificationDocumentType.ShelterCertificate, approved: true, rejectionReason: null));
        Assert.True(await NotifierAsync().VerificationReviewedAsync(adopter.Id, VerificationDocumentType.ValidId, approved: false, Hostile));

        Assert.Equal(4, _sender.Sent.Count);

        var adopterApproved = _sender.Sent[0];
        Assert.Equal("Your identity verification was approved", adopterApproved.Subject);
        Assert.Contains("https://site.example/Pets", adopterApproved.Body);
        Assert.DoesNotContain("<script>", adopterApproved.HtmlBody);

        var rescuerApproved = _sender.Sent[1];
        Assert.Contains("https://site.example/MyPets/Create", rescuerApproved.Body);

        var shelterApproved = _sender.Sent[2];
        Assert.Equal("Your shelter verification was approved", shelterApproved.Subject);
        Assert.Contains("https://site.example/MyPets", shelterApproved.Body);

        var rejected = _sender.Sent[3];
        Assert.Equal("Your valid ID was not approved", rejected.Subject);
        Assert.Contains("https://site.example/Profile", rejected.Body);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;", rejected.HtmlBody);
        Assert.DoesNotContain("<script>", rejected.HtmlBody);

        foreach (var mail in _sender.Sent)
        {
            var combined = $"{mail.Subject}\n{mail.Body}\n{mail.HtmlBody}";
            Assert.DoesNotContain(secretIdFile, combined);
            Assert.DoesNotContain(secretCertFile, combined);
        }
    }

    [Fact]
    public async Task User_and_listing_moderation_emails_notify_with_encoded_reasons_and_only_on_success()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, "Mingming <b>");

        Assert.True(await NotifierAsync().UserModeratedAsync(rescuer.Id, suspended: true, Hostile));
        Assert.True(await NotifierAsync().UserModeratedAsync(rescuer.Id, suspended: false, "Verified appeal"));

        await using (var db = _database.CreateContext())
        {
            var listings = new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, NotifierAsync());
            Assert.Equal(ModerationResult.NotFound, await listings.RemoveAsync(999999, _database.Admin.Id, "Missing"));
            Assert.Equal(ModerationResult.Success, await listings.RemoveAsync(pet.Id, _database.Admin.Id, Hostile));
            Assert.Equal(ModerationResult.Success, await listings.RestoreAsync(pet.Id, _database.Admin.Id, "Fixed"));
            var edit = new ListingEdit(TestDatabase.DetailsOf(await _database.GetPetAsync(pet.Id)), "Note <x>", [], (await _database.GetPetAsync(pet.Id)).RowVersion);
            Assert.Equal(ModerationResult.Success, await listings.EditAsync(pet.Id, _database.Admin.Id, edit, "Clarified bio"));
        }

        Assert.Equal(5, _sender.Sent.Count);

        var suspendedEmail = _sender.Sent[0];
        Assert.Equal("Your account has been suspended", suspendedEmail.Subject);
        Assert.Contains("&lt;script&gt;", suspendedEmail.HtmlBody);
        Assert.DoesNotContain("<script>", suspendedEmail.HtmlBody);

        var reinstatedEmail = _sender.Sent[1];
        Assert.Equal("Your account has been reinstated", reinstatedEmail.Subject);
        Assert.Contains("https://site.example/Account/Login", reinstatedEmail.Body);

        var removedEmail = _sender.Sent[2];
        Assert.Equal("Your listing for Mingming <b> was removed", removedEmail.Subject);
        Assert.Contains("Mingming &lt;b&gt;", removedEmail.HtmlBody);
        Assert.DoesNotContain("<script>", removedEmail.HtmlBody);
        Assert.Contains("https://site.example/MyPets", removedEmail.Body);
        Assert.DoesNotContain($"https://site.example/Pets/Details/{pet.Id}", removedEmail.Body);

        var restoredEmail = _sender.Sent[3];
        Assert.Equal("Your listing for Mingming <b> was restored", restoredEmail.Subject);
        Assert.Contains($"https://site.example/Pets/Details/{pet.Id}", restoredEmail.Body);

        var editedEmail = _sender.Sent[4];
        Assert.Equal("Your listing for Mingming <b> was updated by an administrator", editedEmail.Subject);
        Assert.Contains("Note &lt;x&gt;", editedEmail.HtmlBody);
    }

    [Fact]
    public async Task Admin_actions_succeed_and_persist_even_when_email_sending_throws()
    {
        using var host = new AccountTestHost(_database);
        var member = await host.CreateUserAsync("review-fail@test.example", fullName: "Juan Dela Cruz");
        const string idFile = "abc123.png.enc";
        await using (var db = _database.CreateContext())
        {
            var user = await db.Users.SingleAsync(u => u.Id == member.Id);
            user.EmailConfirmed = true;
            user.TrySubmitValidId(idFile);
            await db.SaveChangesAsync();
        }

        _sender.ExceptionToThrow = new InvalidOperationException("Unexpected mail bug");

        using (var scope = host.Scope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var reviews = new VerificationReviewService(db, users, new StubDocumentStorage(), NotifierAsync(), _database.Clock);

            Assert.Equal(ModerationResult.Conflict, await reviews.ReviewAsync(member.Id, VerificationDocumentType.ValidId, "wrong.enc", _database.Admin.Id, null));
            Assert.Equal(ModerationResult.Success, await reviews.ReviewAsync(member.Id, VerificationDocumentType.ValidId, idFile, _database.Admin.Id, null));

            _sender.ExceptionToThrow = new EmailDeliveryException("SMTP down", new IOException());
            var userMod = new UserModerationService(db, users, NotifierAsync());
            Assert.Equal(ModerationResult.Success, await userMod.SuspendAsync(member.Id, _database.Admin.Id, "Policy"));
            Assert.Equal(ModerationResult.Success, await userMod.ReinstateAsync(member.Id, _database.Admin.Id, "Resolved"));
        }

        await using (var verifyDb = _database.CreateContext())
        {
            var saved = await verifyDb.Users.AsNoTracking().SingleAsync(u => u.Id == member.Id);
            Assert.True(saved.IsVerified);
            Assert.False(saved.IsSuspended);
            Assert.Equal(3, await verifyDb.ModerationLogs.CountAsync(l => l.TargetUserId == member.Id));
        }

        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public void Saved_search_match_email_encodes_hostile_names_and_links_pet_and_alerts()
    {
        var pet = new Pet
        {
            RescuerId = "r1",
            Name = Hostile,
            Species = PetSpecies.Cat,
            AgeMonths = 5,
            Sex = PetSex.Female,
            Size = PetSize.Small,
            HealthStatus = "Vaccinated",
            Story = "Friendly",
            Location = "Cavite",
        };
        var subscriber = new ApplicationUser { Email = "adopter@test.example", FullName = Hostile };

        var email = new AdoptionEmailComposer("https://site.example/").SavedSearchMatch(pet, subscriber, Hostile);

        Assert.DoesNotContain("\r", email.Subject);
        Assert.DoesNotContain("\n", email.Subject);
        Assert.DoesNotContain("<script>", email.HtmlBody);
        Assert.DoesNotContain("href=\"https://evil.example\"", email.HtmlBody);
        Assert.Contains("https://site.example/Pets/Details/0", email.HtmlBody);
        Assert.Contains("https://site.example/SavedAlerts", email.HtmlBody);
    }

    [Fact]
    public void Question_and_update_emails_encode_user_text_and_link_safely()
    {
        var pet = new Pet
        {
            RescuerId = "r1",
            Name = Hostile,
            Species = PetSpecies.Cat,
            AgeMonths = 5,
            Sex = PetSex.Female,
            Size = PetSize.Small,
            HealthStatus = "Vaccinated",
            Story = "Friendly",
            Location = "Cavite",
        };
        var rescuer = new ApplicationUser { Email = "rescuer@test.example", FullName = Hostile };
        var adopter = new ApplicationUser { Email = "adopter@test.example", FullName = Hostile };
        var composer = new AdoptionEmailComposer("https://site.example/");

        var asked = composer.ListingQuestionAsked(pet, rescuer, adopter, Hostile);
        var answered = composer.ListingQuestionAnswered(pet, rescuer, adopter, Hostile, Hostile);
        var updated = composer.AdoptionUpdatePosted(pet, adopter, rescuer, AdoptionMilestone.VetCheckup, Hostile, "/Messages/42");

        foreach (var email in new[] { asked, answered, updated })
        {
            Assert.DoesNotContain("\r", email.Subject);
            Assert.DoesNotContain("\n", email.Subject);
            Assert.DoesNotContain("<script>", email.HtmlBody);
            Assert.DoesNotContain("href=\"https://evil.example\"", email.HtmlBody);
        }

        Assert.Contains("https://site.example/Pets/Details/0#questions", asked.HtmlBody);
        Assert.Contains("https://site.example/Pets/Details/0#questions", answered.HtmlBody);
        Assert.Contains("https://site.example/Messages/42#updates", updated.HtmlBody);
    }

    private async Task<int> ConversationIdAsync(int applicationId)
    {
        await using var db = _database.CreateContext();
        return await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
            db.AdoptionConversations.Where(c => c.AdoptionApplicationId == applicationId).Select(c => c.Id));
    }

    private AdoptionNotifier NotifierAsync() => new(
        _database.CreateContext(),
        _sender,
        Options.Create(new SiteOptions { BaseUrl = "https://site.example/" }),
        NullLogger<AdoptionNotifier>.Instance);

    private async Task<(int PetId, string AdopterId, string RescuerId)> SetUpAsync(string petName = "Mingming", string? adopterName = null)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, petName);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        if (adopterName is not null)
        {
            await using var db = _database.CreateContext();
            var tracked = await db.Users.FindAsync(adopter.Id);
            tracked!.FullName = adopterName;
            await db.SaveChangesAsync();
        }

        return (pet.Id, adopter.Id, rescuer.Id);
    }

    public void Dispose() => _database.Dispose();

    private sealed class CapturingSender : IEmailSender
    {
        public bool Fail { get; set; }

        public Exception? ExceptionToThrow { get; set; }

        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            if (Fail)
            {
                throw new EmailDeliveryException("Down", new IOException());
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class StubDocumentStorage : IVerificationDocumentStorage
    {
        public Task<DocumentSaveResult> SaveAsync(Microsoft.AspNetCore.Http.IFormFile file, VerificationDocumentType type) =>
            throw new NotSupportedException();

        public StoredDocument? Open(string fileName) => null;

        public void Delete(string? fileName)
        {
        }
    }
}

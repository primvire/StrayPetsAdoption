using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Notifications;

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

        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            if (Fail)
            {
                throw new EmailDeliveryException("Down", new IOException());
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}

using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests;

/// <summary>Self-service password change and OTP-confirmed email change.</summary>
public class AccountSettingsTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Changing_password_requires_current_password_and_rotates_security_stamp()
    {
        using var host = new AccountTestHost(_database);
        var user = await ConfirmedMemberAsync(host, "member@test.example");
        var beforeStamp = user.SecurityStamp;

        var bad = await Settings(host).ChangePasswordAsync(user.Id, "WrongPass1!", "NewValidPass2!");
        Assert.False(bad.Succeeded);
        Assert.Contains("incorrect", bad.Errors[0], StringComparison.OrdinalIgnoreCase);

        var ok = await Settings(host).ChangePasswordAsync(user.Id, AccountTestHost.Password, "NewValidPass2!");
        Assert.True(ok.Succeeded);

        using var scope = host.Scope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var reloaded = await users.FindByIdAsync(user.Id);
        Assert.NotEqual(beforeStamp, reloaded!.SecurityStamp);
        Assert.True(await users.CheckPasswordAsync(reloaded, "NewValidPass2!"));
    }

    [Fact]
    public async Task Email_change_requires_password_sends_otp_to_new_email_and_keeps_old_email_until_confirmed()
    {
        using var host = new AccountTestHost(_database);
        var user = await ConfirmedMemberAsync(host, "old@test.example");
        await ConfirmedMemberAsync(host, "taken@test.example");

        var wrongPw = await Settings(host).RequestEmailChangeAsync(user.Id, "Wrong!", "new@test.example");
        Assert.False(wrongPw.Succeeded);

        var taken = await Settings(host).RequestEmailChangeAsync(user.Id, AccountTestHost.Password, "taken@test.example");
        Assert.False(taken.Succeeded);

        var requested = await Settings(host).RequestEmailChangeAsync(user.Id, AccountTestHost.Password, "new@test.example");
        Assert.True(requested.Succeeded);

        // Login email must remain unchanged until OTP is confirmed.
        using (var midScope = host.Scope())
        {
            var users = midScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var pending = await users.FindByIdAsync(user.Id);
            Assert.Equal("old@test.example", pending!.Email);
            Assert.Equal("new@test.example", pending.PendingEmail);
        }

        var otpEmail = Assert.Single(host.SentEmails);
        Assert.Equal("new@test.example", otpEmail.To);
        var code = Regex.Match(otpEmail.Body, @"\b(\d{6})\b").Groups[1].Value;

        // Wrong code fails; valid code switches Email/UserName, stays EmailConfirmed, clears PendingEmail, alerts old email.
        Assert.False((await Settings(host).ConfirmEmailChangeAsync(user.Id, "000000")).Succeeded);
        Assert.True((await Settings(host).ConfirmEmailChangeAsync(user.Id, code)).Succeeded);

        using var checkScope = host.Scope();
        var checkUsers = checkScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var updated = await checkUsers.FindByIdAsync(user.Id);
        Assert.Equal("new@test.example", updated!.Email);
        Assert.Equal("new@test.example", updated.UserName);
        Assert.True(updated.EmailConfirmed);
        Assert.Null(updated.PendingEmail);
        Assert.Contains(host.SentEmails, e => e.To == "old@test.example" && e.Subject.Contains("changed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Delete_account_blocks_admin_cleans_data_files_withdraws_pending_and_anonymizes_user()
    {
        using var host = new AccountTestHost(_database);
        var photos = new TrackingPhotoStorage();
        var docs = new TrackingDocStorage();

        // Admin cannot self-delete.
        Assert.False((await Settings(host, photos, docs).DeleteAccountAsync(_database.Admin.Id, AccountTestHost.Password)).Succeeded);

        var rescuer = await ConfirmedMemberAsync(host, "rescuer-del@test.example", UserRole.Rescuer, verified: false);
        var keeperRescuer = await ConfirmedMemberAsync(host, "keeper-rescuer@test.example", UserRole.Rescuer);
        var adopter = await ConfirmedMemberAsync(host, "adopter-del@test.example", UserRole.Adopter);
        var otherAdopter = await ConfirmedMemberAsync(host, "keeper@test.example", UserRole.Adopter);

        // Give rescuer a listing with no apps (should be hard-deleted), a listing with an application (archived + rejected),
        // an avatar + valid ID, saved pet, and saved alert.
        var cleanPet = await _database.AddPetAsync(rescuer, "CleanPet");
        var historyPet = await _database.AddPetAsync(rescuer, "HistoryPet");
        var otherPet = await _database.AddPetAsync(keeperRescuer, "AdopterWillWithdrawFromThis");
        await using (var setupDb = _database.CreateContext())
        {
            var r = await setupDb.Users.SingleAsync(u => u.Id == rescuer.Id);
            Assert.True(r.TrySubmitValidId("rescuer-id.png", "rescuer-selfie.png"));
            setupDb.UserProfiles.Add(new UserProfile { UserId = rescuer.Id, Bio = "Rescuer bio", AvatarUrl = "/uploads/avatars/r.png" });
            setupDb.SavedPets.Add(SavedPet.Create(rescuer.Id, otherPet.Id, _database.Clock.GetUtcNow()));
            setupDb.SavedSearchAlerts.Add(SavedSearchAlert.FromCriteria(rescuer.Id, new Web.Services.Pets.PetSearchCriteria { Search = "tabby" }, _database.Clock.GetUtcNow()));
            await setupDb.SaveChangesAsync();

            Assert.Equal(ApplyResult.Success, await _database.Applications(setupDb).ApplyAsync(historyPet.Id, otherAdopter.Id, Samples.Application));
            Assert.Equal(ApplyResult.Success, await _database.Applications(setupDb).ApplyAsync(otherPet.Id, adopter.Id, Samples.Application));
        }

        // Wrong password refused.
        Assert.False((await Settings(host, photos, docs).DeleteAccountAsync(rescuer.Id, "Wrong!")).Succeeded);

        // Rescuer deletes account.
        var deletedRescuer = await Settings(host, photos, docs).DeleteAccountAsync(rescuer.Id, AccountTestHost.Password);
        Assert.True(deletedRescuer.Succeeded);

        // Adopter deletes account (withdrawing their pending application on otherPet).
        var deletedAdopter = await Settings(host, photos, docs).DeleteAccountAsync(adopter.Id, AccountTestHost.Password);
        Assert.True(deletedAdopter.Succeeded);

        Assert.Contains("/uploads/avatars/r.png", photos.Deleted);
        Assert.Contains("rescuer-id.png", docs.Deleted);
        Assert.Contains("rescuer-selfie.png", docs.Deleted);
        Assert.Single(_database.Notifier.Rejections);

        await using var checkDb = _database.CreateContext();
        Assert.Null(await checkDb.Pets.IncludingRemovedPets().SingleOrDefaultAsync(p => p.Id == cleanPet.Id));
        var archivedHistory = await checkDb.Pets.IncludingRemovedPets().SingleAsync(p => p.Id == historyPet.Id);
        Assert.True(archivedHistory.IsArchived);
        var syncedOtherPet = await checkDb.Pets.IncludingRemovedPets().SingleAsync(p => p.Id == otherPet.Id);
        Assert.Equal(PetStatus.Available, syncedOtherPet.Status);

        Assert.Empty(await checkDb.SavedPets.IncludingRemovedPets().Where(s => s.UserId == rescuer.Id).ToListAsync());
        Assert.Empty(await checkDb.SavedSearchAlerts.Where(a => a.UserId == rescuer.Id).ToListAsync());
        Assert.Null(await checkDb.UserProfiles.SingleOrDefaultAsync(p => p.UserId == rescuer.Id));

        var anonymized = await checkDb.Users.SingleAsync(u => u.Id == rescuer.Id);
        Assert.Equal("Deleted User", anonymized.FullName);
        Assert.Null(anonymized.PasswordHash);
        Assert.Null(anonymized.ValidIdFileName);
        Assert.True(anonymized.IsSuspended);
        Assert.False(anonymized.EmailConfirmed);

        // Old email is freed for fresh lookup.
        using var scope = host.Scope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("rescuer-del@test.example"));
    }

    private AccountSettingsService Settings(AccountTestHost host, IPhotoStorage? photos = null, IVerificationDocumentStorage? docs = null)
    {
        var provider = host.Scope().ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var codes = new VerificationCodeService(db, new SixDigitCodeGenerator(), new PasswordHasher<ApplicationUser>(), _database.Clock);
        return new AccountSettingsService(
            db,
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            codes,
            new SenderAdapter(host.SentEmails),
            _database.Clock,
            NullLogger<AccountSettingsService>.Instance,
            photos,
            docs,
            _database.Notifier);
    }

    private async Task<ApplicationUser> ConfirmedMemberAsync(AccountTestHost host, string email, UserRole role = UserRole.Adopter, bool verified = true)
    {
        var user = await host.CreateUserAsync(email);
        using var scope = host.Scope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var tracked = await users.FindByIdAsync(user.Id);
        tracked!.EmailConfirmed = true;
        tracked.Role = role;
        if (verified)
        {
            tracked.TrySubmitValidId("id.png");
            tracked.TryReviewValidId(_database.Admin.Id, rejectionReason: null, _database.Clock.GetUtcNow());
        }
        await users.UpdateAsync(tracked);
        return tracked;
    }

    public void Dispose() => _database.Dispose();

    private sealed class SenderAdapter(List<EmailMessage> sent) : IEmailSender
    {
        public Task SendAsync(EmailMessage message)
        {
            sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class TrackingPhotoStorage : IPhotoStorage
    {
        public List<string> Deleted { get; } = [];
        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category) => throw new NotSupportedException();
        public void Delete(string? url) { if (url is not null) Deleted.Add(url); }
        public string? PrivateFilePath(string? url) => null;
    }

    private sealed class TrackingDocStorage : IVerificationDocumentStorage
    {
        public List<string> Deleted { get; } = [];
        public Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type) => throw new NotSupportedException();
        public StoredDocument? Open(string fileName) => null;
        public void Delete(string? fileName) { if (fileName is not null) Deleted.Add(fileName); }
    }
}

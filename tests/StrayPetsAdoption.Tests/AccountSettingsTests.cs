using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Email;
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

    private AccountSettingsService Settings(AccountTestHost host)
    {
        var provider = host.Scope().ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var codes = new VerificationCodeService(db, new SixDigitCodeGenerator(), new PasswordHasher<ApplicationUser>(), _database.Clock);
        return new AccountSettingsService(
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            codes,
            new SenderAdapter(host.SentEmails),
            _database.Clock,
            NullLogger<AccountSettingsService>.Instance);
    }

    private static async Task<ApplicationUser> ConfirmedMemberAsync(AccountTestHost host, string email)
    {
        var user = await host.CreateUserAsync(email);
        using var scope = host.Scope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var tracked = await users.FindByIdAsync(user.Id);
        tracked!.EmailConfirmed = true;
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
}

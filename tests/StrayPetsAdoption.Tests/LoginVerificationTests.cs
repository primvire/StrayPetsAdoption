using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Tests;

/// <summary>Registration sends a code at once; login tells unknown emails apart and re-sends codes to unverified accounts.</summary>
public class LoginVerificationTests : IDisposable
{
    private const string Password = AccountTestHost.Password;

    private readonly TestDatabase _database = new();
    private readonly AccountTestHost _host;

    public LoginVerificationTests() => _host = new AccountTestHost(_database);

    private List<EmailMessage> Emails => _host.SentEmails;

    [Fact]
    public async Task Registration_sends_a_verification_code_at_once()
    {
        var result = await _host.Accounts().RegisterAsync(AccountTestHost.Registration("new@test.example"));

        Assert.True(result.Succeeded);
        Assert.True(result.EmailSent);
        var email = Assert.Single(Emails);
        Assert.Equal("new@test.example", email.To);
        Assert.Equal("Verify your email address", email.Subject);
    }

    [Fact]
    public async Task Unknown_email_is_reported_and_nothing_is_sent()
    {
        Assert.Equal(LoginResult.AccountNotFound, await _host.Accounts().LoginAsync("nobody@test.example", Password, rememberMe: false));
        Assert.Empty(Emails);
    }

    [Fact]
    public async Task Unverified_login_sends_a_new_code_that_replaces_the_old_one()
    {
        var user = await _host.CreateUserAsync("late@test.example");
        await _host.Accounts().ResendVerificationCodeAsync(user.Email!);
        var oldCode = CodeIn(Emails[^1]);

        _database.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(LoginResult.VerificationCodeSent, await _host.Accounts().LoginAsync(user.Email!, Password, rememberMe: false));

        var newCode = CodeIn(Emails[^1]);
        Assert.Equal(2, Emails.Count);
        if (oldCode != newCode)
        {
            Assert.False(await _host.Accounts().VerifyEmailAsync(user.Email!, oldCode));
        }

        Assert.True(await _host.Accounts().VerifyEmailAsync(user.Email!, newCode));
    }

    [Fact]
    public async Task Unverified_login_within_the_cooldown_sends_nothing_and_keeps_the_last_code()
    {
        var user = await _host.CreateUserAsync("quick@test.example");
        await _host.Accounts().ResendVerificationCodeAsync(user.Email!);
        var code = CodeIn(Assert.Single(Emails));

        Assert.Equal(LoginResult.EmailNotConfirmed, await _host.Accounts().LoginAsync(user.Email!, Password, rememberMe: false));

        Assert.Single(Emails);
        Assert.True(await _host.Accounts().VerifyEmailAsync(user.Email!, code));
    }

    [Fact]
    public async Task Unverified_login_with_a_wrong_password_sends_nothing()
    {
        var user = await _host.CreateUserAsync("guess@test.example");

        Assert.Equal(LoginResult.InvalidCredentials, await _host.Accounts().LoginAsync(user.Email!, "Wrong-123!", rememberMe: false));
        Assert.Empty(Emails);
    }

    [Fact]
    public async Task Suspended_unverified_account_gets_no_code()
    {
        var user = await _host.CreateUserAsync("blocked@test.example", suspended: true);

        Assert.Equal(LoginResult.Suspended, await _host.Accounts().LoginAsync(user.Email!, Password, rememberMe: false));
        Assert.Empty(Emails);
    }

    private static string CodeIn(EmailMessage message) =>
        System.Text.RegularExpressions.Regex.Match(message.Body, "[0-9]{6}").Value;

    public void Dispose()
    {
        _host.Dispose();
        _database.Dispose();
    }
}

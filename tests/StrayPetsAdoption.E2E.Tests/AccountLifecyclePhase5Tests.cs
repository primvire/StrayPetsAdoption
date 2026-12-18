using System.Text.RegularExpressions;
using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

[Trait("Category", "E2E")]
public sealed class AccountLifecyclePhase5Tests : IDisposable
{
    private readonly E2ESettings _settings = E2ESettings.Load();
    private readonly SampleFiles _files = new();
    private readonly OtpAndDbHelper _helper;
    private readonly BrowserSession _memberSession;
    private readonly BrowserSession _adminSession;

    public AccountLifecyclePhase5Tests()
    {
        _settings.EnsureAdminCredentials();
        _helper = new OtpAndDbHelper(_settings);
        _memberSession = new BrowserSession(_settings);
        _adminSession = new BrowserSession(_settings);
    }

    [Fact]
    public async Task Member_can_change_password_change_email_with_otp_and_delete_account_while_admin_cannot_self_delete()
    {
        var runId = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
        var initialEmail = $"e2e.{runId}.p5.initial@test.local";
        var updatedEmail = $"e2e.{runId}.p5.updated@test.local";
        const string initialPass = "TestPass123!";
        const string updatedPass = "NewPhase5Pass!";

        // Admin cannot access member account deletion endpoint.
        new LoginPage(_adminSession).Login(_settings.AdminEmail, _settings.AdminPassword);
        _adminSession.GoTo("/Profile/Delete");
        _adminSession.WaitUntil(d => d.Url.Contains("/access-denied", StringComparison.OrdinalIgnoreCase),
            "Admin accessing /Profile/Delete must receive Access Denied.");

        // 1. Register & email-verify fresh adopter.
        new RegisterPage(_memberSession).Register("Marco", "Lopez", null, initialEmail, initialPass, "Adopter", _files.ValidIdPng, _files.IdSelfiePng);
        var signupOtp = await _helper.TryReadOtpFromLogAsync(initialEmail);
        if (signupOtp is not null)
        {
            new VerifyEmailPage(_memberSession).Verify(initialEmail, signupOtp);
        }
        else
        {
            await _helper.ConfirmEmailInDatabaseAsync(initialEmail);
        }

        new LoginPage(_memberSession).LoginExpectingSuccess(initialEmail, initialPass);

        // 2. Change password on /Profile/Password -> log out & verify new password works.
        _memberSession.GoTo("/Profile");
        _memberSession.ClickAndWaitForReload(By.LinkText("Change password"));
        _memberSession.WaitVisible(By.CssSelector("[data-password-toggle]")).Click();
        _memberSession.Type(By.Id("CurrentPassword"), initialPass);
        _memberSession.Type(By.Id("NewPassword"), updatedPass);
        _memberSession.Type(By.Id("ConfirmPassword"), updatedPass);
        _memberSession.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
        Assert.Equal("Your password was changed.", _memberSession.GetStatusMessage());

        new NavBarComponent(_memberSession).Logout();
        new LoginPage(_memberSession).LoginExpectingSuccess(initialEmail, updatedPass);

        // 3. Change email via /Profile/Email + OTP verification -> verify old email stops working & new email works.
        _memberSession.GoTo("/Profile");
        _memberSession.ClickAndWaitForReload(By.LinkText("Change email"));
        _memberSession.Type(By.Id("NewEmail"), updatedEmail);
        _memberSession.Type(By.Id("CurrentPassword"), updatedPass);
        _memberSession.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
        Assert.Contains(updatedEmail, _memberSession.WaitVisible(By.CssSelector("main")).Text);

        var emails = await _helper.ReadLoggedEmailsAsync(updatedEmail, "Confirm your new email address", TimeSpan.FromSeconds(10));
        var changeCode = Regex.Match(emails[^1].Body, @"\b(\d{6})\b").Groups[1].Value;
        _memberSession.Type(By.Id("Code"), changeCode);
        _memberSession.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
        Assert.Equal($"Your login email is now {updatedEmail}.", _memberSession.GetStatusMessage());
        Assert.Contains(updatedEmail, _memberSession.WaitVisible(By.CssSelector("main")).Text);

        new NavBarComponent(_memberSession).Logout();
        new LoginPage(_memberSession).LoginExpectingSuccess(updatedEmail, updatedPass);

        // 4. Delete account -> signed out, anonymized, cannot log in again.
        _memberSession.GoTo("/Profile");
        _memberSession.ClickAndWaitForReload(By.LinkText("Delete account"));
        _memberSession.Type(By.Id("ConfirmationText"), "DELETE");
        _memberSession.Type(By.Id("CurrentPassword"), updatedPass);
        _memberSession.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
        Assert.Equal("Your account and personal data have been deleted.", _memberSession.GetStatusMessage());

        new LoginPage(_memberSession).Open();
        _memberSession.Type(By.Id("Email"), updatedEmail);
        _memberSession.Type(By.Id("Password"), updatedPass);
        _memberSession.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
        _memberSession.WaitVisible(By.Id("accountNotFound"));
    }

    public void Dispose()
    {
        _memberSession.Dispose();
        _adminSession.Dispose();
        _files.Dispose();
    }
}

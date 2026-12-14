using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run identities for Section 6:
/// Password reset (PWD-01..PWD-12).
/// </summary>
public sealed class PasswordResetWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession PrimarySession { get; }
    public BrowserSession SecondSession { get; }
    public BrowserSession AdminSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string InitialPassword => "TestPass123!";
    public string NewPassword => "NewResetPass123!";
    public string UnlockedPassword => "UnlockedPass123!";

    public TestAccount Adopter1 { get; }
    public TestAccount UnverifiedUser { get; }
    public TestAccount LockedUser { get; }
    public TestAccount LimitsUser { get; }
    public TestAccount SuspendedUser { get; }

    public PasswordResetWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        PrimarySession = new BrowserSession(Settings);
        SecondSession = new BrowserSession(Settings);
        AdminSession = new BrowserSession(Settings);

        Adopter1 = new("Carlos", "Reyes", null, $"e2e.{RunId}.pwd.adopter1@test.local", "Adopter");
        UnverifiedUser = new("Lorna", "Unverified", null, $"e2e.{RunId}.pwd.unverified@test.local", "Adopter");
        LockedUser = new("Marco", "Locked", null, $"e2e.{RunId}.pwd.locked@test.local", "Adopter");
        LimitsUser = new("Sofia", "Limits", null, $"e2e.{RunId}.pwd.limits@test.local", "Adopter");
        SuspendedUser = new("Dante", "Suspended", null, $"e2e.{RunId}.pwd.suspended@test.local", "Adopter");
    }

    public async Task RegisterAccountAsync(BrowserSession session, TestAccount account, bool confirmEmail)
    {
        new RegisterPage(session).Register(
            account.GivenName,
            account.Surname,
            account.Suffix,
            account.Email,
            InitialPassword,
            account.Role,
            Files.ValidIdPng);

        if (!confirmEmail)
        {
            return;
        }

        var otp = await Helper.TryReadOtpFromLogAsync(account.Email);
        if (otp is not null)
        {
            new VerifyEmailPage(session).Verify(account.Email, otp);
        }
        else
        {
            await Helper.ConfirmEmailInDatabaseAsync(account.Email);
        }
    }

    public void Dispose()
    {
        PrimarySession.Dispose();
        SecondSession.Dispose();
        AdminSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class PasswordResetTests(PasswordResetWorkflowFixture fixture)
    : IClassFixture<PasswordResetWorkflowFixture>
{
    private const string GenericForgotMessage =
        "If the account can be reset, a 6-digit code is on its way. Wait a minute between requests (up to 5 per hour).";

    [Fact, TestPriority(1)]
    public async Task Step01_ForgotResetFlow_And_SessionInvalidation_PWD01_To_PWD09()
    {
        await fixture.RegisterAccountAsync(fixture.PrimarySession, fixture.Adopter1, confirmEmail: true);
        await fixture.RegisterAccountAsync(fixture.PrimarySession, fixture.UnverifiedUser, confirmEmail: false);

        // PWD-01: Sign in as Adopter 1 in a second browser and leave it open.
        fixture.SecondSession.ClearSession();
        new LoginPage(fixture.SecondSession).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.InitialPassword);
        fixture.SecondSession.WaitVisible(By.CssSelector("a.topnav-link[href*='/AdoptionApplications']"));

        // In the first browser, choose Forgot password? and request a reset code.
        fixture.PrimarySession.ClearSession();
        var verifyPage = new LoginPage(fixture.PrimarySession)
            .ClickForgotPassword()
            .RequestCode(fixture.Adopter1.Email);

        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());

        var adopterStats = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.Adopter1.Email);
        Assert.Equal(1, adopterStats.TotalCount);
        Assert.Equal(1, adopterStats.UnusedCount);

        if (await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            var sentEmails = await fixture.Helper.ReadLoggedEmailsAsync(fixture.Adopter1.Email, "Reset your password");
            Assert.NotEmpty(sentEmails);
            var pwd01EmailShot = RetestRecorder.CaptureTextInNewTab(fixture.PrimarySession, 6, "PWD-01", "ResetCodeEmailLogged",
                $"Subject: {sentEmails[^1].Subject}", $"To: {sentEmails[^1].To}\n\n{sentEmails[^1].Body}");
            RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-01", "ResetCodeRequestedVerifyPage",
                "Forgot password sent 6-digit reset code while second browser remained logged in.",
                pwd01EmailShot);
        }
        else
        {
            RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-01", "ResetCodeRequestedVerifyPage",
                "Forgot password created reset code and opened VerifyCode page while second browser remained logged in.");
        }

        // PWD-02: Repeat for an unknown email and an unverified account. Same message; no code is sent.
        var unknownEmail = $"e2e.{fixture.RunId}.doesnotexist@test.local";
        new ForgotPasswordPage(fixture.PrimarySession).RequestCode(unknownEmail);
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        Assert.Equal(0, (await fixture.Helper.GetPasswordResetCodeStatsAsync(unknownEmail)).TotalCount);
        var pwd02UnknownShot = RetestRecorder.Capture(fixture.PrimarySession, 6, "PWD-02", "UnknownEmailGenericMessage");

        new ForgotPasswordPage(fixture.PrimarySession).RequestCode(fixture.UnverifiedUser.Email);
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        Assert.Equal(0, (await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.UnverifiedUser.Email)).TotalCount);

        if (await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            Assert.Empty(await fixture.Helper.ReadLoggedEmailsAsync(unknownEmail, "Reset your password", TimeSpan.FromMilliseconds(500)));
            Assert.Empty(await fixture.Helper.ReadLoggedEmailsAsync(fixture.UnverifiedUser.Email, "Reset your password", TimeSpan.FromMilliseconds(500)));
        }
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-02", "UnverifiedAccountGenericNoCode",
            "Unknown email and unverified account showed the same generic message and issued zero reset codes.",
            pwd02UnknownShot);

        // Resolve real reset code for Adopter1 (from log in dev-fallback mode, or seeded hash in SMTP mode).
        var realCode = await fixture.Helper.ResolveOrSeedPasswordResetCodeAsync(fixture.Adopter1.Email, "246810");
        var wrongCode = realCode == "000000" ? "999999" : "000000";

        // PWD-03: Enter a wrong code. "The code is invalid or has expired."
        verifyPage.Open();
        var wrongCodeError = verifyPage.SubmitCodeExpectingError(fixture.Adopter1.Email, wrongCode);
        Assert.Contains("The code is invalid or has expired.", wrongCodeError);
        Assert.Contains("/Password/VerifyCode", fixture.PrimarySession.Driver.Url, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-03", "WrongResetCodeRefused",
            $"Wrong reset code '{wrongCode}' refused with '{wrongCodeError}'.");

        // PWD-04: Open /Password/Reset in a fresh private window -> sent back to Forgot password.
        using (var freshWindow = new BrowserSession(fixture.Settings))
        {
            freshWindow.GoTo("/Password/Reset");
            freshWindow.WaitUntil(
                d => d.Url.Contains("/Password/Forgot", StringComparison.OrdinalIgnoreCase),
                "Expected /Password/Reset without active reset session to redirect to /Password/Forgot");
            RetestRecorder.RecordPassed(freshWindow, 6, "PWD-04", "DirectResetRedirectsForgot",
                "Opening /Password/Reset without verified code session redirected to /Password/Forgot.");
        }

        // PWD-05: Enter the correct code, then try a weak password and mismatched ones. Both refused.
        var resetPage = verifyPage.SubmitCodeExpectingSuccess(fixture.Adopter1.Email, realCode);

        var shortPasswordError = resetPage.SubmitExpectingFailure("Ab1!", "Ab1!");
        Assert.False(string.IsNullOrWhiteSpace(shortPasswordError));
        Assert.Contains("/Password/Reset", fixture.PrimarySession.Driver.Url, StringComparison.OrdinalIgnoreCase);

        var weakPolicyError = resetPage.SubmitExpectingFailure("abcdefgh", "abcdefgh", expectServerPost: true);
        Assert.False(string.IsNullOrWhiteSpace(weakPolicyError));
        Assert.Contains("/Password/Reset", fixture.PrimarySession.Driver.Url, StringComparison.OrdinalIgnoreCase);
        var pwd05WeakShot = RetestRecorder.Capture(fixture.PrimarySession, 6, "PWD-05", "WeakPasswordRefused");

        var mismatchError = resetPage.SubmitExpectingFailure(fixture.NewPassword, "MismatchPass123!");
        Assert.Contains("The passwords do not match.", mismatchError);
        Assert.Contains("/Password/Reset", fixture.PrimarySession.Driver.Url, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-05", "MismatchedPasswordsRefused",
            $"Weak ('{weakPolicyError}') and mismatched ('{mismatchError}') passwords were both refused on Reset.",
            pwd05WeakShot);

        // PWD-06: Choose a valid new password -> "Your password was changed. You can now log in."
        resetPage.SubmitExpectingSuccess(fixture.NewPassword, fixture.NewPassword);
        Assert.Contains("Your password was changed. You can now log in.", fixture.PrimarySession.GetStatusMessage());
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-06", "PasswordChangedBannerShown",
            "Setting a valid new password redirected to Login with 'Your password was changed. You can now log in.'.");

        // PWD-07: Click anything in the second browser -> old session has ended.
        fixture.SecondSession.ClickAndWaitForReload(By.CssSelector("a.topnav-link[href*='/AdoptionApplications']"));
        fixture.SecondSession.WaitUntil(
            d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            "Expected second browser session to be signed out and redirected to /Account/Login after password reset");
        Assert.Empty(fixture.SecondSession.Driver.FindElements(By.CssSelector("button.account-btn")));
        RetestRecorder.RecordPassed(fixture.SecondSession, 6, "PWD-07", "SecondBrowserSessionEnded",
            "Existing logged-in second browser session was invalidated on next click after password reset.");

        // PWD-08: Log in with old password ("Invalid email or password."), then new password (works).
        var loginPage = new LoginPage(fixture.PrimarySession);
        var oldPassError = loginPage.LoginExpectingError(fixture.Adopter1.Email, fixture.InitialPassword);
        Assert.Contains("Invalid email or password.", oldPassError);
        var pwd08OldErrShot = RetestRecorder.Capture(fixture.PrimarySession, 6, "PWD-08", "OldPasswordRejected");

        loginPage.LoginExpectingSuccess(fixture.Adopter1.Email, fixture.NewPassword);
        fixture.PrimarySession.WaitVisible(By.CssSelector("button.account-btn"));
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-08", "NewPasswordLoginSucceeded",
            "Old password refused ('Invalid email or password.'); new password logged in successfully.",
            pwd08OldErrShot);

        // PWD-09: Use the same reset code again -> refused.
        fixture.PrimarySession.ClearSession();
        var replayPage = new VerifyResetCodePage(fixture.PrimarySession);
        replayPage.Open();
        var replayError = replayPage.SubmitCodeExpectingError(fixture.Adopter1.Email, realCode);
        Assert.Contains("The code is invalid or has expired.", replayError);
        Assert.Contains("/Password/VerifyCode", fixture.PrimarySession.Driver.Url, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-09", "UsedResetCodeReplayRefused",
            $"Replaying used reset code refused with '{replayError}'.");
    }

    [Fact, TestPriority(2)]
    public async Task Step02_LockoutClearedByReset_And_SuspendedAccount_PWD10_PWD12()
    {
        fixture.PrimarySession.ClearSession();
        await fixture.RegisterAccountAsync(fixture.PrimarySession, fixture.LockedUser, confirmEmail: true);
        await fixture.RegisterAccountAsync(fixture.PrimarySession, fixture.SuspendedUser, confirmEmail: true);

        // PWD-12: Request a reset for a suspended account -> same message; no code is sent.
        fixture.AdminSession.ClearSession();
        new LoginPage(fixture.AdminSession).LoginExpectingSuccess(
            fixture.Settings.AdminEmail!,
            fixture.Settings.AdminPassword!);
        new AdminUsersPage(fixture.AdminSession).SuspendByEmail(
            fixture.SuspendedUser.Email,
            "E2E suspension check for PWD-12");

        fixture.PrimarySession.ClearSession();
        new ForgotPasswordPage(fixture.PrimarySession).RequestCode(fixture.SuspendedUser.Email);
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        Assert.Equal(0, (await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.SuspendedUser.Email)).TotalCount);

        if (await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            Assert.Empty(await fixture.Helper.ReadLoggedEmailsAsync(
                fixture.SuspendedUser.Email,
                "Reset your password",
                TimeSpan.FromMilliseconds(500)));
        }
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-12", "SuspendedResetGenericNoCode",
            "Reset request for suspended user showed generic message and created/sent 0 codes.");

        // PWD-10: Lock an account with 5 wrong passwords, then reset its password -> login works immediately.
        fixture.PrimarySession.ClearSession();
        var loginPage = new LoginPage(fixture.PrimarySession);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var err = loginPage.LoginExpectingError(fixture.LockedUser.Email, "WrongPassword1!");
            Assert.Contains("Invalid email or password.", err);
        }

        var lockoutErr = loginPage.LoginExpectingError(fixture.LockedUser.Email, fixture.InitialPassword);
        Assert.Contains("Too many failed attempts. Try again later.", lockoutErr);
        var pwd10LockedShot = RetestRecorder.Capture(fixture.PrimarySession, 6, "PWD-10", "LockedAccountBeforeReset");

        var verifyPage = new ForgotPasswordPage(fixture.PrimarySession).RequestCode(fixture.LockedUser.Email);
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());

        var lockedResetCode = await fixture.Helper.ResolveOrSeedPasswordResetCodeAsync(fixture.LockedUser.Email, "357913");
        verifyPage
            .SubmitCodeExpectingSuccess(fixture.LockedUser.Email, lockedResetCode)
            .SubmitExpectingSuccess(fixture.UnlockedPassword, fixture.UnlockedPassword);

        Assert.Contains("Your password was changed. You can now log in.", fixture.PrimarySession.GetStatusMessage());

        // Login with the new password must work immediately (lockout cleared by reset).
        loginPage.LoginExpectingSuccess(fixture.LockedUser.Email, fixture.UnlockedPassword);
        fixture.PrimarySession.WaitVisible(By.CssSelector("button.account-btn"));
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-10", "LockoutClearedImmediatelyAfterReset",
            "5 wrong attempts locked user ('Too many failed attempts. Try again later.'); resetting password immediately cleared lockout for login.",
            pwd10LockedShot);
    }

    [Fact, TestPriority(3)]
    public async Task Step03_CodeLimits_Cooldown_Attempts_Expiry_HourlyCap_PWD11()
    {
        fixture.PrimarySession.ClearSession();
        await fixture.RegisterAccountAsync(fixture.PrimarySession, fixture.LimitsUser, confirmEmail: true);

        // 1. Resend cooldown (1 minute)
        var verifyPage = new ForgotPasswordPage(fixture.PrimarySession).RequestCode(fixture.LimitsUser.Email);
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());

        var statsAfterFirst = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(1, statsAfterFirst.TotalCount);
        Assert.Equal(1, statsAfterFirst.UnusedCount);

        // Resend immediately inside the 1-minute cooldown: UI message stays identical, no 2nd code issued.
        verifyPage.ClickResendCode();
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        var statsInsideCooldown = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(1, statsInsideCooldown.TotalCount);

        // Advance past the 1-minute cooldown -> resend now issues code #2.
        await fixture.Helper.ShiftPasswordResetCodeTimestampsAsync(fixture.LimitsUser.Email, createdShiftSeconds: -65);
        verifyPage.ClickResendCode();
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        var statsAfterCooldown = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(2, statsAfterCooldown.TotalCount);
        Assert.Equal(1, statsAfterCooldown.UnusedCount);

        // 2. 5 wrong attempts exhaust the current code so even the right code is refused on attempt 6.
        var code2 = await fixture.Helper.ResolveOrSeedPasswordResetCodeAsync(fixture.LimitsUser.Email, "481516");
        var wrongCode = code2 == "111111" ? "222222" : "111111";
        for (var i = 1; i <= 5; i++)
        {
            var err = verifyPage.SubmitCodeExpectingError(fixture.LimitsUser.Email, wrongCode);
            Assert.Contains("The code is invalid or has expired.", err);
        }

        var statsAfter5Wrong = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(5, statsAfter5Wrong.LatestAttemptCount);

        var sixthAttemptErr = verifyPage.SubmitCodeExpectingError(fixture.LimitsUser.Email, code2);
        Assert.Contains("The code is invalid or has expired.", sixthAttemptErr);

        // 3. 10-minute expiry: issue code #3, verify 10-min lifetime in DB, expire it, and verify refusal.
        await fixture.Helper.ShiftPasswordResetCodeTimestampsAsync(fixture.LimitsUser.Email, createdShiftSeconds: -70);
        verifyPage.ClickResendCode();
        var statsCode3 = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(3, statsCode3.TotalCount);
        Assert.NotNull(statsCode3.LatestCreatedAt);
        Assert.NotNull(statsCode3.LatestExpiresAt);
        var lifetimeMinutes = (statsCode3.LatestExpiresAt!.Value - statsCode3.LatestCreatedAt!.Value).TotalMinutes;
        Assert.InRange(lifetimeMinutes, 9.9, 10.1);

        var code3 = await fixture.Helper.ResolveOrSeedPasswordResetCodeAsync(fixture.LimitsUser.Email, "592653");
        await fixture.Helper.ShiftPasswordResetCodeTimestampsAsync(
            fixture.LimitsUser.Email,
            createdShiftSeconds: -660,
            expiresShiftSeconds: -660);

        var expiredErr = verifyPage.SubmitCodeExpectingError(fixture.LimitsUser.Email, code3);
        Assert.Contains("The code is invalid or has expired.", expiredErr);

        // 4. 5 codes per hour cap: issue code #4 and code #5 (with cooldown satisfied), then 6th is blocked.
        verifyPage.ClickResendCode();
        var statsCode4 = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(4, statsCode4.TotalCount);

        await fixture.Helper.ShiftPasswordResetCodeTimestampsAsync(fixture.LimitsUser.Email, createdShiftSeconds: -70);
        verifyPage.ClickResendCode();
        var statsCode5 = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(5, statsCode5.TotalCount);

        await fixture.Helper.ShiftPasswordResetCodeTimestampsAsync(fixture.LimitsUser.Email, createdShiftSeconds: -70);
        verifyPage.ClickResendCode();
        Assert.Contains(GenericForgotMessage, fixture.PrimarySession.GetStatusMessage());
        var statsAfterCap = await fixture.Helper.GetPasswordResetCodeStatsAsync(fixture.LimitsUser.Email);
        Assert.Equal(5, statsAfterCap.TotalCount);
        Assert.Equal(1, statsAfterCap.UnusedCount);
        RetestRecorder.RecordPassed(fixture.PrimarySession, 6, "PWD-11", "CooldownAttemptsExpiryHourlyCap",
            "Verified 1-minute cooldown, 5 wrong attempt lockout, 10-minute code expiry, and 5-codes/hour cap.",
            Array.Empty<string>());
    }
}

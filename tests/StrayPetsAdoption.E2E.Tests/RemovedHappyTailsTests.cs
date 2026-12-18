using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Section 13: Removed Happy Tails (RMV-01..RMV-03).
/// Reuses existing verified accounts when available; creates temporary ones only if none exist.
/// </summary>
public sealed class RemovedHappyTailsFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession RescuerSession { get; }
    public BrowserSession AdopterSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";
    public TestAccount Rescuer { get; private set; } = default!;
    public TestAccount Adopter { get; private set; } = default!;
    public string PetName { get; }
    public int PetId { get; set; }

    public RemovedHappyTailsFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        RescuerSession = new BrowserSession(Settings);
        AdopterSession = new BrowserSession(Settings);
        PetName = $"RmvCheck {RunId}";
    }

    public async Task EnsureAccountsAsync()
    {
        async Task<TestAccount> ResolveOrCreateAsync(string role, string given, string surname, string fallbackEmail)
        {
            var existing = await Helper.FindReusableVerifiedMemberAsync(role);
            if (existing is not null)
            {
                return new TestAccount(existing.GivenName, existing.Surname, existing.Suffix, existing.Email, existing.Role, existing.ShelterName);
            }

            var acc = new TestAccount(given, surname, null, fallbackEmail, role);
            using var setupSession = new BrowserSession(Settings);
            new RegisterPage(setupSession).Register(acc.GivenName, acc.Surname, acc.Suffix, acc.Email, Password, acc.Role, Files.ValidIdPng, Files.IdSelfiePng);
            var otp = await Helper.TryReadOtpFromLogAsync(acc.Email);
            if (otp is not null)
            {
                new VerifyEmailPage(setupSession).Verify(acc.Email, otp);
            }
            else
            {
                await Helper.ConfirmEmailInDatabaseAsync(acc.Email);
            }

            new LoginPage(AdminSession).LoginExpectingSuccess(Settings.AdminEmail, Settings.AdminPassword);
            new AdminVerificationsPage(AdminSession).OpenReviewForEmail(acc.Email);
            new AdminReviewPage(AdminSession).ApproveDocument("ValidId");
            return acc;
        }

        Rescuer = await ResolveOrCreateAsync("Rescuer", "Ramon", "Ramos", $"e2e.{RunId}.rmv.rescuer@test.local");
        Adopter = await ResolveOrCreateAsync("Adopter", "Carla", "Lim", $"e2e.{RunId}.rmv.adopter@test.local");

        new LoginPage(AdminSession).LoginExpectingSuccess(Settings.AdminEmail, Settings.AdminPassword);
        new LoginPage(RescuerSession).LoginExpectingSuccess(Rescuer.Email, Password);
        new LoginPage(AdopterSession).LoginExpectingSuccess(Adopter.Email, Password);

        PetId = new PetCreatePage(RescuerSession).CreatePet(
            PetName, "Cat", "Puspin", 8, "Female", "Small", "Healthy",
            "Checking approval email & UI for RMV-01..03.", Files.PetJpg);
    }

    public void Dispose()
    {
        AdminSession.Dispose();
        RescuerSession.Dispose();
        AdopterSession.Dispose();
        Files.Dispose();
    }
}

[Trait("Category", "E2E")]
public sealed class RemovedHappyTailsTests(RemovedHappyTailsFixture fixture) : IClassFixture<RemovedHappyTailsFixture>
{
    [Fact]
    public async Task Verify_HappyTails_Completely_Removed_RMV01_To_RMV03()
    {
        await fixture.EnsureAccountsAsync();

        // Approve an application first so RMV-01 can check My applications (approved row) + adoption chat, and RMV-03 checks approval email.
        new ApplyPage(fixture.AdopterSession).SubmitApplication(fixture.PetId, "RMV-01 and RMV-03 verification.");
        var reviews = new ApplicationReviewsPage(fixture.RescuerSession);
        reviews.Open(fixture.PetId);
        reviews.ApproveForApplicant(fixture.Adopter.FullName);

        // RMV-01: Menu, footer, How to adopt, About, My applications (approved row), and adoption chat contain no Happy Tails UI or links.
        bool ContainsHappyTailText(string text) =>
            text.Contains("Happy Tail", StringComparison.OrdinalIgnoreCase);

        fixture.AdopterSession.GoTo("/Guide/HowToAdopt");
        Assert.False(ContainsHappyTailText(fixture.AdopterSession.Driver.PageSource), "RMV-01: How to adopt should not reference Happy Tails.");

        fixture.AdopterSession.GoTo("/Home/About");
        Assert.False(ContainsHappyTailText(fixture.AdopterSession.Driver.PageSource), "RMV-01: About should not reference Happy Tails.");

        var apps = new AdopterApplicationsPage(fixture.AdopterSession);
        apps.Open();
        Assert.False(ContainsHappyTailText(fixture.AdopterSession.Driver.PageSource), "RMV-01: My applications should not contain Share/Edit Happy Tail buttons.");
        var appsShot = RetestRecorder.Capture(fixture.AdopterSession, 13, "RMV-01", "MyApplicationsNoHappyTail");

        var chat = apps.ClickOpenChatForPet(fixture.PetName);
        Assert.False(ContainsHappyTailText(fixture.AdopterSession.Driver.PageSource), "RMV-01: Adoption chat should not reference Happy Tails.");
        RetestRecorder.RecordPassed(fixture.AdopterSession, 13, "RMV-01", "ChatNoHappyTailsUi",
            "Menu, footer, How to adopt, About, My applications (approved row), and adoption chat contain zero Happy Tails links or buttons.",
            appsShot);

        // RMV-02: /HappyTails, /HappyTails/Share/1 -> Page not found; Admin /Admin/HappyTails -> Page not found and no Stories link in Admin menu.
        fixture.AdopterSession.GoTo("/HappyTails");
        Assert.Equal("Page not found", fixture.AdopterSession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        var rmv02GalleryShot = RetestRecorder.Capture(fixture.AdopterSession, 13, "RMV-02", "HappyTailsNotFound");

        fixture.AdopterSession.GoTo("/HappyTails/Share/1");
        Assert.Equal("Page not found", fixture.AdopterSession.WaitVisible(By.CssSelector("h1")).Text.Trim());

        var adminNav = new NavBarComponent(fixture.AdminSession);
        fixture.AdminSession.GoTo("/Admin/Dashboard");
        var adminMenuItems = adminNav.GetAccountMenuItemTexts();
        Assert.DoesNotContain("Stories", adminMenuItems);
        adminNav.CloseAccountMenuIfOpen();

        fixture.AdminSession.GoTo("/Admin/HappyTails");
        Assert.Equal("Page not found", fixture.AdminSession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        RetestRecorder.RecordPassed(fixture.AdminSession, 13, "RMV-02", "AdminHappyTailsNotFoundAndNoStoriesLink",
            "/HappyTails, /HappyTails/Share/1, and /Admin/HappyTails all returned 'Page not found', and Admin account menu has no Stories link.",
            rmv02GalleryShot);

        // RMV-03: Approval email shows Next steps + Open the chat, and no "share a Happy Tail" reminder.
        if (fixture.Helper.CanReadOtpFromLog && await fixture.Helper.HasDevFallbackEmailsInLogAsync())
        {
            var approvalEmails = await fixture.Helper.ReadLoggedEmailsAsync(
                fixture.Adopter.Email,
                $"Your application to adopt {fixture.PetName} was approved");
            Assert.NotEmpty(approvalEmails);
            var body = approvalEmails[^1].Body;
            Assert.Contains("Next steps:", body);
            Assert.Contains("Open the chat", body);
            Assert.DoesNotContain("Happy Tail", body, StringComparison.OrdinalIgnoreCase);

            var emailShot = RetestRecorder.CaptureTextInNewTab(fixture.AdopterSession, 13, "RMV-03", "ApprovalEmailNoHappyTailReminder",
                "Logged Approval Email (RMV-03)", $"To: {fixture.Adopter.Email}\nSubject: {approvalEmails[^1].Subject}\n\n{body}");
            RetestRecorder.Record(13, "RMV-03", RetestRecorder.GetExpected("RMV-03"),
                "Approval email included 'Next steps:' and 'Open the chat', with no Happy Tail reminder.",
                "PASSED", emailShot);
        }
        else
        {
            RetestRecorder.RecordFailed(fixture.AdopterSession, 13, "RMV-03", "ApprovalEmailNotCaptured",
                "Could not verify approval email body because dev fallback email logs were not found.");
        }
    }
}

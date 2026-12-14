using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run identities for Section 7:
/// Error pages and safeguards (SAF-01..SAF-07).
/// </summary>
public sealed class SafeguardsWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession RescuerSession { get; }
    public BrowserSession AdopterSession { get; }
    public BrowserSession AdminSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Adopter1 { get; }
    public TestAccount RateLimitBaitUser { get; }

    public string PetName { get; }
    public int PetId { get; set; }

    public SafeguardsWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        RescuerSession = new BrowserSession(Settings);
        AdopterSession = new BrowserSession(Settings);
        AdminSession = new BrowserSession(Settings);

        Rescuer1 = new("Rosa", "Safeguard", null, $"e2e.{RunId}.saf.rescuer1@test.local", "Rescuer");
        Adopter1 = new("Marco", "Safeguard", null, $"e2e.{RunId}.saf.adopter1@test.local", "Adopter");
        RateLimitBaitUser = new("Bait", "Limiter", null, $"e2e.{RunId}.saf.bait@test.local", "Adopter");

        PetName = $"GuardPet {RunId}";
    }

    public async Task RegisterAndConfirmAsync(BrowserSession session, TestAccount account)
    {
        session.ClearSession();
        new RegisterPage(session).Register(
            account.GivenName,
            account.Surname,
            account.Suffix,
            account.Email,
            Password,
            account.Role,
            Files.ValidIdPng);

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
        RescuerSession.Dispose();
        AdopterSession.Dispose();
        AdminSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class SafeguardsTests(SafeguardsWorkflowFixture fixture)
    : IClassFixture<SafeguardsWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_ErrorPages_Concurrency_PhotoGif_And_AdminRemoval_SAF01_SAF02_SAF04_To_SAF07()
    {
        await fixture.RegisterAndConfirmAsync(fixture.RescuerSession, fixture.Rescuer1);
        await fixture.RegisterAndConfirmAsync(fixture.AdopterSession, fixture.Adopter1);
        await fixture.RegisterAndConfirmAsync(fixture.AdminSession, fixture.RateLimitBaitUser);

        // Approve Rescuer1 and Adopter1 so listings and applications are allowed cleanly.
        fixture.AdminSession.ClearSession();
        new LoginPage(fixture.AdminSession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var verifications = new AdminVerificationsPage(fixture.AdminSession);
        var review = new AdminReviewPage(fixture.AdminSession);
        foreach (var email in new[] { fixture.Rescuer1.Email, fixture.Adopter1.Email })
        {
            verifications.OpenReviewForEmail(email);
            review.ApproveDocument("ValidId");
        }

        // SAF-01: Open /no-such-page and /Pets/Details/999999 -> "Page not found" with link home, no stack trace.
        using (var guest = new BrowserSession(fixture.Settings))
        {
            string? noSuchShot = null;
            foreach (var missingPath in new[] { "/no-such-page", "/Pets/Details/999999" })
            {
                guest.GoTo(missingPath);
                var h1 = guest.WaitVisible(By.CssSelector("h1")).Text.Trim();
                Assert.Equal("Page not found", h1);
                Assert.NotEmpty(guest.Driver.FindElements(By.XPath("//main//a[normalize-space()='Back to home' and @href='/']")));
                var mainText = guest.WaitVisible(By.CssSelector("main")).Text;
                Assert.DoesNotContain("StackTrace", mainText, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Exception", mainText, StringComparison.OrdinalIgnoreCase);
                noSuchShot ??= RetestRecorder.Capture(guest, 7, "SAF-01", "NoSuchPageNotFound");
            }
            RetestRecorder.RecordPassed(guest, 7, "SAF-01", "Pet999999NotFound",
                "Both /no-such-page and /Pets/Details/999999 displayed 'Page not found' with a home link and no technical stack trace.",
                noSuchShot!);
        }

        // SAF-02: Signed in as Adopter 1, open /Admin/Users -> Access denied page.
        fixture.AdopterSession.ClearSession();
        new LoginPage(fixture.AdopterSession).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        fixture.AdopterSession.GoTo("/Admin/Users");
        fixture.AdopterSession.WaitUntil(
            d => d.Url.Contains("/Account/AccessDenied", StringComparison.OrdinalIgnoreCase),
            "Expected Adopter 1 to be redirected to /Account/AccessDenied for /Admin/Users");
        Assert.Equal("Access denied", fixture.AdopterSession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        Assert.Contains("You do not have permission to view this page.", fixture.AdopterSession.WaitVisible(By.CssSelector("main")).Text);
        RetestRecorder.RecordPassed(fixture.AdopterSession, 7, "SAF-02", "AdopterAdminUsersAccessDenied",
            "Adopter opening /Admin/Users saw 'Access denied' page.");

        // Rescuer1 logs in and creates a listing.
        fixture.RescuerSession.ClearSession();
        new LoginPage(fixture.RescuerSession).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        fixture.PetId = new PetCreatePage(fixture.RescuerSession).CreatePet(
            fixture.PetName,
            "Cat",
            "Puspin",
            12,
            "Female",
            "Small",
            "Initial Health",
            "Friendly rescue looking for a home.",
            fixture.Files.PetJpg);

        // SAF-04: Open the same listing's Edit page in two tabs; save in Tab 1 then Tab 2.
        var editForm = new PetFormPage(fixture.RescuerSession);
        editForm.OpenEdit(fixture.PetId);
        var tab1 = fixture.RescuerSession.Driver.CurrentWindowHandle;

        fixture.RescuerSession.Driver.SwitchTo().NewWindow(WindowType.Tab);
        var tab2 = fixture.RescuerSession.Driver.CurrentWindowHandle;
        editForm.OpenEdit(fixture.PetId);

        fixture.RescuerSession.Driver.SwitchTo().Window(tab1);
        fixture.RescuerSession.Type(By.Id("HealthStatus"), "Healthy from Tab 1");
        editForm.Save();
        Assert.Contains("Listing updated.", fixture.RescuerSession.GetStatusMessage());

        fixture.RescuerSession.Driver.SwitchTo().Window(tab2);
        fixture.RescuerSession.Type(By.Id("HealthStatus"), "Stale Tab 2 Override");
        editForm.Save();
        Assert.Contains(
            "This listing changed after you opened it, so your changes were not saved.",
            fixture.RescuerSession.GetStatusMessage());
        Assert.Equal("Healthy from Tab 1", fixture.RescuerSession.WaitVisible(By.Id("HealthStatus")).GetAttribute("value"));
        RetestRecorder.RecordPassed(fixture.RescuerSession, 7, "SAF-04", "ConcurrentEditSecondTabRefused",
            "Saving second tab displayed conflict banner and reloaded Tab 1's values ('Healthy from Tab 1').");

        fixture.RescuerSession.Driver.Close();
        fixture.RescuerSession.Driver.SwitchTo().Window(tab1);

        // SAF-05: While Adopter 1 applies to the pet, keep its Edit page open as the owner, then save.
        editForm.OpenEdit(fixture.PetId);
        fixture.RescuerSession.Type(By.Id("Story"), "Updated story during concurrent application");

        new ApplyPage(fixture.AdopterSession).SubmitApplication(
            fixture.PetId,
            "Concurrent application during owner edit for SAF-05.");

        editForm.Save();
        Assert.Contains(
            "This listing changed after you opened it, so your changes were not saved.",
            fixture.RescuerSession.GetStatusMessage());
        var saf05ConflictShot = RetestRecorder.Capture(fixture.RescuerSession, 7, "SAF-05", "ConcurrencyAfterApplication");

        var myPets = new MyPetsPage(fixture.RescuerSession);
        myPets.Open();
        Assert.Contains("Pending", myPets.GetRowText(fixture.PetName));
        RetestRecorder.RecordPassed(fixture.RescuerSession, 7, "SAF-05", "StatusRemainedPending",
            "Stale owner edit after Adopter 1 applied refused with conflict banner and pet status stayed Pending.",
            saf05ConflictShot);

        // SAF-06: Copy pet.jpg to pet.gif and use it as a listing photo -> refused with exact message.
        using (var noJs = new BrowserSession(fixture.Settings, disableJavaScript: true))
        {
            new LoginPage(noJs).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
            var noJsForm = new PetFormPage(noJs);
            var rejectedGifPet = $"GifRejected-{fixture.RunId}";
            noJsForm.OpenCreate();
            noJsForm.FillBasics(rejectedGifPet, "Dog", "Aspin", 10, "Male", "Medium", "Healthy", "GIF should be rejected.");
            noJsForm.TypeRawLocation("CALABARZON", "Cavite", "City of Dasmariñas");
            noJsForm.ChoosePhotos(fixture.Files.PetGif);
            noJsForm.Save();

            Assert.Contains(
                "The photo must be a .jpg, .jpeg, .png or .webp file.",
                noJs.WaitVisible(By.CssSelector("main")).Text);
            RetestRecorder.RecordPassed(noJs, 7, "SAF-06", "PetGifPhotoRefused",
                "Uploading pet.gif as a listing photo was refused with 'The photo must be a .jpg, .jpeg, .png or .webp file.'.");
            var noJsMyPets = new MyPetsPage(noJs);
            noJsMyPets.Open();
            Assert.False(noJsMyPets.HasPet(rejectedGifPet));
        }

        // SAF-07: As Admin, remove a listing that Adopter 1 has applied to.
        new AdminListingsPage(fixture.AdminSession).RemoveListing(fixture.PetId, "Removed for SAF-07 E2E check.");

        string saf07PublicShot;
        using (var guest = new BrowserSession(fixture.Settings))
        {
            guest.GoTo($"/Pets/Details/{fixture.PetId}");
            Assert.Equal("Page not found", guest.WaitVisible(By.CssSelector("h1")).Text.Trim());
            saf07PublicShot = RetestRecorder.Capture(guest, 7, "SAF-07", "PublicPageNotFound");
        }

        myPets.Open();
        Assert.True(myPets.HasPet(fixture.PetName));
        var saf07OwnerShot = RetestRecorder.Capture(fixture.RescuerSession, 7, "SAF-07", "OwnerStillSeesRemovedPet");

        var adopterApps = new AdopterApplicationsPage(fixture.AdopterSession);
        adopterApps.Open();
        Assert.NotEmpty(adopterApps.GetRowsForPet(fixture.PetName));
        RetestRecorder.RecordPassed(fixture.AdopterSession, 7, "SAF-07", "AdopterStillSeesApplication",
            "After admin removal: public sees Page not found, owner keeps listing in My pets, Adopter 1 retains application in My applications.",
            saf07PublicShot, saf07OwnerShot);
    }

    [Fact, TestPriority(2)]
    public async Task Step02_LoginRateLimit_21Attempts_RecoversAfterOneMinute_SAF03()
    {
        // Trigger up to 21 POST attempts to /Account/Login within 1 minute using a dedicated bait account
        // so Adopter1 is not Identity-locked when testing recovery after the 1-minute window resets.
        fixture.AdopterSession.ClearSession();
        var loginPage = new LoginPage(fixture.AdopterSession);
        loginPage.Open();

        fixture.AdopterSession.SuppressSlowMode = true;
        var hitRateLimitAt = -1;
        for (var attempt = 1; attempt <= 21; attempt++)
        {
            fixture.AdopterSession.Type(By.Id("Email"), fixture.RateLimitBaitUser.Email);
            fixture.AdopterSession.Type(By.Id("Password"), "WrongRateLimitPass1!");
            fixture.AdopterSession.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));

            var heading = fixture.AdopterSession.WaitVisible(By.CssSelector("h1")).Text.Trim();
            if (string.Equals(heading, "Too many attempts", StringComparison.OrdinalIgnoreCase))
            {
                hitRateLimitAt = attempt;
                break;
            }
        }
        fixture.AdopterSession.SuppressSlowMode = false;

        Assert.InRange(hitRateLimitAt, 15, 21);
        Assert.Contains(
            "You tried this too many times in a short period. Wait a minute, then try again.",
            fixture.AdopterSession.WaitVisible(By.CssSelector("main")).Text);
        var saf03LimitedShot = RetestRecorder.Capture(fixture.AdopterSession, 7, "SAF-03", "TooManyAttemptsTriggered");

        // Wait just past the 60-second fixed rate-limit window, then confirm logging in works again.
        await Task.Delay(TimeSpan.FromSeconds(61));
        loginPage.LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        fixture.AdopterSession.WaitVisible(By.CssSelector("button.account-btn"));
        RetestRecorder.RecordPassed(fixture.AdopterSession, 7, "SAF-03", "LoginRecoveredAfterMinute",
            $"Triggered 'Too many attempts' at attempt {hitRateLimitAt} within 1 minute; login succeeded again after 60-second window.",
            saf03LimitedShot);
    }
}

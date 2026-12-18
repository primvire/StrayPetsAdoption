using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and identities for Section 9:
/// Navigation (NAV-01..NAV-08).
/// </summary>
public sealed class NavigationWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession Adopter1Session { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Rescuer2Session { get; }
    public BrowserSession AdminSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Adopter1 { get; }
    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }

    public string Adopter1UserId { get; set; } = string.Empty;
    public string Rescuer1UserId { get; set; } = string.Empty;
    public int Rescuer1PetId { get; set; }
    public int Rescuer2PetId { get; set; }
    public string Rescuer1PetName { get; }
    public string Rescuer2PetName { get; }

    public NavigationWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        Adopter1Session = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Rescuer2Session = new BrowserSession(Settings);
        AdminSession = new BrowserSession(Settings);

        Adopter1 = new("Juan", "Dela Cruz", null, $"e2e.{RunId}.nav.adopter1@test.local", "Adopter");
        Rescuer1 = new("Liza", "Mabini", null, $"e2e.{RunId}.nav.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Paolo", "Torres", null, $"e2e.{RunId}.nav.rescuer2@test.local", "Rescuer");

        Rescuer1PetName = $"NavDog {RunId}";
        Rescuer2PetName = $"NavCat {RunId}";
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
            Files.ValidIdPng, Files.IdSelfiePng);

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

    public static string ExtractLastPathSegment(string url) =>
        new Uri(url).AbsolutePath.TrimEnd('/').Split('/').Last();

    public void Dispose()
    {
        Adopter1Session.Dispose();
        Rescuer1Session.Dispose();
        Rescuer2Session.Dispose();
        AdminSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class NavigationTests(NavigationWorkflowFixture fixture)
    : IClassFixture<NavigationWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_SetupAccounts_ApproveVerifications_CreatePets_And_Chat()
    {
        await fixture.RegisterAndConfirmAsync(fixture.Adopter1Session, fixture.Adopter1);
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer1Session, fixture.Rescuer1);
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer2Session, fixture.Rescuer2);

        fixture.AdminSession.ClearSession();
        new LoginPage(fixture.AdminSession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var verifications = new AdminVerificationsPage(fixture.AdminSession);
        var review = new AdminReviewPage(fixture.AdminSession);
        foreach (var email in new[] { fixture.Adopter1.Email, fixture.Rescuer1.Email, fixture.Rescuer2.Email })
        {
            verifications.OpenReviewForEmail(email);
            review.ApproveDocument("ValidId");
        }

        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        new NavBarComponent(fixture.Rescuer1Session).OpenMyProfile();
        fixture.Rescuer1UserId = NavigationWorkflowFixture.ExtractLastPathSegment(fixture.Rescuer1Session.Driver.Url);
        fixture.Rescuer1PetId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.Rescuer1PetName,
            "Dog",
            "Aspin",
            12,
            "Male",
            "Medium",
            "Healthy",
            "Navigation test listing 1.",
            fixture.Files.PetJpg);

        fixture.Rescuer2Session.ClearSession();
        new LoginPage(fixture.Rescuer2Session).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        fixture.Rescuer2PetId = new PetCreatePage(fixture.Rescuer2Session).CreatePet(
            fixture.Rescuer2PetName,
            "Cat",
            "Puspin",
            8,
            "Female",
            "Small",
            "Healthy",
            "Navigation test listing 2.",
            fixture.Files.Pet2Jpg);

        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        new NavBarComponent(fixture.Adopter1Session).OpenMyProfile();
        fixture.Adopter1UserId = NavigationWorkflowFixture.ExtractLastPathSegment(fixture.Adopter1Session.Driver.Url);

        // Adopter1 applies for Rescuer1's pet, Rescuer1 approves -> opens chat; Adopter1 sends an unread message.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(
            fixture.Rescuer1PetId,
            "Applying for NAV-05 chat unread indicator.");
        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.Rescuer1PetId);
        reviews.ApproveForApplicant(fixture.Adopter1.FullName);

        fixture.Adopter1Session.GoTo("/AdoptionApplications");
        fixture.Adopter1Session.ClickAndWaitForReload(By.XPath("//a[normalize-space()='Open chat']"));
        fixture.Adopter1Session.WaitVisible(By.Id("body"));
        fixture.Adopter1Session.Type(By.Id("body"), "Hello, checking unread message badge!");
        fixture.Adopter1Session.Click(By.CssSelector("#send-form button[type='submit']"));
        fixture.Adopter1Session.WaitUntil(
            d => d.FindElement(By.Id("messages")).Text.Contains("Hello, checking unread message badge!"),
            "Expected sent chat message to appear for Adopter1.");

        // Rescuer1 saves Rescuer2's pet so Rescuer1 has Saved count = 1 for NAV-08.
        new PetDetailsPage(fixture.Rescuer1Session).Open(fixture.Rescuer2PetId);
        fixture.Rescuer1Session.Click(By.CssSelector("button.heart-btn[data-heart]"));
        fixture.Rescuer1Session.WaitUntil(
            _ => new NavBarComponent(fixture.Rescuer1Session).GetSavedCountBadgeText() == "1",
            "Expected saved-pets badge count to become '1' after hearting Rescuer2's pet.");
    }

    [Fact, TestPriority(2)]
    public void Step02_AccountMenu_Profiles_Admin_And_HomeLinks_NAV01_To_NAV06()
    {
        // NAV-01: Top right shows Juan + initials (not email), hovering (title) shows email.
        fixture.Adopter1Session.SetWideViewport();
        fixture.Adopter1Session.GoTo("/");
        var adopterNav = new NavBarComponent(fixture.Adopter1Session);
        Assert.Contains("Juan", adopterNav.GetAccountButtonLabel());
        Assert.DoesNotContain(fixture.Adopter1.Email, adopterNav.GetAccountButtonLabel(), StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(adopterNav.GetAccountButtonInitials()));
        Assert.Equal(fixture.Adopter1.Email, adopterNav.GetAccountButtonEmailTitle());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 9, "NAV-01", "TopRightFirstNameInitials",
            $"Top right shows 'Juan' with initials '{adopterNav.GetAccountButtonInitials()}' (no email), hover title='{adopterNav.GetAccountButtonEmailTitle()}'.");

        // NAV-02: Click first name -> menu shows name, email, Verified tag, My profile, Account and verification;
        // on narrower window, also Log out. My profile matches Listed by route; Account and verification has View my profile.
        var menuHeader = adopterNav.GetAccountMenuHeaderText();
        Assert.Contains("Juan", menuHeader);
        Assert.Contains(fixture.Adopter1.Email, menuHeader);
        Assert.Contains("Verified", menuHeader);
        var wideMenuItems = adopterNav.GetAccountMenuItemTexts();
        Assert.Contains("My profile", wideMenuItems);
        Assert.Contains("Account and verification", wideMenuItems);
        var nav02MenuShot = RetestRecorder.Capture(fixture.Adopter1Session, 9, "NAV-02", "AccountMenuOpen");

        adopterNav.CloseAccountMenuIfOpen();
        fixture.Adopter1Session.SetMediumViewport();
        var narrowMenuItems = adopterNav.GetAccountMenuItemTexts();
        Assert.Contains("Log out", narrowMenuItems);
        adopterNav.CloseAccountMenuIfOpen();
        fixture.Adopter1Session.SetWideViewport();

        var myProfile = adopterNav.OpenMyProfile();
        Assert.EndsWith($"/Profile/Details/{fixture.Adopter1UserId}", fixture.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(fixture.Adopter1.FullName, myProfile.GetProfileName());

        // Check Rescuer1's Listed by href == Rescuer1's My profile route.
        new PetDetailsPage(fixture.Adopter1Session).Open(fixture.Rescuer1PetId);
        var listedByProfile = new PetDetailsPage(fixture.Adopter1Session).ClickListedByProfile();
        Assert.EndsWith($"/Profile/Details/{fixture.Rescuer1UserId}", fixture.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);

        // NAV-03: Another member's public profile -> no Edit profile or Account and verification buttons.
        Assert.False(listedByProfile.HasEditProfileButton());
        Assert.False(listedByProfile.HasAccountAndVerificationButton());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 9, "NAV-03", "OtherProfileNoEditButtons",
            "Another member's public profile hides Edit profile and Account and verification buttons.");

        // Account and verification page title + View my profile button for Adopter1.
        fixture.Adopter1Session.GoTo("/Profile");
        Assert.Equal("Account and verification", fixture.Adopter1Session.WaitVisible(By.CssSelector("h1")).Text.Trim());
        var viewMyProfileBtn = fixture.Adopter1Session.WaitVisible(By.XPath("//a[normalize-space()='View my profile']"));
        Assert.Contains($"/Profile/Details/{fixture.Adopter1UserId}", viewMyProfileBtn.GetAttribute("href"));
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 9, "NAV-02", "AccountAndVerificationViewProfile",
            "Account menu shows name, email, Verified tag, My profile, Account and verification (plus Log out on narrow windows); Account and verification has View my profile button.",
            nav02MenuShot);

        // NAV-06 (signed out) & Footer Privacy.
        string guestHomeShot;
        using (var guest = new BrowserSession(fixture.Settings))
        {
            guest.SetWideViewport();
            guest.GoTo("/");
            var guestNav = new NavBarComponent(guest);
            var guestLinks = guestNav.GetWideTopNavLinks();
            Assert.Contains("Home", guestLinks);
            Assert.Contains("Browse Pets", guestLinks);
            Assert.Contains("How to adopt", guestLinks);
            Assert.DoesNotContain("Privacy", guestLinks);
            Assert.DoesNotContain("Dashboard", guestLinks);
            Assert.Contains("Privacy", guestNav.GetFooterLinks());
            guestHomeShot = RetestRecorder.Capture(guest, 9, "NAV-06", "SignedOutNav");
        }

        // NAV-04, NAV-05 (Admin part), NAV-06 (Admin part):
        fixture.AdminSession.SetWideViewport();
        fixture.AdminSession.GoTo("/");
        var adminNav = new NavBarComponent(fixture.AdminSession);
        var adminMenuItems = adminNav.GetAccountMenuItemTexts();
        Assert.DoesNotContain("My profile", adminMenuItems);
        Assert.DoesNotContain("Account and verification", adminMenuItems);
        Assert.Equal(["Verifications", "Users", "Listings", "Audit log"], adminMenuItems.Take(4).ToArray());
        var nav04Shot = RetestRecorder.Capture(fixture.AdminSession, 9, "NAV-04", "AdminAccountMenu");
        adminNav.CloseAccountMenuIfOpen();

        // Administrators have no Messages link & no public profile.
        Assert.False(adminNav.HasMessagesLink());
        var adminTopLinks = adminNav.GetWideTopNavLinks();
        Assert.Contains("Home", adminTopLinks);
        Assert.Contains("Browse Pets", adminTopLinks);
        Assert.Contains("How to adopt", adminTopLinks);
        Assert.Contains("Dashboard", adminTopLinks);
        Assert.DoesNotContain("Privacy", adminTopLinks);
        Assert.Contains("Privacy", adminNav.GetFooterLinks());
        Assert.NotEmpty(fixture.AdminSession.Driver.FindElements(By.XPath("//section[contains(@class,'hero')]//a[normalize-space()='Admin dashboard']")));
        RetestRecorder.RecordPassed(fixture.AdminSession, 9, "NAV-06", "AdminNavAndDashboardButton",
            "Signed-out and Admin both see Home, Browse Pets, How to adopt (Privacy in footer); Admin also sees Dashboard and 'Admin dashboard' button.",
            guestHomeShot);

        fixture.AdminSession.GoTo("/Admin/Users");
        adminNav.OpenAccountMenu();
        Assert.Equal("page", fixture.AdminSession.WaitVisible(By.CssSelector("ul.account-menu a[href='/Admin/Users']")).GetAttribute("aria-current"));
        adminNav.CloseAccountMenuIfOpen();
        fixture.AdminSession.GoTo("/Profile");
        fixture.AdminSession.WaitUntil(
            d => d.Url.Contains("/access-denied", StringComparison.OrdinalIgnoreCase),
            "Expected Admin visiting /Profile to get Access Denied (no member profile).");
        RetestRecorder.Record(9, "NAV-04", RetestRecorder.GetExpected("NAV-04"),
            "Admin account menu lists Verifications, Users, Listings, Audit log with no My profile/Account and verification; /Profile returns Access denied.",
            "PASSED", nav04Shot);

        // NAV-05 (Member with chat & unread message): Messages link with red badge count.
        Assert.True(adopterNav.HasMessagesLink());
        fixture.Rescuer1Session.SetWideViewport();
        fixture.Rescuer1Session.GoTo("/");
        var rescuerNav = new NavBarComponent(fixture.Rescuer1Session);
        Assert.True(rescuerNav.HasMessagesLink());
        Assert.Equal("1", rescuerNav.GetMessagesUnreadBadgeText());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 9, "NAV-05", "MessagesBadgeAndAdminNoMessages",
            "Member sees Messages icon with red unread badge '1'; Admin has no Messages link.");
    }

    [Fact, TestPriority(3)]
    public void Step03_WideRescuerHeader_And_PhoneWidthMenu_NAV07_NAV08()
    {
        // NAV-08: As Rescuer 1 on a wide window:
        // header shows My Pets, Saved heart icon with count, Messages icon with count, account button, Verified Rescuer tag, Log out.
        // Account menu also has List a pet.
        fixture.Rescuer1Session.SetWideViewport();
        fixture.Rescuer1Session.GoTo("/");
        var rescuerNav = new NavBarComponent(fixture.Rescuer1Session);
        Assert.True(rescuerNav.HasWideTopNavLink("My Pets"));
        Assert.True(rescuerNav.HasSavedLink());
        Assert.Equal("1", rescuerNav.GetSavedCountBadgeText());
        Assert.True(rescuerNav.HasMessagesLink());
        Assert.Equal("1", rescuerNav.GetMessagesUnreadBadgeText());
        Assert.Contains("Liza", rescuerNav.GetAccountButtonLabel());
        Assert.Equal("Verified Rescuer", rescuerNav.GetWideBarVerifiedBadge());
        Assert.True(rescuerNav.HasWideLogoutButton());
        Assert.Contains("List a pet", rescuerNav.GetAccountMenuItemTexts());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 9, "NAV-08", "WideRescuerHeaderAndMenu",
            "Wide header shows My Pets, heart (Saved count=1), messages (count=1), account button 'Liza', 'Verified Rescuer' tag, Log out; menu includes 'List a pet'.");
        rescuerNav.CloseAccountMenuIfOpen();

        // NAV-07: Phone-width window for Adopter 1, Rescuer 1, and Admin.
        // Adopter 1
        fixture.Adopter1Session.SetMobileViewport();
        fixture.Adopter1Session.GoTo("/");
        var adopterNav = new NavBarComponent(fixture.Adopter1Session);
        var adopterDrawer = adopterNav.OpenMobileMenuAndGetLinks();
        Assert.Contains("Home", adopterDrawer);
        Assert.Contains("Browse Pets", adopterDrawer);
        Assert.Contains("How to adopt", adopterDrawer);
        Assert.Contains("My Applications", adopterDrawer);
        Assert.Contains("My profile", adopterDrawer);
        Assert.Contains("Account and verification", adopterDrawer);
        Assert.NotEmpty(fixture.Adopter1Session.Driver.FindElements(By.CssSelector("#site-menu form[action*='logout' i] button[type='submit']")));
        Assert.DoesNotContain("List a pet", adopterDrawer);
        Assert.DoesNotContain("My Pets", adopterDrawer);
        var adopterMobileShot = RetestRecorder.Capture(fixture.Adopter1Session, 9, "NAV-07", "PhoneMenuAdopter");
        adopterNav.CloseMobileMenu();
        Assert.True(adopterNav.HasSearchBoxDisplayed());
        Assert.True(adopterNav.HasSavedLink());
        Assert.True(adopterNav.HasMessagesLink());

        // Rescuer 1
        fixture.Rescuer1Session.SetMobileViewport();
        fixture.Rescuer1Session.GoTo("/");
        var rescuerDrawer = rescuerNav.OpenMobileMenuAndGetLinks();
        Assert.Contains("Home", rescuerDrawer);
        Assert.Contains("Browse Pets", rescuerDrawer);
        Assert.Contains("How to adopt", rescuerDrawer);
        Assert.Contains("My Pets", rescuerDrawer);
        Assert.Contains("List a pet", rescuerDrawer);
        Assert.Contains("My profile", rescuerDrawer);
        var rescuerMobileShot = RetestRecorder.Capture(fixture.Rescuer1Session, 9, "NAV-07", "PhoneMenuRescuer");
        rescuerNav.CloseMobileMenu();
        Assert.True(rescuerNav.HasSearchBoxDisplayed());
        Assert.True(rescuerNav.HasSavedLink());
        Assert.True(rescuerNav.HasMessagesLink());

        // Admin
        fixture.AdminSession.SetMobileViewport();
        fixture.AdminSession.GoTo("/");
        var adminNav = new NavBarComponent(fixture.AdminSession);
        var adminDrawer = adminNav.OpenMobileMenuAndGetLinks();
        Assert.Contains("Home", adminDrawer);
        Assert.Contains("Browse Pets", adminDrawer);
        Assert.Contains("How to adopt", adminDrawer);
        Assert.Contains("Dashboard", adminDrawer);
        Assert.Contains("Verifications", adminDrawer);
        Assert.Contains("Users", adminDrawer);
        Assert.Contains("Listings", adminDrawer);
        Assert.Contains("Audit log", adminDrawer);
        Assert.DoesNotContain("My profile", adminDrawer);
        Assert.DoesNotContain("List a pet", adminDrawer);
        RetestRecorder.RecordPassed(fixture.AdminSession, 9, "NAV-07", "PhoneMenuAdmin",
            "Phone-width slide-in menu shows Home, Browse Pets, How to adopt + role pages (My Applications / My Pets + List a pet / Admin pages) while search, heart, and messages stay in header.",
            adopterMobileShot, rescuerMobileShot);
        adminNav.CloseMobileMenu();
        Assert.True(adminNav.HasSearchBoxDisplayed());
        Assert.False(adminNav.HasSavedLink());
        Assert.False(adminNav.HasMessagesLink());
    }
}

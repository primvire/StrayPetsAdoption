using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run identities for Section 11:
/// Guides and dashboards (ADM-01..ADM-02, GDE-01..GDE-03, DSH-01..DSH-02).
/// </summary>
public sealed class GuidesAndDashboardsWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Adopter1Session { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Adopter1 { get; }
    public TestAccount NewMember { get; }

    public string PetOpenName { get; }
    public string PetFosterName { get; }
    public string PetAppliedName { get; }
    public string PetChatName { get; }

    public int PetOpenId { get; set; }
    public int PetFosterId { get; set; }
    public int PetAppliedId { get; set; }
    public int PetChatId { get; set; }

    public GuidesAndDashboardsWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);

        Rescuer1 = new("Elena", "Guide", null, $"e2e.{RunId}.gde.rescuer1@test.local", "Rescuer");
        Adopter1 = new("Diego", "Guide", null, $"e2e.{RunId}.gde.adopter1@test.local", "Adopter");
        NewMember = new("Maya", "Newcomer", null, $"e2e.{RunId}.gde.newmember@test.local", "Adopter");

        PetOpenName = $"DashOpenDog {RunId}";
        PetFosterName = $"DashFosterCat {RunId}";
        PetAppliedName = $"DashAppliedCat {RunId}";
        PetChatName = $"DashChatDog {RunId}";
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

    public void Dispose()
    {
        AdminSession.Dispose();
        Rescuer1Session.Dispose();
        Adopter1Session.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class GuidesAndDashboardsTests(GuidesAndDashboardsWorkflowFixture fixture)
    : IClassFixture<GuidesAndDashboardsWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public void Step01_HowToAdopt_Checklist_About_And_Footer_GDE01_To_GDE03()
    {
        using var guest = new BrowserSession(fixture.Settings);
        guest.GoTo("/");

        // GDE-03 (footer links check)
        var footerLinks = new NavBarComponent(guest).GetFooterLinks();
        Assert.Equal(["About", "How to adopt", "Terms", "Privacy"], footerLinks.ToArray());

        // GDE-03 (About)
        guest.ClickAndWaitForReload(By.XPath("//footer//a[normalize-space()='About']"));
        Assert.Equal("About Stray Pets Adoption", guest.WaitVisible(By.CssSelector("h1")).Text.Trim());
        var aboutText = guest.WaitVisible(By.CssSelector("main")).Text;
        Assert.Contains("Our mission", aboutText);
        Assert.Contains("What we do", aboutText);
        Assert.Contains("Where we work", aboutText);

        guest.ClickAndWaitForReload(By.XPath("//footer//a[normalize-space()='Terms']"));
        Assert.Contains("Terms", guest.WaitVisible(By.CssSelector("h1")).Text);

        guest.ClickAndWaitForReload(By.XPath("//footer//a[normalize-space()='Privacy']"));
        Assert.Contains("Privacy", guest.WaitVisible(By.CssSelector("h1")).Text);
        var termsFooterShot = RetestRecorder.Capture(guest, 11, "GDE-03", "PrivacyAndFooter");

        // Revisit About cleanly for primary GDE-03 screenshot showing mission/what/where + footer links.
        guest.ClickAndWaitForReload(By.XPath("//footer//a[normalize-space()='About']"));
        RetestRecorder.RecordPassed(guest, 11, "GDE-03", "AboutMissionWhatWhere",
            "About shows mission, what the platform does, and where it works; footer links About, How to adopt, Terms, and Privacy.",
            termsFooterShot);

        // GDE-01: How to adopt -> 6 numbered steps, 8 readiness items with "why it matters", Philippines care tips.
        guest.ClickAndWaitForReload(By.XPath("//footer//a[normalize-space()='How to adopt']"));
        Assert.Equal("How to adopt", guest.WaitVisible(By.CssSelector("h1")).Text.Trim());

        var steps = guest.Driver.FindElements(By.CssSelector("ol.list-group-numbered > li"));
        Assert.Equal(6, steps.Count);

        var checkboxes = guest.Driver.FindElements(By.CssSelector("#readiness input[type='checkbox']"));
        var whyNotes = guest.Driver.FindElements(By.CssSelector("#readiness .form-text"));
        Assert.Equal(8, checkboxes.Count);
        Assert.Equal(8, whyNotes.Count);
        Assert.All(whyNotes, note => Assert.False(string.IsNullOrWhiteSpace(note.Text)));

        var careText = guest.WaitVisible(By.CssSelector("section[aria-labelledby='care']")).Text;
        Assert.Contains("kapon", careText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("vaccinations", careText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("indoor", careText, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(guest, 11, "GDE-01", "HowToAdoptStepsChecklistCare",
            "How to adopt shows 6 numbered steps, 8 readiness statements with explanations, and PH care tips (kapon, vaccinations, indoor safety).");

        // GDE-02: Tick checkboxes one by one and inspect message progression; reload clears state.
        var result = guest.WaitVisible(By.Id("readiness-result"));
        Assert.Contains("Tick each statement", result.Text);

        string? midProgressShot = null;
        for (var i = 0; i < 8; i++)
        {
            var box = checkboxes[i];
            guest.ScrollIntoView(box);
            box.Click();

            var count = i + 1;
            var msg = result.Text;
            if (count <= 5)
            {
                Assert.Contains($"{count} of 8. Take some time to prepare", msg);
            }
            else if (count < 8)
            {
                Assert.Contains($"Almost there: {8 - count} to go", msg);
                midProgressShot ??= RetestRecorder.Capture(guest, 11, "GDE-02", "ChecklistProgressAlmostThere");
            }
            else
            {
                Assert.Contains("You look ready to adopt", msg);
            }
        }
        var allCheckedShot = RetestRecorder.Capture(guest, 11, "GDE-02", "AllEightCheckedReady");

        guest.Driver.Navigate().Refresh();
        guest.WaitVisible(By.Id("readiness-result"));
        Assert.Contains("Tick each statement", guest.WaitVisible(By.Id("readiness-result")).Text);
        Assert.All(
            guest.Driver.FindElements(By.CssSelector("#readiness input[type='checkbox']")),
            b => Assert.False(b.Selected));
        RetestRecorder.RecordPassed(guest, 11, "GDE-02", "ChecklistClearedOnReload",
            "Message progressed 'Tick each statement...' -> '...Take some time to prepare' -> 'Almost there: N to go' -> 'You look ready to adopt', and reload reset all boxes.",
            midProgressShot!, allCheckedShot);
    }

    [Fact, TestPriority(2)]
    public async Task Step02_AdminDashboard_Cards_And_LiveCounts_ADM01_ADM02()
    {
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer1Session, fixture.Rescuer1);
        await fixture.RegisterAndConfirmAsync(fixture.Adopter1Session, fixture.Adopter1);

        fixture.AdminSession.ClearSession();
        new LoginPage(fixture.AdminSession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var queue = new AdminVerificationsPage(fixture.AdminSession);
        var review = new AdminReviewPage(fixture.AdminSession);
        foreach (var email in new[] { fixture.Rescuer1.Email, fixture.Adopter1.Email })
        {
            queue.OpenReviewForEmail(email);
            review.ApproveDocument("ValidId");
        }

        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);

        // Create Rescuer1 pets: PetOpen (Available Dog), PetFoster (Needs foster Cat), PetApplied (Available), PetChat (Available).
        var petForm = new PetFormPage(fixture.Rescuer1Session);
        var myPets = new MyPetsPage(fixture.Rescuer1Session);
        fixture.PetOpenId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetOpenName, "Dog", "Aspin", 14, "Male", "Medium", "Healthy", "Open dog for dashboard checks.", fixture.Files.PetJpg);

        petForm.OpenCreate();
        petForm.FillBasics(fixture.PetFosterName, "Cat", "Puspin", 7, "Female", "Small", "Healthy", "Needs foster cat for DSH-01.");
        petForm.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
        petForm.ChoosePhotos(fixture.Files.Pet2Jpg);
        petForm.SetHealthDetails(fosterNeeded: true);
        petForm.Save();
        fixture.PetFosterId = myPets.GetPetIdByName(fixture.PetFosterName);

        fixture.PetAppliedId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetAppliedName, "Cat", "Puspin", 9, "Male", "Small", "Healthy", "Cat for pending app.", fixture.Files.Pet3Png);
        fixture.PetChatId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetChatName, "Dog", "Aspin", 16, "Female", "Medium", "Healthy", "Dog for chat messages.", fixture.Files.PetJpg);

        // ADM-01: Open Admin Dashboard and verify cards + action buttons.
        var dashboard = new AdminDashboardPage(fixture.AdminSession);
        dashboard.Open();
        var cards = dashboard.GetCards();
        Assert.Equal(4, cards.Count);
        Assert.Equal(["Pending verifications", "Pending applications", "Suspended users", "Active listings"], cards.Select(c => c.Label).ToArray());

        Assert.NotNull(cards[0].Href);
        Assert.Null(cards[1].Href); // Pending applications is count-only
        Assert.NotNull(cards[2].Href);
        Assert.NotNull(cards[3].Href);
        var adm01DashShot = RetestRecorder.Capture(fixture.AdminSession, 11, "ADM-01", "AdminDashboardCards");

        dashboard.ClickCard("Pending verifications");
        Assert.Equal("Verification queue", fixture.AdminSession.WaitVisible(By.CssSelector("h1")).Text.Trim());

        dashboard.Open();
        dashboard.ClickCard("Suspended users");
        Assert.Equal("Users", fixture.AdminSession.WaitVisible(By.CssSelector("h1")).Text.Trim());
        Assert.True(fixture.AdminSession.WaitVisible(By.CssSelector("input[name='suspendedOnly']")).Selected);

        dashboard.Open();
        dashboard.ClickCard("Active listings");
        Assert.Equal("Listings", fixture.AdminSession.WaitVisible(By.CssSelector("h1")).Text.Trim());

        dashboard.Open();
        var buttons = dashboard.GetActionButtons();
        Assert.Equal(["Verification queue", "Users", "Listings", "Audit log"], buttons.Select(b => b.Label).ToArray());
        RetestRecorder.Record(11, "ADM-01", RetestRecorder.GetExpected("ADM-01"),
            "Admin Dashboard shows Pending verifications, Pending applications (count only), Suspended users, and Active listings cards, plus buttons to Verification queue, Users, Listings, and Audit log.",
            "PASSED", adm01DashShot);
        fixture.AdminSession.ClickAndWaitForReload(By.XPath("//main//a[normalize-space()='Audit log']"));
        Assert.Equal("Audit log", fixture.AdminSession.WaitVisible(By.CssSelector("h1")).Text.Trim());

        // ADM-02: Capture baseline counts -> register NewMember (uploads ID) & Adopter1 applies -> +1/+1 -> resolve -> back down.
        dashboard.Open();
        var baselineVerifications = dashboard.GetCardCount("Pending verifications");
        var baselineApplications = dashboard.GetCardCount("Pending applications");

        await fixture.RegisterAndConfirmAsync(fixture.Adopter1Session, fixture.NewMember);
        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.PetOpenId, "Application for ADM-02 live dashboard count.");

        dashboard.Open();
        Assert.Equal(baselineVerifications + 1, dashboard.GetCardCount("Pending verifications"));
        Assert.Equal(baselineApplications + 1, dashboard.GetCardCount("Pending applications"));
        var adm02UpShot = RetestRecorder.Capture(fixture.AdminSession, 11, "ADM-02", "DashboardCountsIncreased");

        queue.OpenReviewForEmail(fixture.NewMember.Email);
        review.ApproveDocument("ValidId");

        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.PetOpenId);
        reviews.RejectForApplicant(fixture.Adopter1.FullName);

        dashboard.Open();
        Assert.Equal(baselineVerifications, dashboard.GetCardCount("Pending verifications"));
        Assert.Equal(baselineApplications, dashboard.GetCardCount("Pending applications"));
        RetestRecorder.RecordPassed(fixture.AdminSession, 11, "ADM-02", "DashboardCountsRestored",
            $"Pending verifications and Pending applications increased from ({baselineVerifications}, {baselineApplications}) to ({baselineVerifications + 1}, {baselineApplications + 1}) and returned to ({baselineVerifications}, {baselineApplications}) after review.",
            adm02UpShot);
    }

    [Fact, TestPriority(3)]
    public void Step03_RescuerDashboard_Cards_And_WaitingBanner_DSH01_DSH02()
    {
        // Set up 1 approved chat with 1 unread message + 1 pending application on Rescuer1's pets,
        // leaving PetOpen (Available Dog) and PetFoster (Needs foster Cat) open -> Available pets = 2.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.PetChatId, "Adopting PetChat for DSH-01 unread messages.");
        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.PetChatId);
        reviews.ApproveForApplicant(fixture.Adopter1.FullName);

        var a1Chat = new AdopterApplicationsPage(fixture.Adopter1Session).ClickOpenChatForPet(fixture.PetChatName);
        var chatConvId = a1Chat.GetConversationId();
        a1Chat.SendTextWithButton($"DashboardMsg1 {fixture.RunId}");

        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.PetAppliedId, "Pending application for DSH-01.");

        // DSH-01: My pets shows Pending applications (1), Unread messages (1), Available pets (2), and Unread messages links to unread chats.
        var myPets = new MyPetsPage(fixture.Rescuer1Session);
        myPets.Open();

        int ReadSummaryCard(string label) =>
            int.Parse(fixture.Rescuer1Session.WaitVisible(
                By.XPath($"//main//a[contains(@class,'card') and .//*[normalize-space()='{label}']]//*[contains(@class,'fs-3')]")).Text.Trim());

        Assert.Equal(1, ReadSummaryCard("Pending applications"));
        Assert.Equal(1, ReadSummaryCard("Unread messages"));
        Assert.Equal(2, ReadSummaryCard("Available pets"));
        var dsh01MyPetsShot = RetestRecorder.Capture(fixture.Rescuer1Session, 11, "DSH-01", "MyPetsSummaryCards");

        // DSH-02: Yellow Waiting for you banner names what is waiting, stays dismissed on reload until something new arrives.
        var banner = fixture.Rescuer1Session.WaitVisible(By.Id("pending-banner"));
        Assert.Contains("Waiting for you:", banner.Text);
        Assert.Contains("1 pending application to review", banner.Text);
        Assert.Contains("1 unread message", banner.Text);

        fixture.Rescuer1Session.Click(By.CssSelector("#pending-banner button.btn-close"));
        fixture.Rescuer1Session.WaitUntil(d => d.FindElements(By.Id("pending-banner")).Count == 0, "Expected Waiting for you banner to close.");

        fixture.Rescuer1Session.Driver.Navigate().Refresh();
        fixture.Rescuer1Session.WaitVisible(By.Id("my-pets"));
        Assert.Empty(fixture.Rescuer1Session.Driver.FindElements(By.Id("pending-banner")));
        var dsh02DismissedShot = RetestRecorder.Capture(fixture.Rescuer1Session, 11, "DSH-02", "BannerStaysDismissedAfterReload");

        // Something new arrives (a 2nd unread message) -> banner comes back!
        a1Chat.Open(chatConvId);
        a1Chat.SendTextWithButton($"DashboardMsg2 {fixture.RunId}");
        fixture.Rescuer1Session.Driver.Navigate().Refresh();
        var returnedBanner = fixture.Rescuer1Session.WaitVisible(By.Id("pending-banner"));
        Assert.Contains("Waiting for you:", returnedBanner.Text);
        Assert.Contains("2 unread messages", returnedBanner.Text);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 11, "DSH-02", "BannerReturnedOnNewMessage",
            "Yellow Waiting for you banner named pending items, stayed closed after reload when dismissed, and returned when a new unread message arrived.",
            dsh02DismissedShot);

        // Clicking Unread messages card opens /Messages?show=unread with the unread chat.
        fixture.Rescuer1Session.ClickAndWaitForReload(By.XPath("//main//a[contains(@class,'card') and .//*[normalize-space()='Unread messages']]"));
        Assert.Contains("show=unread", fixture.Rescuer1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
        var inbox = new ChatInboxPage(fixture.Rescuer1Session);
        var unreadItems = inbox.GetItems();
        Assert.Contains(fixture.PetChatName, Assert.Single(unreadItems).Text);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 11, "DSH-01", "UnreadMessagesCardOpensUnreadChats",
            "My pets shows Pending applications (1), Unread messages (1), Available pets (2 across Dog + Cat), and clicking Unread messages opened the unread chat list.",
            dsh01MyPetsShot);
    }
}

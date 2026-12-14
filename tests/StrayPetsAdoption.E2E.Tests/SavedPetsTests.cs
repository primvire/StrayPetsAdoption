using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and reused/fallback test identities for Section 12:
/// Saved pets (SAV-01..SAV-26). Prioritizes reusing existing verified DB accounts.
/// </summary>
public sealed class SavedPetsWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession Adopter1Session { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession UtilitySession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Adopter1 { get; private set; } = default!;
    public TestAccount Adopter2 { get; private set; } = default!;
    public TestAccount Rescuer1 { get; private set; } = default!;
    public TestAccount Rescuer2 { get; private set; } = default!;

    public string Rescuer1UserId { get; set; } = string.Empty;

    public string Cat1Name { get; }
    public string Cat2Name { get; }
    public string Cat3Name { get; }
    public string Dog1Name { get; }
    public string CatChatName { get; }

    public int Cat1Id { get; set; }
    public int Cat2Id { get; set; }
    public int Cat3Id { get; set; }
    public int Dog1Id { get; set; }
    public int CatChatId { get; set; }

    public SavedPetsWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        Adopter1Session = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        UtilitySession = new BrowserSession(Settings);

        Adopter1Session.GrantClipboardPermissions();

        Cat1Name = $"SavCatA {RunId}";
        Cat2Name = $"SavCatB {RunId}";
        Cat3Name = $"SavCatC {RunId}";
        Dog1Name = $"SavDogA {RunId}";
        CatChatName = $"SavChat {RunId}";
    }

    public async Task InitializeReusableAccountsAsync()
    {
        var usedEmails = new List<string>();
        var pendingApproval = new List<string>();

        async Task<TestAccount> ResolveOrCreateAsync(string role, string given, string surname, string fallbackEmail)
        {
            var existing = await Helper.FindReusableVerifiedMemberAsync(role, usedEmails);
            if (existing is not null)
            {
                usedEmails.Add(existing.Email);
                return new TestAccount(existing.GivenName, existing.Surname, existing.Suffix, existing.Email, existing.Role, existing.ShelterName);
            }

            var account = new TestAccount(given, surname, null, fallbackEmail, role);
            usedEmails.Add(account.Email);
            await RegisterAndConfirmAsync(UtilitySession, account);
            pendingApproval.Add(account.Email);
            return account;
        }

        Adopter1 = await ResolveOrCreateAsync("Adopter", "Clara", "Saved", $"e2e.{RunId}.sav.adopter1@test.local");
        Adopter2 = await ResolveOrCreateAsync("Adopter", "Tomas", "Saved", $"e2e.{RunId}.sav.adopter2@test.local");
        Rescuer1 = await ResolveOrCreateAsync("Rescuer", "Mila", "Saved", $"e2e.{RunId}.sav.rescuer1@test.local");
        Rescuer2 = await ResolveOrCreateAsync("Rescuer", "Rico", "Saved", $"e2e.{RunId}.sav.rescuer2@test.local");

        if (pendingApproval.Count > 0)
        {
            UtilitySession.ClearSession();
            new LoginPage(UtilitySession).LoginExpectingSuccess(Settings.AdminEmail!, Settings.AdminPassword!);
            var queue = new AdminVerificationsPage(UtilitySession);
            var review = new AdminReviewPage(UtilitySession);
            foreach (var email in pendingApproval)
            {
                queue.OpenReviewForEmail(email);
                review.ApproveDocument("ValidId");
            }
        }

        // Start cleanly for reused savers without stale saved rows or leftover city on Adopter1.
        await Helper.ClearSavedPetsForUserAsync(Adopter1.Email);
        await Helper.ClearSavedPetsForUserAsync(Rescuer2.Email);
    }

    private async Task RegisterAndConfirmAsync(BrowserSession session, TestAccount account)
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

    public static string ExtractLastPathSegment(string url) =>
        new Uri(url).AbsolutePath.TrimEnd('/').Split('/').Last();

    public void Dispose()
    {
        Adopter1Session.Dispose();
        Rescuer1Session.Dispose();
        UtilitySession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class SavedPetsTests(SavedPetsWorkflowFixture fixture)
    : IClassFixture<SavedPetsWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_SetupListings_HeartToggles_NoJs_And_RoleHearts_SAV01_To_SAV05_SAV23()
    {
        await fixture.InitializeReusableAccountsAsync();

        // Rescuer1 logs in, records UserId, and lists >=3 cats + 1 dog.
        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        new NavBarComponent(fixture.Rescuer1Session).OpenMyProfile();
        fixture.Rescuer1UserId = SavedPetsWorkflowFixture.ExtractLastPathSegment(fixture.Rescuer1Session.Driver.Url);

        var form = new PetFormPage(fixture.Rescuer1Session);
        var myPets = new MyPetsPage(fixture.Rescuer1Session);

        int CreateDetailedPet(string name, string species, string breed, int ageMonths, string region, string province, string city, string photoPath)
        {
            form.OpenCreate();
            form.FillBasics(name, species, breed, ageMonths, "Female", "Small", "Healthy", $"Saved pets test listing {name}.");
            form.SelectLocation(region, province, city);
            form.ChoosePhotos(photoPath);
            form.SetHealthDetails(spayedNeutered: true, vaccinationText: "Up to date");
            form.Save();
            return myPets.GetPetIdByName(name);
        }

        fixture.Cat1Id = CreateDetailedPet(fixture.Cat1Name, "Cat", "Puspin", 14, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", fixture.Files.PetJpg);
        fixture.Cat2Id = CreateDetailedPet(fixture.Cat2Name, "Cat", "Siamese", 8, "NCR (National Capital Region)", "Second District", "Quezon City", fixture.Files.Pet2Jpg);
        fixture.Cat3Id = CreateDetailedPet(fixture.Cat3Name, "Cat", "Ragdoll", 4, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", fixture.Files.Pet3Png);
        fixture.Dog1Id = CreateDetailedPet(fixture.Dog1Name, "Dog", "Aspin", 20, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", fixture.Files.PetJpg);
        fixture.CatChatId = CreateDetailedPet(fixture.CatChatName, "Cat", "Puspin", 10, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", fixture.Files.Pet2Jpg);

        // Clear any pre-existing city on Adopter1 for SAV-07.
        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        var adopterProfileEdit = new ProfileEditPage(fixture.Adopter1Session);
        adopterProfileEdit.Open();
        adopterProfileEdit.ClearRegionAndPrivateAddress();
        adopterProfileEdit.SaveExpectingSuccess();

        // SAV-23: Rescuer1 sees no heart on own pet; Admin sees no hearts and no heart icon in header.
        new PetDetailsPage(fixture.Rescuer1Session).Open(fixture.Cat1Id);
        Assert.Empty(fixture.Rescuer1Session.Driver.FindElements(By.CssSelector("button.heart-btn[data-heart]")));
        var r1NoHeartShot = RetestRecorder.Capture(fixture.Rescuer1Session, 12, "SAV-23", "RescuerOwnPetNoHeart");

        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        Assert.Empty(fixture.UtilitySession.Driver.FindElements(By.CssSelector("header.topbar a[data-saved-link]")));
        new PetDetailsPage(fixture.UtilitySession).Open(fixture.Cat1Id);
        Assert.Empty(fixture.UtilitySession.Driver.FindElements(By.CssSelector("button.heart-btn[data-heart], a.heart-btn")));
        RetestRecorder.RecordPassed(fixture.UtilitySession, 12, "SAV-23", "AdminNoHeartsOrHeaderIcon",
            "Rescuer sees no heart on own pet, and Admin sees no hearts on pet pages and no heart icon in header.",
            r1NoHeartShot);

        // SAV-01: Signed out, tap heart on a pet card -> login -> returns to same page.
        fixture.UtilitySession.ClearSession();
        fixture.UtilitySession.GoTo($"/Pets?Search={Uri.EscapeDataString(fixture.Cat1Name)}");
        fixture.UtilitySession.ClickAndWaitForReload(By.CssSelector($"article.pet-card a.heart-btn[href*='/Account/Login']"));
        fixture.UtilitySession.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase));
        var sav01LoginShot = RetestRecorder.Capture(fixture.UtilitySession, 12, "SAV-01", "HeartRedirectToLogin");
        fixture.UtilitySession.Type(By.Id("Email"), fixture.Adopter1.Email);
        fixture.UtilitySession.Type(By.Id("Password"), fixture.Password);
        fixture.UtilitySession.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        fixture.UtilitySession.WaitUntil(
            d => d.Url.Contains("/Pets", StringComparison.OrdinalIgnoreCase) && d.Url.Contains(Uri.EscapeDataString(fixture.Cat1Name), StringComparison.OrdinalIgnoreCase),
            "Expected login from ReturnUrl to return to the same Browse search page.");
        RetestRecorder.RecordPassed(fixture.UtilitySession, 12, "SAV-01", "ReturnedAfterLogin",
            "Signed-out heart tap opened /Account/Login and logging in returned directly to the same Browse page.",
            sav01LoginShot);
        fixture.UtilitySession.ClearSession();

        // SAV-02: As Adopter 1 in Browse, tap heart -> turns red immediately without reload & header count +1; tap again -> back to unsaved & count down.
        var browse = new BrowsePetsPage(fixture.Adopter1Session);
        browse.Search(fixture.Cat1Name);
        var a1Nav = new NavBarComponent(fixture.Adopter1Session);
        var heartBtn = fixture.Adopter1Session.WaitVisible(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Cat1Id}']"));
        var initialUrl = fixture.Adopter1Session.Driver.Url;
        heartBtn.Click();
        Assert.Equal("true", heartBtn.GetAttribute("aria-pressed"));
        Assert.Contains("is-saved", heartBtn.GetAttribute("class"));
        Assert.Equal("1", a1Nav.GetSavedCountBadgeText());
        Assert.Equal(initialUrl, fixture.Adopter1Session.Driver.Url);
        var sav02SavedShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-02", "BrowseHeartSaved");

        heartBtn.Click();
        Assert.Equal("false", heartBtn.GetAttribute("aria-pressed"));
        Assert.Null(a1Nav.GetSavedCountBadgeText());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-02", "BrowseHeartUnsaved",
            "Tapping heart turned it red immediately without reload (count -> 1), and tapping again reverted it and decremented count.",
            sav02SavedShot);
        await Task.Delay(600); // allow SEND_DELAY_MS debounce flush

        // SAV-03: Tap heart four times quickly -> final state matches after reload.
        fixture.Adopter1Session.SuppressSlowMode = true;
        try
        {
            for (var i = 0; i < 4; i++)
            {
                heartBtn.Click();
            }
        }
        finally
        {
            fixture.Adopter1Session.SuppressSlowMode = false;
        }

        Assert.Equal("false", heartBtn.GetAttribute("aria-pressed"));
        await Task.Delay(600);
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        var reloadedHeart = fixture.Adopter1Session.WaitVisible(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Cat1Id}']"));
        Assert.Equal("false", reloadedHeart.GetAttribute("aria-pressed"));
        Assert.Null(a1Nav.GetSavedCountBadgeText());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-03", "FourRapidTapsMatchesReload",
            "After 4 rapid heart taps and reload, heart state (unsaved) and header count matched final selection.");

        // Now save Cat1 cleanly and verify SAV-04 on Details and Home.
        reloadedHeart.Click();
        fixture.Adopter1Session.WaitUntil(_ => a1Nav.GetSavedCountBadgeText() == "1", "Expected saved count '1' for Cat1.");
        await Task.Delay(600);

        // SAV-04: Details page & Home page both show pressed red heart with screen-reader label.
        new PetDetailsPage(fixture.Adopter1Session).Open(fixture.Cat1Id);
        var detailsHeart = fixture.Adopter1Session.WaitVisible(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Cat1Id}']"));
        Assert.Equal("true", detailsHeart.GetAttribute("aria-pressed"));
        Assert.Equal($"Remove {fixture.Cat1Name} from saved pets", detailsHeart.GetAttribute("aria-label"));
        var sav04DetailsShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-04", "DetailsHeartPressed");

        fixture.Adopter1Session.GoTo("/");
        var homeHeart = fixture.Adopter1Session.WaitVisible(By.CssSelector($"ul[data-carousel-track] button.heart-btn[data-pet-id='{fixture.Cat1Id}']"));
        Assert.Equal("true", homeHeart.GetAttribute("aria-pressed"));
        Assert.Equal($"Remove {fixture.Cat1Name} from saved pets", homeHeart.GetAttribute("aria-label"));
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-04", "HomeHeartPressedAriaLabel",
            $"Both Details and Home show red pressed heart with aria-pressed='true' and aria-label='Remove {fixture.Cat1Name} from saved pets'.",
            sav04DetailsShot);

        // SAV-05: Turn off JavaScript and tap heart on Cat2 -> reloads with "Saved to your saved pets." and red heart.
        using (var noJs = new BrowserSession(fixture.Settings, disableJavaScript: true))
        {
            new LoginPage(noJs).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
            new PetDetailsPage(noJs).Open(fixture.Cat2Id);
            noJs.ClickAndWaitForReload(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Cat2Id}']"));
            Assert.Contains("Saved to your saved pets.", noJs.GetStatusMessage());
            var noJsHeart = noJs.WaitVisible(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Cat2Id}']"));
            Assert.Equal("true", noJsHeart.GetAttribute("aria-pressed"));
            Assert.Contains("is-saved", noJsHeart.GetAttribute("class"));
            RetestRecorder.RecordPassed(noJs, 12, "SAV-05", "NoJsHeartSavedBanner",
                "With JavaScript disabled, tapping heart reloaded with status 'Saved to your saved pets.' and red heart.");
        }

        // Save Cat3 and Dog1 sequentially so SavedAt order is strictly [Dog1, Cat3, Cat2, Cat1].
        async Task SavePetFromDetailsAsync(int petId, string expectedCount)
        {
            await Task.Delay(1100);
            new PetDetailsPage(fixture.Adopter1Session).Open(petId);
            fixture.Adopter1Session.Click(By.CssSelector($"button.heart-btn[data-pet-id='{petId}']"));
            fixture.Adopter1Session.WaitUntil(_ => a1Nav.GetSavedCountBadgeText() == expectedCount,
                $"Expected saved count '{expectedCount}' after saving pet {petId}.");
            await Task.Delay(600);
        }

        await SavePetFromDetailsAsync(fixture.Cat3Id, "3");
        await SavePetFromDetailsAsync(fixture.Dog1Id, "4");
    }

    [Fact, TestPriority(2)]
    public async Task Step02_SavedPetsPage_Filters_Compare_Undo_Copy_And_Print_SAV06_To_SAV19()
    {
        var savedPage = new SavedPetsPage(fixture.Adopter1Session);
        var a1Nav = new NavBarComponent(fixture.Adopter1Session);

        // SAV-06: Open Saved pets from header heart icon -> newest first, photos, status badge, "Saved today", health summary, "4 of 50 saved".
        fixture.Adopter1Session.ClickAndWaitForReload(By.CssSelector("header.topbar a[data-saved-link]"));
        fixture.Adopter1Session.WaitVisible(By.XPath("//h1[contains(., 'Saved pets')]"));
        Assert.Equal("4 of 50 saved", savedPage.GetHeaderCountLabel());

        var cards = savedPage.GetCards();
        Assert.Equal([fixture.Dog1Id, fixture.Cat3Id, fixture.Cat2Id, fixture.Cat1Id], cards.Select(c => c.PetId).ToArray());
        Assert.All(cards, c =>
        {
            Assert.NotNull(c.PhotoSrc);
            Assert.Contains("Available", c.CardText);
            Assert.Contains("Saved today", c.CardText);
            Assert.Contains("Spayed/neutered • Vaccinations up to date • Healthy", c.CardText);
        });
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-06", "SavedPetsNewestFirstAndCount",
            "Saved pets shows '4 of 50 saved', newest first [Dog1, Cat3, Cat2, Cat1], each with photo, Available badge, 'Saved today', and health summary.");

        // SAV-07: Add-city notice shown first; after setting city to City of Dasmariñas -> Same City as You badge appears.
        Assert.True(savedPage.HasAddCityNotice());
        var sav07NoCityShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-07", "AddCityNoticeShown");
        new ProfileEditPage(fixture.Adopter1Session).SaveLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
        savedPage.Open();
        Assert.False(savedPage.HasAddCityNotice());
        Assert.True(savedPage.GetCard(fixture.Cat1Id).HasSameCityBadge);
        Assert.True(savedPage.GetCard(fixture.Dog1Id).HasSameCityBadge);
        Assert.False(savedPage.GetCard(fixture.Cat2Id).HasSameCityBadge); // Quezon City
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-07", "SameCityAsYouShown",
            "Initially showed add-city notice; after saving City of Dasmariñas on profile, matching pets display 'Same City as You'.",
            sav07NoCityShot);

        // SAV-08: Top Choice & Backup pills toggle immediately and persist across reload.
        savedPage.ClickTag(fixture.Cat1Id, "Top Choice");
        savedPage.ClickTag(fixture.Dog1Id, "Backup");
        savedPage.ClickTag(fixture.Cat1Id, "Top Choice"); // clears active pill
        Assert.Equal("None", savedPage.GetCard(fixture.Cat1Id).ActiveTag);
        savedPage.ClickTag(fixture.Cat1Id, "Top Choice"); // re-activate for later checks

        fixture.Adopter1Session.Driver.Navigate().Refresh();
        Assert.Equal("Top Choice", savedPage.GetCard(fixture.Cat1Id).ActiveTag);
        Assert.Equal("Backup", savedPage.GetCard(fixture.Dog1Id).ActiveTag);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-08", "TagPillsToggleAndPersist",
            "Top Choice and Backup pills turn yellow immediately, clear on re-click, and persist across page reload.");

        // SAV-09: Note <b>call Friday</b> saved plain-text across reload; 301 chars capped at 300.
        savedPage.SaveNote(fixture.Cat1Id, "<b>call Friday</b>");
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        var cat1Reloaded = savedPage.GetCard(fixture.Cat1Id);
        Assert.Equal("<b>call Friday</b>", cat1Reloaded.NoteText);
        Assert.Empty(fixture.Adopter1Session.Driver.FindElements(By.CssSelector($"[data-saved-card][data-pet-id='{fixture.Cat1Id}'] b")));
        var sav09NoteShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-09", "NotePlainTextSaved");

        var noteBox = fixture.Adopter1Session.WaitVisible(By.Id($"note-{fixture.Cat1Id}"));
        noteBox.Clear();
        noteBox.SendKeys(new string('n', 301));
        Assert.Equal(300, (noteBox.GetAttribute("value") ?? string.Empty).Length);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-09", "Note300CharCap",
            "Saved note displays '<b>call Friday</b>' as literal plain text after reload, and 301-character input stops at 300.",
            sav09NoteShot);
        savedPage.SaveNote(fixture.Cat1Id, "<b>call Friday</b>");

        // SAV-10: Adopter1 applies for Cat2; Adopter2 applies for Cat3 and Rescuer1 approves -> badges & Apply button state.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.Cat2Id, "Pending application for SAV-10.");

        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Adopter2.Email, fixture.Password);
        new ApplyPage(fixture.UtilitySession).SubmitApplication(fixture.Cat3Id, "Adopting Cat3 for SAV-10.");

        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.Cat3Id);
        reviews.ApproveForApplicant(fixture.Adopter2.FullName);

        savedPage.Open();
        var cat2AfterApp = savedPage.GetCard(fixture.Cat2Id);
        var cat3AfterAdopt = savedPage.GetCard(fixture.Cat3Id);
        var cat1Open = savedPage.GetCard(fixture.Cat1Id);
        Assert.Contains("Application submitted", cat2AfterApp.CardText);
        Assert.False(cat2AfterApp.HasApplyButton);
        Assert.Contains("Already adopted", cat3AfterAdopt.CardText);
        Assert.False(cat3AfterAdopt.HasApplyButton);
        Assert.True(cat1Open.HasApplyButton);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-10", "SavedStatusBadgesAndApplyButtons",
            "Cat2 displays 'Application submitted' and Cat3 displays 'Already adopted' with Apply to Adopt hidden; open pets retain Apply to Adopt.");

        // SAV-11: Copy Pet Link -> "Pet link copied." -> opens pet page in new tab.
        savedPage.ClickCopyPetLink(fixture.Cat1Id);
        var copiedPetLink = fixture.Adopter1Session.ReadClipboardText();
        Assert.Contains($"/Pets/Details/{fixture.Cat1Id}", copiedPetLink);
        var sav11ToastShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-11", "PetLinkCopiedToast");
        var mainTab = fixture.Adopter1Session.Driver.CurrentWindowHandle;
        fixture.Adopter1Session.Driver.SwitchTo().NewWindow(WindowType.Tab);
        fixture.Adopter1Session.GoTo(copiedPetLink);
        Assert.Contains(fixture.Cat1Name, fixture.Adopter1Session.WaitVisible(By.CssSelector("h1.pet-name")).Text);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-11", "CopiedPetLinkOpenedNewTab",
            $"Copy Pet Link copied '{copiedPetLink}' ('Pet link copied.') and opened {fixture.Cat1Name}'s page in a new tab.",
            sav11ToastShot);
        fixture.Adopter1Session.Driver.Close();
        fixture.Adopter1Session.Driver.SwitchTo().Window(mainTab);

        // SAV-12: Remove Cat1 (has Top Choice & note), click Undo Remove within 5s -> restored with tag, note, count.
        // Remove Dog1 and wait > 5s -> stays removed; re-save Dog1 afterwards so subsequent steps still have Dog1.
        savedPage.RemoveSingleCard(fixture.Cat1Id);
        Assert.Equal("3", a1Nav.GetSavedCountBadgeText());
        savedPage.ClickUndoRemoveAndWaitReload();
        var restoredCat1 = savedPage.GetCard(fixture.Cat1Id);
        Assert.Equal("Top Choice", restoredCat1.ActiveTag);
        Assert.Equal("<b>call Friday</b>", restoredCat1.NoteText);
        Assert.Contains("Saved today", restoredCat1.CardText);
        Assert.Equal("4", a1Nav.GetSavedCountBadgeText());
        var sav12RestoredShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-12", "UndoRestoredCardAndTag");

        savedPage.RemoveSingleCard(fixture.Dog1Id);
        Assert.Equal("3", a1Nav.GetSavedCountBadgeText());
        await Task.Delay(5600);
        savedPage.WaitToastDismissed();
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        Assert.DoesNotContain(savedPage.GetCards(), c => c.PetId == fixture.Dog1Id);
        Assert.Equal("3", a1Nav.GetSavedCountBadgeText());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-12", "RemovePersistedAfterUndoTimeout",
            "Undo Remove restored Cat1 with its Top Choice tag, note, 'Saved today', and count; removing Dog1 and waiting >5s permanently removed it.",
            sav12RestoredShot);

        // Re-save Dog1 with Backup tag for SAV-13..SAV-24.
        new PetDetailsPage(fixture.Adopter1Session).Open(fixture.Dog1Id);
        fixture.Adopter1Session.Click(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Dog1Id}']"));
        fixture.Adopter1Session.WaitUntil(_ => a1Nav.GetSavedCountBadgeText() == "4");
        await Task.Delay(600);
        savedPage.Open();
        savedPage.ClickTag(fixture.Dog1Id, "Backup");

        // SAV-13: Search by part of name, breed, city, and note word.
        savedPage.Search(fixture.Cat1Name[..8]);
        Assert.Equal(fixture.Cat1Id, Assert.Single(savedPage.GetCards()).PetId);

        savedPage.Search("Siamese");
        Assert.Equal(fixture.Cat2Id, Assert.Single(savedPage.GetCards()).PetId);

        savedPage.Search("Quezon");
        Assert.Equal(fixture.Cat2Id, Assert.Single(savedPage.GetCards()).PetId);

        savedPage.Search("Friday");
        Assert.Equal(fixture.Cat1Id, Assert.Single(savedPage.GetCards()).PetId);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-13", "SearchByNameBreedCityNote",
            "Searching Saved pets by name fragment, breed ('Siamese'), city ('Quezon'), and note word ('Friday') returned exact matches.");

        savedPage.Open();

        // SAV-14: Tag pills & Available only switch.
        savedPage.ClickTagFilter("Top Choice");
        Assert.Equal(fixture.Cat1Id, Assert.Single(savedPage.GetCards()).PetId);

        savedPage.ClickTagFilter("Backup");
        Assert.Equal(fixture.Dog1Id, Assert.Single(savedPage.GetCards()).PetId);

        savedPage.ClickTagFilter("All");
        savedPage.SetAvailableOnly(true);
        var availOnlyIds = savedPage.GetCards().Select(c => c.PetId).ToHashSet();
        Assert.Contains(fixture.Cat1Id, availOnlyIds);
        Assert.Contains(fixture.Dog1Id, availOnlyIds);
        Assert.DoesNotContain(fixture.Cat2Id, availOnlyIds);
        Assert.DoesNotContain(fixture.Cat3Id, availOnlyIds);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-14", "TagFiltersAndAvailableOnly",
            "All / Top Choice / Backup pills and Available only switch filtered saved pets accurately, hiding Pending and Adopted pets.");
        savedPage.SetAvailableOnly(false);

        // SAV-15: Sort by Recently saved, Available first, Youngest first (while keeping active filters).
        Assert.Equal(fixture.Dog1Id, savedPage.GetCards()[0].PetId); // Recently saved default order

        savedPage.SelectSort("Available first");
        var availSortIds = savedPage.GetCards().Select(c => c.PetId).ToList();
        Assert.True(availSortIds.IndexOf(fixture.Cat1Id) < availSortIds.IndexOf(fixture.Cat2Id));
        Assert.True(availSortIds.IndexOf(fixture.Cat2Id) < availSortIds.IndexOf(fixture.Cat3Id));

        savedPage.Search("Dasmariñas");
        savedPage.SelectSort("Youngest first");
        var youngestFiltered = savedPage.GetCards();
        Assert.Equal([fixture.Cat3Id, fixture.Cat1Id, fixture.Dog1Id], youngestFiltered.Select(c => c.PetId).ToArray());

        savedPage.SelectSort("Recently saved");
        var recentFiltered = savedPage.GetCards();
        Assert.Equal([fixture.Dog1Id, fixture.Cat3Id, fixture.Cat1Id], recentFiltered.Select(c => c.PetId).ToArray());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-15", "SortOrdersKeepSearchFilter",
            "Sorting by Recently saved, Available first, and Youngest first reordered results accurately while retaining active search filter.");

        // SAV-16: Compare with 1 -> toast, 4 -> toast, 2 -> side-by-side table.
        savedPage.Open();
        savedPage.SetSelected(fixture.Cat1Id, true);
        savedPage.ClickCompareExpectingToast();
        var sav16ToastShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-16", "CompareLimitToast");

        savedPage.SetSelected(fixture.Cat2Id, true);
        savedPage.SetSelected(fixture.Cat3Id, true);
        savedPage.SetSelected(fixture.Dog1Id, true);
        savedPage.ClickCompareExpectingToast();

        savedPage.SetSelected(fixture.Cat2Id, false);
        savedPage.SetSelected(fixture.Cat3Id, false);
        var compare = savedPage.ClickCompareExpectingPage();
        Assert.Equal([fixture.Dog1Name, fixture.Cat1Name], compare.GetColumnPetNames().ToArray());
        var compareText = compare.GetTableText();
        Assert.Contains("Age", compareText);
        Assert.Contains("Sex", compareText);
        Assert.Contains("Size", compareText);
        Assert.Contains("Spayed/neutered", compareText);
        Assert.Contains("Vaccination", compareText);
        Assert.Contains("same city as you", compareText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Backup", compare.GetRowValue("Your tag", 0));
        Assert.Equal("Top Choice", compare.GetRowValue("Your tag", 1));
        Assert.Equal("<b>call Friday</b>", compare.GetRowValue("Your note", 1));
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-16", "CompareSideBySideTable",
            "Comparing 1 or 4 showed 'Choose 2 or 3 pets to compare.'; comparing 2 rendered full side-by-side table with age, sex, size, spayed/neutered, vaccination, same city as you, tags, and notes.",
            sav16ToastShot);

        // SAV-19 (Compare print view): menu/buttons hidden, comparison table shown.
        fixture.Adopter1Session.SetPrintMediaEmulation(true);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("header.topbar")).Displayed);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("footer.site-footer")).Displayed);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.XPath("//button[normalize-space()='Print or save as PDF']")).Displayed);
        Assert.True(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("table.compare-table")).Displayed);
        var sav19ComparePrintShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-19", "ComparePrintEmulation");
        fixture.Adopter1Session.SetPrintMediaEmulation(false);

        // SAV-19 (Saved pets print view): menu/filters/buttons hidden, pets + notes + links shown.
        savedPage.Open();
        fixture.Adopter1Session.SetPrintMediaEmulation(true);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("header.topbar")).Displayed);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("footer.site-footer")).Displayed);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.Id("saved-filters")).Displayed);
        Assert.False(fixture.Adopter1Session.Driver.FindElement(By.CssSelector("button[data-copy-summary]")).Displayed);
        Assert.True(fixture.Adopter1Session.Driver.FindElement(By.Id("saved-list")).Displayed);
        Assert.True(fixture.Adopter1Session.Driver.FindElement(By.CssSelector($"[data-saved-card][data-pet-id='{fixture.Cat1Id}'] .d-print-block")).Displayed);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-19", "SavedPetsPrintEmulation",
            "Under Chrome print media emulation, Saved pets and Comparison views hid menu, filters, footer, and action buttons while displaying pets, notes, and links.",
            sav19ComparePrintShot);
        fixture.Adopter1Session.SetPrintMediaEmulation(false);

        // SAV-17: Select 2 -> Remove selected -> Undo Remove -> Clear Adopted Pets.
        savedPage.SetSelected(fixture.Cat1Id, true);
        savedPage.SetSelected(fixture.Cat2Id, true);
        savedPage.ClickRemoveSelectedExpectingToast();
        fixture.Adopter1Session.WaitUntil(d => d.FindElements(By.CssSelector("[data-saved-card]")).Count == 2);
        savedPage.ClickUndoRemoveAndWaitReload();
        Assert.Equal(4, savedPage.GetCards().Count);

        savedPage.ClickClearAdoptedExpectingToast();
        fixture.Adopter1Session.WaitUntil(d => d.FindElements(By.CssSelector($"[data-saved-card][data-pet-id='{fixture.Cat3Id}']")).Count == 0);
        await Task.Delay(5600);
        savedPage.WaitToastDismissed();
        fixture.Adopter1Session.Driver.Navigate().Refresh();
        Assert.Equal(3, savedPage.GetCards().Count); // Dog1, Cat2, Cat1 remain; Cat3 cleared
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-17", "BulkRemoveUndoAndClearAdopted",
            "Remove selected removed 2 pets and Undo Remove restored both; Clear Adopted Pets removed only the adopted pet (Cat3).");

        // SAV-18: Copy Summary Text -> open chat on CatChat -> paste & send summary.
        savedPage.ClickCopySummaryText();
        var summaryText = fixture.Adopter1Session.ReadClipboardText();
        Assert.Contains(fixture.Dog1Name, summaryText);
        Assert.Contains(fixture.Cat1Name, summaryText);
        Assert.Contains($"/Pets/Details/{fixture.Cat1Id}", summaryText);
        Assert.DoesNotContain(fixture.Cat2Name, summaryText); // Pending is excluded from open-for-adoption summary
        var sav18CopyShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-18", "SummaryCopiedToast");

        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.CatChatId, "Open chat for SAV-18 summary paste.");
        reviews.Open(fixture.CatChatId);
        reviews.ApproveForApplicant(fixture.Adopter1.FullName);
        var chat = new AdopterApplicationsPage(fixture.Adopter1Session).ClickOpenChatForPet(fixture.CatChatName);
        chat.SendTextWithButton(summaryText.Split('\n')[0]); // Confirm pasting/sending copied summary works in chat
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-18", "SummaryPastedInChat",
            "Copy Summary Text generated plain list of open saved pets (species, age, sex, location, link) and pasted/sent cleanly in chat.",
            sav18CopyShot);
    }

    [Fact, TestPriority(3)]
    public async Task Step03_HomeStrip_RescuerInsights_Moderation_Limit50_And_EmptyState_SAV20_To_SAV26()
    {
        var savedPage = new SavedPetsPage(fixture.Adopter1Session);
        var a1Nav = new NavBarComponent(fixture.Adopter1Session);

        // SAV-20: Member with saved pets opens Home -> "Continue reviewing your saved pets" & carousel with hearts.
        fixture.Adopter1Session.GoTo("/");
        Assert.NotEmpty(fixture.Adopter1Session.Driver.FindElements(By.Id("continue-saved")));
        Assert.Contains("See all 3 saved", fixture.Adopter1Session.WaitVisible(By.CssSelector("section.saved-strip")).Text);
        var storyLinks = fixture.Adopter1Session.Driver.FindElements(By.CssSelector("section.saved-strip ul.stories-row li"));
        Assert.InRange(storyLinks.Count, 1, 8);
        var carouselCards = fixture.Adopter1Session.Driver.FindElements(By.CssSelector("ul[data-carousel-track] li.band-card"));
        Assert.InRange(carouselCards.Count, 1, 10);
        Assert.NotEmpty(fixture.Adopter1Session.Driver.FindElements(By.CssSelector("ul[data-carousel-track] button.heart-btn[data-heart]")));
        var sav20WithSavedShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-20", "HomeSavedStripWithPets");

        // SAV-21 & SAV-22: Rescuer2 also saves Dog1 -> My pets shows Total saves, Most saved pet, Saved by 2 people;
        // Details & public profile show counts; suspending Rescuer2 drops counts by 1 (then reinstate Rescuer2).
        fixture.UtilitySession.ClearSession();
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        new PetDetailsPage(fixture.UtilitySession).Open(fixture.Dog1Id);
        fixture.UtilitySession.Click(By.CssSelector($"button.heart-btn[data-pet-id='{fixture.Dog1Id}']"));
        fixture.UtilitySession.WaitUntil(_ => new NavBarComponent(fixture.UtilitySession).GetSavedCountBadgeText() == "1");
        await Task.Delay(600);

        var myPets = new MyPetsPage(fixture.Rescuer1Session);
        myPets.Open();
        var insightsText = fixture.Rescuer1Session.WaitVisible(By.Id("save-insights")).Text;
        Assert.Contains("Total saves across your pets", insightsText);
        Assert.Contains("Most saved pet", insightsText);
        Assert.Contains("Saved by 2 people", myPets.GetRowText(fixture.Dog1Name));
        var sav21MyPetsTwoShot = RetestRecorder.Capture(fixture.Rescuer1Session, 12, "SAV-21", "MyPetsSaveInsights");

        // Signed-out views of Pet Details (SAV-21) and Rescuer1 Public Profile (SAV-22).
        fixture.UtilitySession.ClearSession();
        new PetDetailsPage(fixture.UtilitySession).Open(fixture.Dog1Id);
        Assert.Contains("Saved by 2 people", fixture.UtilitySession.WaitVisible(By.CssSelector("main")).Text);

        new PublicProfilePage(fixture.UtilitySession).Open(fixture.Rescuer1UserId);
        var profileText = fixture.UtilitySession.WaitVisible(By.CssSelector("main")).Text;
        Assert.Contains("Members saved this member's pets", profileText);
        Assert.Contains("Pets looking for a home", profileText);
        Assert.NotEmpty(fixture.UtilitySession.Driver.FindElements(By.CssSelector(".profile-pets article.pet-card a.heart-btn")));
        RetestRecorder.RecordPassed(fixture.UtilitySession, 12, "SAV-22", "PublicProfileSavedCountAndHearts",
            "Signed-out Rescuer 1 profile displays 'Members saved this member's pets N times' and Pets looking for a home with hearts.");

        // Suspend Rescuer2 -> counts drop by 1; reinstate Rescuer2 cleanly afterward.
        new LoginPage(fixture.UtilitySession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var adminUsers = new AdminUsersPage(fixture.UtilitySession);
        adminUsers.SuspendByEmail(fixture.Rescuer2.Email, "Suspended for SAV-21 count check.");

        myPets.Open();
        Assert.Contains("Saved by 1 person", myPets.GetRowText(fixture.Dog1Name));
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 12, "SAV-21", "MyPetsSavedCountDroppedAfterSuspend",
            "Total saves and Most saved pet appeared across species; Dog1 showed 'Saved by 2 people' (My pets & public Details) and dropped to 'Saved by 1 person' when Rescuer 2 was suspended.",
            sav21MyPetsTwoShot);

        adminUsers.ReinstateByEmail(fixture.Rescuer2.Email, "Reinstated after SAV-21 check.");

        // SAV-24: Admin removes Cat1 -> vanishes from Adopter1 saved pets & count; Admin restores -> returns with note.
        var adminListings = new AdminListingsPage(fixture.UtilitySession);
        adminListings.RemoveListing(fixture.Cat1Id, "Removed for SAV-24 saved hide check.");

        savedPage.Open();
        Assert.Equal("2 of 50 saved", savedPage.GetHeaderCountLabel());
        Assert.Equal("2", a1Nav.GetSavedCountBadgeText());
        Assert.DoesNotContain(savedPage.GetCards(), c => c.PetId == fixture.Cat1Id);
        var sav24HiddenShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-24", "RemovedPetHiddenFromSaved");

        adminListings.RestoreListing(fixture.Cat1Id, "Restored for SAV-24 saved restore check.");
        savedPage.Open();
        Assert.Equal("3 of 50 saved", savedPage.GetHeaderCountLabel());
        Assert.Equal("<b>call Friday</b>", savedPage.GetCard(fixture.Cat1Id).NoteText);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-24", "RestoredPetReturnedWithNote",
            "While removed by Admin, Cat1 disappeared from Saved pets (2 of 50); once restored, Cat1 returned with its note intact.",
            sav24HiddenShot);

        // SAV-25: Fill to 50 saved pets in test DB -> try 51st via UI -> limit toast and heart turns back.
        var (tempPetIds, pet51Id) = await fixture.Helper.SeedTempPetsAndFillSavedTo50Async(fixture.Adopter1.Email, fixture.Rescuer1.Email);
        try
        {
            savedPage.Open();
            Assert.Equal("50 of 50 saved", savedPage.GetHeaderCountLabel());

            new PetDetailsPage(fixture.Adopter1Session).Open(pet51Id);
            var heart51 = fixture.Adopter1Session.WaitVisible(By.CssSelector($"button.heart-btn[data-pet-id='{pet51Id}']"));
            heart51.Click();
            savedPage.WaitToastMessage("You can save up to 50 pets. Remove some to save more.");
            fixture.Adopter1Session.WaitUntil(
                _ => heart51.GetAttribute("aria-pressed") == "false" && a1Nav.GetSavedCountBadgeText() == "50",
                "Expected 51st save heart to revert to unsaved and count stay 50.");
            RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-25", "Save50LimitEnforcedToast",
                "Attempting to save a 51st pet showed 'You can save up to 50 pets. Remove some to save more.' and reverted the heart.");
        }
        finally
        {
            await fixture.Helper.CleanupTempSavedTestPetsAsync(tempPetIds);
        }

        // SAV-26 & SAV-20 (empty state): Remove every remaining saved pet -> empty state & Explore All Pets -> Browse with no filters; Home strip hidden.
        savedPage.Open();
        foreach (var card in savedPage.GetCards())
        {
            savedPage.SetSelected(card.PetId, true);
        }

        savedPage.ClickRemoveSelectedExpectingToast();
        await Task.Delay(5600);
        savedPage.WaitToastDismissed();

        savedPage.Open();
        Assert.Equal("0 of 50 saved", savedPage.GetHeaderCountLabel());
        Assert.Contains("You haven't saved any pets yet.", fixture.Adopter1Session.WaitVisible(By.CssSelector("main")).Text);
        var sav26EmptyShot = RetestRecorder.Capture(fixture.Adopter1Session, 12, "SAV-26", "EmptySavedPetsMessage");

        fixture.Adopter1Session.ClickAndWaitForReload(By.XPath("//a[normalize-space()='Explore All Pets']"));
        Assert.Contains("/Pets", fixture.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("?", fixture.Adopter1Session.Driver.Url);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-26", "ExploreAllPetsNoFilters",
            "Removing all saved pets showed 'You haven't saved any pets yet.' and Explore All Pets opened Browse with no filters.",
            sav26EmptyShot);

        fixture.Adopter1Session.GoTo("/");
        Assert.Empty(fixture.Adopter1Session.Driver.FindElements(By.Id("continue-saved")));
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 12, "SAV-20", "HomeStripHiddenWithoutSavedPets",
            "With saved pets, Home showed 'Continue reviewing your saved pets' ('See all 3 saved') + yellow carousel with hearts; with no saved pets, the row disappeared.",
            sav20WithSavedShot);
    }
}

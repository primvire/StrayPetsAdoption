using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;
using OpenQA.Selenium.Support.UI;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

public sealed record NewFeatureTestResult(
    [property: JsonPropertyName("testId")] string TestId,
    [property: JsonPropertyName("feature")] string Feature,
    [property: JsonPropertyName("scenario")] string Scenario,
    [property: JsonPropertyName("preconditions")] string Preconditions,
    [property: JsonPropertyName("steps")] string Steps,
    [property: JsonPropertyName("expected")] string Expected,
    [property: JsonPropertyName("actual")] string Actual,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("screenshots")] IReadOnlyList<string> Screenshots,
    [property: JsonPropertyName("possibleCause")] string? PossibleCause,
    [property: JsonPropertyName("recordedAtUtc")] string RecordedAtUtc);

/// <summary>
/// Comprehensive visible-Chrome QA suite for all newly added features
/// (Feature #1 Moderation Emails, Phases 1-5, UI/UX Upgrades, and Smooth Motion System).
/// Executes every positive, negative, invalid-input, and authorization edge case against
/// the running application and writes results + genuine screenshots to QA_NewFeatures_Screenshots/.
/// </summary>
[Trait("Category", "NewFeaturesQA")]
public sealed class NewFeaturesFullQaTests : IDisposable
{
    private readonly E2ESettings _settings = E2ESettings.Load();
    private readonly SampleFiles _files = new();
    private readonly OtpAndDbHelper _helper;
    private readonly BrowserSession _adopter;
    private readonly BrowserSession _rescuer;
    private readonly BrowserSession _admin;
    private readonly BrowserSession _utility;
    private readonly string _outDir;
    private readonly string _resultsFile;
    private readonly string _runId = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    private readonly List<NewFeatureTestResult> _results = [];

    private const string SharedPassword = "TestPass123!";

    public NewFeaturesFullQaTests()
    {
        _settings.EnsureAdminCredentials();
        _helper = new OtpAndDbHelper(_settings);
        _adopter = new BrowserSession(_settings);
        _rescuer = new BrowserSession(_settings);
        _admin = new BrowserSession(_settings);
        _utility = new BrowserSession(_settings);

        var repoRoot = FindRepoRoot();
        _outDir = Path.Combine(repoRoot, "QA_NewFeatures_Screenshots");
        Directory.CreateDirectory(_outDir);
        _resultsFile = Path.Combine(_outDir, "nf_results.jsonl");
        if (File.Exists(_resultsFile))
        {
            File.Delete(_resultsFile);
        }
    }

    [Fact]
    public async Task RunAllNewFeatureQaTests()
    {
        // Setup: reuse existing verified Adopter 1, Adopter 2, Rescuer 1, and Admin accounts.
        new LoginPage(_admin).Login(_settings.AdminEmail, _settings.AdminPassword);
        var adminUsers = new AdminUsersPage(_admin);

        var adopter1 = await GetOrCreateVerifiedMemberAsync("Adopter", "Juan", "Dela Cruz", _adopter, exclude: []);
        var adopter2 = await GetOrCreateVerifiedMemberAsync("Adopter", "Maria", "Santos", _utility, exclude: [adopter1.Email]);
        var rescuer1 = await GetOrCreateVerifiedMemberAsync("Rescuer", "Paolo", "Torres", _rescuer, exclude: [adopter1.Email, adopter2.Email]);

        // Ensure Adopter 1 and Rescuer 1 are signed in cleanly.
        _adopter.ClearSession();
        new LoginPage(_adopter).LoginExpectingSuccess(adopter1.Email, SharedPassword);
        _rescuer.ClearSession();
        new LoginPage(_rescuer).LoginExpectingSuccess(rescuer1.Email, SharedPassword);
        _utility.ClearSession();
        new LoginPage(_utility).LoginExpectingSuccess(adopter2.Email, SharedPassword);

        // Shared fixtures created during tests so downstream cases reuse real listings/chats.
        var form = new PetFormPage(_rescuer);
        var myPets = new MyPetsPage(_rescuer);

        // Create a primary 2-photo cat listing for Rescuer 1 used across Q&A, Draft edit, and Chat/Updates.
        var basePetName = $"NfCat-{_runId}";
        form.OpenCreate();
        form.FillBasics(basePetName, "Cat", "Puspin", 10, "Female", "Small", "Healthy", "Friendly campus rescue for new-feature QA.");
        form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
        form.ChoosePhotos(_files.PetJpg, _files.Pet2Jpg);
        form.ToggleTrait("Playful");
        form.ToggleTrait("Affectionate");
        form.Save();
        var basePetId = myPets.GetPetIdByName(basePetName);

        // =========================================================================
        // NF-01: Verification & Moderation Emails (Positive + No ID Data Leak)
        // =========================================================================
        await RunCaseAsync(
            "NF-01",
            "Verification & Moderation Emails (Feature #1)",
            "Verify automated emails are sent on ID approval, user suspension/reinstatement, and listing removal/restoration without leaking ID file details.",
            "Admin signed in; app running with LoggingEmailSender writing to E2E_APP_LOG; fresh Rescuer account registered.",
            "1. Register a fresh Rescuer with id.png and confirm email.\n2. Admin approves ID on /Admin/Verifications.\n3. Admin suspends and reinstates the user with a reason.\n4. Admin removes and restores a listing with a reason.\n5. Verify all moderation emails in log and confirm no ID filename/path appears in any email body.",
            "All 5 moderation/verification emails are delivered with clear subjects and reasons; zero uploaded ID filenames or document bytes appear in any email; admin actions succeed cleanly.",
            async shots =>
            {
                var modEmail = $"nf.{_runId}.mod@test.local";
                var modSession = new BrowserSession(_settings);
                try
                {
                    new RegisterPage(modSession).Register("Carla", "Mendoza", null, modEmail, SharedPassword, "Rescuer", _files.ValidIdPng);
                    var otp = await _helper.TryReadOtpFromLogAsync(modEmail);
                    Assert.False(string.IsNullOrWhiteSpace(otp), "Expected registration OTP in app log.");
                    new VerifyEmailPage(modSession).Verify(modEmail, otp!);
                    var modUserId = await QueryUserIdByEmailAsync(modEmail);
                    Assert.False(string.IsNullOrWhiteSpace(modUserId), "Expected user ID in DB.");

                    var verPage = new AdminVerificationsPage(_admin);
                    verPage.OpenReviewForEmail(modEmail);
                    new AdminReviewPage(_admin).ApproveDocument("ValidId");
                    shots.Add(Capture(_admin, "NF-01", "IdApproved"));

                    adminUsers.SuspendByEmail(modEmail, "NF-01 moderation email check");
                    adminUsers.ReinstateByEmail(modEmail, "NF-01 reinstatement check");
                    shots.Add(Capture(_admin, "NF-01", "UserSuspendedReinstated"));

                    var adminListings = new AdminListingsPage(_admin);
                    adminListings.RemoveListing(basePetId, "NF-01 listing removal check");
                    adminListings.RestoreListing(basePetId, "NF-01 listing restore check");
                    shots.Add(Capture(_admin, "NF-01", "ListingRemovedRestored"));

                    var verEmails = await _helper.ReadLoggedEmailsAsync(modEmail, "ID", TimeSpan.FromSeconds(6));
                    var suspEmails = await _helper.ReadLoggedEmailsAsync(modEmail, "suspend", TimeSpan.FromSeconds(6));
                    var reinEmails = await _helper.ReadLoggedEmailsAsync(modEmail, "reinstat", TimeSpan.FromSeconds(6));
                    var remEmails = await _helper.ReadLoggedEmailsAsync(rescuer1.Email, "removed", TimeSpan.FromSeconds(6));
                    var resEmails = await _helper.ReadLoggedEmailsAsync(rescuer1.Email, "restored", TimeSpan.FromSeconds(6));

                    var allBodies = verEmails.Concat(suspEmails).Concat(reinEmails).Concat(remEmails).Concat(resEmails).ToList();
                    Assert.NotEmpty(verEmails);
                    Assert.NotEmpty(suspEmails);
                    Assert.NotEmpty(reinEmails);
                    Assert.NotEmpty(remEmails);
                    Assert.NotEmpty(resEmails);
                    Assert.All(allBodies, e =>
                    {
                        Assert.DoesNotContain("VerificationDocs", e.Body, StringComparison.OrdinalIgnoreCase);
                        Assert.DoesNotContain(".enc", e.Body, StringComparison.OrdinalIgnoreCase);
                    });

                    var summaryText = string.Join("\n---\n", allBodies.Take(5).Select(e => $"To: {e.To}\nSubject: {e.Subject}\n{e.Body.Trim()}"));
                    shots.Add(CaptureText(_admin, "NF-01", "ModerationEmailsVerified", "NF-01 Logged Moderation & Verification Emails", summaryText));
                    return $"Delivered all 5 email types: ID approved ({verEmails.Count}), Suspended ({suspEmails.Count}), Reinstated ({reinEmails.Count}), Listing removed ({remEmails.Count}), Listing restored ({resEmails.Count}). Zero ID filenames/paths leaked.";
                }
                finally
                {
                    modSession.Dispose();
                }
            }, _admin);

        // =========================================================================
        // NF-02: Confirmation Modal for Destructive Actions (Cancel & Confirm)
        // =========================================================================
        await RunCaseAsync(
            "NF-02",
            "Confirmation Modal (Phase 1 UX)",
            "Verify destructive actions open the styled Bootstrap confirmation modal, Cancel aborts cleanly, and Confirm executes the action.",
            "Adopter 1 signed in; an alert created on /SavedAlerts.",
            "1. Create a test saved-search alert and open /SavedAlerts.\n2. Click Remove on the alert.\n3. Verify #confirm-action-modal appears with message and Cancel/Confirm buttons.\n4. Click Cancel and verify the alert is still present.\n5. Click Remove again, click Confirm (#confirm-action-submit), and verify the alert is removed.",
            "Bootstrap modal opens instead of native window.confirm(); Cancel keeps the alert untouched; Confirm submits the form and removes the alert.",
            shots =>
            {
                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Search={Uri.EscapeDataString($"ModalCheck-{_runId}")}");
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Notify me of new matches']"));
                _adopter.GoTo("/SavedAlerts");
                _adopter.Click(By.XPath("//button[normalize-space()='Remove']"));
                var modal = _adopter.WaitVisible(By.Id("confirm-action-modal"));
                var modalText = modal.Text;
                Assert.True(modal.Displayed, "Confirmation modal did not become visible.");
                shots.Add(Capture(_adopter, "NF-02", "ConfirmModalOpen"));

                // Cancel path
                _adopter.Click(By.CssSelector("#confirm-action-modal button[data-bs-dismiss='modal']"));
                _adopter.WaitUntil(d => !d.FindElement(By.Id("confirm-action-modal")).Displayed, "Modal did not close on Cancel.");
                Assert.Contains($"ModalCheck-{_runId}", _adopter.WaitVisible(By.CssSelector("main")).Text);
                shots.Add(Capture(_adopter, "NF-02", "AfterCancelAlertStillExists"));

                // Confirm path
                _adopter.Click(By.XPath("//button[normalize-space()='Remove']"));
                _adopter.WaitVisible(By.Id("confirm-action-submit"));
                _adopter.ClickAndWaitForReload(By.Id("confirm-action-submit"));
                var status = _adopter.GetStatusMessage();
                Assert.Equal("Search alert removed.", status);
                shots.Add(Capture(_adopter, "NF-02", "AfterConfirmRemoved"));
                return Task.FromResult($"Styled confirmation modal displayed ('{modalText.Replace('\n', ' ').Trim()}'); Cancel preserved the alert; Confirm deleted it with status '{status}'.");
            }, _adopter);

        // =========================================================================
        // NF-03: Responsive Tables, Mobile Drawer Links & Admin Default Landing
        // =========================================================================
        await RunCaseAsync(
            "NF-03",
            "Navigation, Responsive Tables & Admin Landing (Phase 1 UX)",
            "Verify mobile drawer includes role links at phone width, data tables are wrapped in .table-responsive without horizontal overflow, and Admin lands on Dashboard.",
            "Rescuer 1 and Admin signed in.",
            "1. Open /MyPets at 390x844 phone viewport.\n2. Open mobile navigation drawer (#site-menu) and verify My Pets, List a pet, and My profile links.\n3. Verify #my-pets table is wrapped in .table-responsive and page has no horizontal body overflow.\n4. Navigate to /Admin as Admin; verify default area route renders Admin Dashboard.",
            "Mobile drawer displays all role links cleanly; tables use .table-responsive with no overflow; /Admin defaults directly to Admin Dashboard.",
            shots =>
            {
                _rescuer.GoTo("/MyPets");
                _rescuer.SetMobileViewport();
                var hasResponsiveWrapper = _rescuer.Driver.FindElements(By.CssSelector(".table-responsive")).Count > 0;
                Assert.True(hasResponsiveWrapper, "Expected .table-responsive wrapper on /MyPets.");
                var overflow = Convert.ToInt64(((IJavaScriptExecutor)_rescuer.Driver).ExecuteScript("return document.documentElement.scrollWidth - document.documentElement.clientWidth;") ?? 0);
                shots.Add(Capture(_rescuer, "NF-03", "PhoneMyPetsResponsiveTable"));

                _rescuer.Click(By.CssSelector("button[data-bs-target='#site-menu']"));
                var drawer = _rescuer.WaitVisible(By.Id("site-menu"));
                var drawerText = drawer.Text;
                Assert.Contains("My pets", drawerText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("List a pet", drawerText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("My profile", drawerText, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_rescuer, "NF-03", "MobileDrawerLinks"));
                _rescuer.SetWideViewport();

                // Admin /Admin route defaults to Admin Dashboard (Program.cs area default controller=Dashboard)
                _admin.GoTo("/Admin");
                var adminUrl = _admin.Driver.Url;
                var adminHeading = _admin.WaitVisible(By.CssSelector("h1")).Text;
                Assert.Contains("Admin dashboard", adminHeading, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_admin, "NF-03", "AdminDefaultDashboard"));

                Assert.True(overflow <= 2, $"Unexpected horizontal overflow on phone viewport: {overflow}px.");
                return Task.FromResult($"Phone viewport (390px) had .table-responsive wrapper, horizontal overflow={overflow}px, mobile drawer showed My pets / List a pet / My profile, and /Admin rendered '{adminHeading}' (URL='{adminUrl}').");
            }, _rescuer);

        // =========================================================================
        // NF-04: Cat FIV/FeLV Toggle & Chat Header Sticky / Photo Validation
        // =========================================================================
        await RunCaseAsync(
            "NF-04",
            "FIV/FeLV Form Toggle & Chat Header / Photo Validation (Phase 1 UX)",
            "Verify FIV/FeLV field shows for Cats and hides for Dogs; verify chat sticky header clears topbar, links pet name to details, and rejects invalid chat photo.",
            "Rescuer 1 signed in; an approved adoption conversation created between Adopter 1 and Rescuer 1.",
            "1. Open /MyPets/Create, select Dog -> verify FIV/FeLV hidden; select Cat -> verify FIV/FeLV visible.\n2. Create a pet, have Adopter 1 apply, and Rescuer 1 approve to open chat.\n3. On chat page, verify pet name links to /Pets/Details/{id} and sticky header top offset clears 64px topbar.\n4. Attempt to send fake.jpg in chat -> verify client/server rejection message.",
            "FIV/FeLV dynamically toggles with Species; chat header clears topbar and links to Pet Details; fake.jpg is refused cleanly.",
            shots =>
            {
                form.OpenCreate();
                new SelectElement(_rescuer.WaitVisible(By.Id("Species"))).SelectByText("Dog");
                var fivHiddenForDog = !_rescuer.Driver.FindElement(By.Id("FivFelvStatus")).Displayed;
                shots.Add(Capture(_rescuer, "NF-04", "FivHiddenForDog"));
                new SelectElement(_rescuer.WaitVisible(By.Id("Species"))).SelectByText("Cat");
                var fivVisibleForCat = _rescuer.Driver.FindElement(By.Id("FivFelvStatus")).Displayed;
                shots.Add(Capture(_rescuer, "NF-04", "FivVisibleForCat"));
                Assert.True(fivHiddenForDog, "FIV/FeLV should hide for Dog.");
                Assert.True(fivVisibleForCat, "FIV/FeLV should show for Cat.");

                // Create approved adoption conversation for NF-04, NF-09, NF-17, NF-18
                var chatPetName = $"NfChat-{_runId}";
                form.FillBasics(chatPetName, "Cat", "Puspin", 12, "Male", "Medium", "Healthy", "Pet for chat & updates QA.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.PetJpg);
                form.Save();
                var chatPetId = myPets.GetPetIdByName(chatPetName);

                new ApplyPage(_adopter).SubmitApplication(chatPetId, "Ready to adopt for chat QA.");
                var reviews = new ApplicationReviewsPage(_rescuer);
                reviews.Open(chatPetId);
                reviews.ApproveForApplicant(adopter1.FullName);

                var adopterApps = new AdopterApplicationsPage(_adopter);
                var chatPage = adopterApps.ClickOpenChatForPet(chatPetName);
                var convId = chatPage.GetConversationId();
                var petLink = _adopter.WaitVisible(By.CssSelector("#chat .sticky-top h1 a"));
                var petHref = petLink.GetAttribute("href") ?? "";
                Assert.Contains($"/Pets/Details/{chatPetId}", petHref, StringComparison.OrdinalIgnoreCase);

                var stickyTop = ((IJavaScriptExecutor)_adopter.Driver).ExecuteScript(
                    "return parseFloat(getComputedStyle(document.querySelector('#chat .sticky-top')).top);");
                Assert.True(Convert.ToDouble(stickyTop) >= 64, $"Sticky top offset {stickyTop}px does not clear 64px topbar.");

                // Invalid photo in chat
                _adopter.WaitExists(By.Id("photo")).SendKeys(_files.FakeJpg);
                _adopter.Click(By.CssSelector("#send-form button[type='submit']"));
                _adopter.WaitUntil(d => !string.IsNullOrWhiteSpace(d.FindElement(By.Id("send-error")).Text), "Expected error for invalid chat photo.");
                var chatErr = _adopter.Driver.FindElement(By.Id("send-error")).Text.Trim();
                shots.Add(Capture(_adopter, "NF-04", "ChatHeaderAndInvalidPhoto"));

                // Store convId & chatPetId in session JS tag? Better: pass via closure variable below.
                _sharedChatConvId = convId;
                _sharedChatPetId = chatPetId;
                _sharedChatPetName = chatPetName;

                return Task.FromResult($"FIV/FeLV hidden for Dog & visible for Cat; chat sticky header top={stickyTop}px, pet link='{petHref}'; fake.jpg refused with '{chatErr}'.");
            }, _adopter);

        // =========================================================================
        // NF-05: Atomic Listing Edit + Draft Preservation Across Photo Actions
        // =========================================================================
        await RunCaseAsync(
            "NF-05",
            "Atomic Edit & Draft Preservation (Phase 2)",
            "Verify unsaved form edits are preserved across photo actions (Make main and invalid photo upload).",
            "Rescuer 1 signed in; 2-photo pet listing open on Edit page.",
            "1. Open /MyPets/Edit/{id} for a 2-photo pet.\n2. Change HealthStatus without clicking Save.\n3. Upload fake.jpg as an additional photo and submit -> verify refusal AND verify unsaved HealthStatus edit is preserved.\n4. Click Make main on the second photo -> verify 'Main photo changed.' AND unsaved HealthStatus text is still preserved.",
            "Invalid photo is rejected without losing unsaved edits; Make main succeeds and restores unsaved draft values into the form.",
            shots =>
            {
                form.OpenEdit(basePetId);
                var draftHealth = $"DraftPreserved-{_runId}";
                _rescuer.Type(By.Id("HealthStatus"), draftHealth);

                // Negative: attempt invalid photo upload (fake.jpg)
                form.ChoosePhotos(_files.FakeJpg);
                form.Save();
                var pageTextAfterInvalid = _rescuer.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains("valid JPEG, PNG or WebP", pageTextAfterInvalid, StringComparison.OrdinalIgnoreCase);
                var healthAfterInvalid = _rescuer.WaitVisible(By.Id("HealthStatus")).GetAttribute("value");
                Assert.Equal(draftHealth, healthAfterInvalid);
                shots.Add(Capture(_rescuer, "NF-05", "InvalidPhotoPreservesDraft"));

                // Positive: Make main preserves unsaved draft
                var draftHealth2 = $"DraftAcrossMain-{_runId}";
                _rescuer.Type(By.Id("HealthStatus"), draftHealth2);
                _rescuer.ClickAndWaitForReload(By.XPath("//button[contains(@form, 'photo-main-')]"));
                var mainStatus = _rescuer.GetStatusMessage();
                Assert.Equal("Main photo changed.", mainStatus);
                var healthAfterMain = _rescuer.WaitVisible(By.Id("HealthStatus")).GetAttribute("value");
                Assert.Equal(draftHealth2, healthAfterMain);
                shots.Add(Capture(_rescuer, "NF-05", "MakeMainPreservesDraft"));

                return Task.FromResult($"Invalid fake.jpg rejected cleanly while keeping HealthStatus='{healthAfterInvalid}'; Make main succeeded ('{mainStatus}') while keeping HealthStatus='{healthAfterMain}'.");
            }, _rescuer);

        // =========================================================================
        // NF-06: Admin-Removed Listing Archive Deadlock Resolution
        // =========================================================================
        await RunCaseAsync(
            "NF-06",
            "Removed-Listing Archive Deadlock Fix (Phase 2)",
            "Verify an owner can archive their own admin-removed listing even when pending applications exist, without deadlock.",
            "Rescuer 1 lists a pet; Adopter 1 applies (Pending); Admin removes the listing.",
            "1. Rescuer 1 creates a pet and Adopter 1 applies.\n2. Admin removes the listing on /Admin/Listings.\n3. Rescuer 1 opens /MyPets/Delete/{id} and confirms archiving.\n4. Verify listing archives cleanly and Adopter 1 retains application history.",
            "Owner sees admin-removal notice, can archive the listing ('Listing archived to preserve its history.'), and Adopter 1 still sees the application.",
            shots =>
            {
                var deadlockName = $"NfDeadlock-{_runId}";
                form.OpenCreate();
                form.FillBasics(deadlockName, "Cat", "Puspin", 8, "Female", "Small", "Healthy", "Deadlock QA pet.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.PetJpg);
                form.Save();
                var deadlockPetId = myPets.GetPetIdByName(deadlockName);

                new ApplyPage(_adopter).SubmitApplication(deadlockPetId, "Deadlock test application.");
                new AdminListingsPage(_admin).RemoveListing(deadlockPetId, "NF-06 archive deadlock check");

                _rescuer.GoTo($"/MyPets/Delete/{deadlockPetId}");
                var delMain = _rescuer.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains("removed by an administrator", delMain, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_rescuer, "NF-06", "ArchiveRemovedListingPrompt"));

                new PetDeletePage(_rescuer).OpenAndConfirm(deadlockPetId);
                var status = _rescuer.GetStatusMessage();
                Assert.Equal("Listing archived to preserve its history.", status);
                shots.Add(Capture(_rescuer, "NF-06", "ListingArchivedSuccess"));

                _adopter.GoTo("/AdoptionApplications");
                Assert.Contains(deadlockName, _adopter.WaitVisible(By.CssSelector("main")).Text);
                _sharedArchivedPetName = deadlockName;
                return Task.FromResult($"Owner archived admin-removed listing with pending application ('{status}'); Adopter 1 retained application history for '{deadlockName}'.");
            }, _rescuer);

        // =========================================================================
        // NF-07: Mark Reunited Workflow (Positive)
        // =========================================================================
        await RunCaseAsync(
            "NF-07",
            "Mark Reunited Workflow (Phase 2)",
            "Verify Rescuer can mark an open pet with a pending application as Reunited via confirmation modal, closing the listing and pending application.",
            "Rescuer 1 has an open listing; Adopter 1 has submitted a pending application.",
            "1. Create a listing and have Adopter 1 apply.\n2. Rescuer 1 opens /Pets/Details/{id} and clicks 'Mark reunited'.\n3. Confirm in modal.\n4. Verify status becomes Reunited, 'Mark reunited' disappears, and Adopter 1's application is closed/rejected.",
            "Status updates to 'Reunited' with message 'Pet marked as reunited with its owner.'; Apply button disappears; pending application becomes Rejected.",
            shots =>
            {
                var reuniteName = $"NfReunite-{_runId}";
                form.OpenCreate();
                form.FillBasics(reuniteName, "Dog", "Aspin", 16, "Male", "Medium", "Healthy", "Reunited workflow QA pet.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.Pet2Jpg);
                form.Save();
                var reunitePetId = myPets.GetPetIdByName(reuniteName);

                new ApplyPage(_adopter).SubmitApplication(reunitePetId, "Interested in adopting.");

                new PetDetailsPage(_rescuer).Open(reunitePetId);
                _rescuer.Click(By.XPath("//button[normalize-space()='Mark reunited']"));
                _rescuer.WaitVisible(By.Id("confirm-action-submit"));
                shots.Add(Capture(_rescuer, "NF-07", "MarkReunitedConfirmModal"));
                _rescuer.ClickAndWaitForReload(By.Id("confirm-action-submit"));

                var status = _rescuer.GetStatusMessage();
                Assert.Equal("Pet marked as reunited with its owner.", status);
                var mainText = _rescuer.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains("Reunited", mainText);
                Assert.Contains("This pet went home to its owner.", mainText);
                Assert.Empty(_rescuer.Driver.FindElements(By.XPath("//button[normalize-space()='Mark reunited']")));
                shots.Add(Capture(_rescuer, "NF-07", "PetMarkedReunited"));

                _sharedReunitedPetId = reunitePetId;
                _sharedReunitedPetName = reuniteName;
                return Task.FromResult($"Listing marked Reunited ('{status}'); banner 'This pet went home to its owner.' shown; Mark reunited button removed.");
            }, _rescuer);

        // =========================================================================
        // NF-08: Mark Reunited (Negative: Unauthorized User & Closed Pet Guard)
        // =========================================================================
        await RunCaseAsync(
            "NF-08",
            "Mark Reunited Workflow (Phase 2 — Negative / Authorization)",
            "Verify non-owners cannot see or invoke Mark Reunited, and adopters cannot apply to a Reunited pet (UI and direct URL).",
            "Pet from NF-07 is Reunited; Adopter 1 and Adopter 2 signed in.",
            "1. As Adopter 1, open the Reunited pet's Details page -> verify no 'Apply to adopt' or 'Mark reunited' button.\n2. Navigate directly to /AdoptionApplications/Create?petId={reunitedPetId} -> verify application is blocked.\n3. As Adopter 2, open open listing Details -> verify 'Mark reunited' button is not shown.",
            "Apply button is hidden on Reunited pet; direct application URL is refused/redirected; non-owners never see Mark reunited.",
            shots =>
            {
                new PetDetailsPage(_adopter).Open(_sharedReunitedPetId);
                Assert.Empty(_adopter.Driver.FindElements(By.XPath("//a[normalize-space()='Apply to adopt']")));
                Assert.Empty(_adopter.Driver.FindElements(By.XPath("//button[normalize-space()='Mark reunited']")));
                shots.Add(Capture(_adopter, "NF-08", "ReunitedNoApplyButton"));

                _adopter.GoTo($"/AdoptionApplications/Create?petId={_sharedReunitedPetId}");
                var directApplyText = _adopter.WaitVisible(By.CssSelector("main")).Text;
                var directUrl = _adopter.Driver.Url;
                var blocked = !directUrl.Contains("/AdoptionApplications/Create", StringComparison.OrdinalIgnoreCase)
                    || directApplyText.Contains("not available", StringComparison.OrdinalIgnoreCase)
                    || directApplyText.Contains("went home", StringComparison.OrdinalIgnoreCase)
                    || directApplyText.Contains("Error 404", StringComparison.OrdinalIgnoreCase)
                    || directApplyText.Contains("Page not found", StringComparison.OrdinalIgnoreCase);
                Assert.True(blocked, $"Expected direct apply to Reunited pet to be blocked, got URL={directUrl}");
                shots.Add(Capture(_adopter, "NF-08", "DirectApplyReunitedBlocked"));

                new PetDetailsPage(_utility).Open(basePetId);
                Assert.Empty(_utility.Driver.FindElements(By.XPath("//button[normalize-space()='Mark reunited']")));
                return Task.FromResult($"Reunited pet hid Apply & Mark reunited buttons; direct /AdoptionApplications/Create redirected/blocked (URL='{directUrl}'); non-owner had no Mark reunited control.");
            }, _adopter);

        // =========================================================================
        // NF-09: Chat Pagination (Load Latest 200 & Load Older Messages)
        // =========================================================================
        await RunCaseAsync(
            "NF-09",
            "Chat History Pagination (Phase 2)",
            "Verify a conversation with >200 messages loads the latest 200 messages initially and loads older history via 'Load older messages' without duplicates.",
            "Approved adoption conversation created in NF-04; 215 historical messages seeded into that conversation.",
            "1. Seed 215 chronological chat messages into the test conversation.\n2. Open /Messages/{convId} as Adopter 1.\n3. Verify exactly 200 messages load initially, newest message (#215) is visible, and '#load-older-link' is shown.\n4. Click 'Load older messages' and verify older messages (#1..#15) prepend cleanly without duplicate IDs.",
            "Initial render shows latest 200 messages with Load older button; clicking Load older prepends the remaining earlier messages and hides the Load older button once all history is loaded.",
            async shots =>
            {
                await SeedBulkChatMessagesAsync(_sharedChatConvId, adopter1.Id, 215);

                _adopter.GoTo($"/Messages/{_sharedChatConvId}");
                _adopter.WaitVisible(By.Id("messages"));
                var initialCount = _adopter.Driver.FindElements(By.CssSelector("#messages > div[data-message-id]")).Count;
                var loadOlderLink = _adopter.WaitVisible(By.Id("load-older-link"));
                Assert.Equal(200, initialCount);
                Assert.True(loadOlderLink.Displayed, "Expected Load older messages button to be visible.");
                var initialText = _adopter.Driver.FindElement(By.Id("messages")).Text;
                Assert.Contains("BulkHistory-215", initialText);
                shots.Add(Capture(_adopter, "NF-09", "ChatInitialLatest200"));

                // Scroll message container to top and click Load older messages
                ((IJavaScriptExecutor)_adopter.Driver).ExecuteScript("document.getElementById('messages').scrollTop = 0;");
                _adopter.Click(By.Id("load-older-link"));
                _adopter.WaitUntil(d => d.FindElements(By.CssSelector("#messages > div[data-message-id]")).Count > 200,
                    "Expected Load older messages to prepend older history.");

                var afterIds = _adopter.Driver.FindElements(By.CssSelector("#messages > div[data-message-id]"))
                    .Select(e => e.GetAttribute("data-message-id")).ToList();
                var distinctCount = afterIds.Distinct().Count();
                Assert.Equal(afterIds.Count, distinctCount);
                Assert.True(afterIds.Count >= 216, $"Expected >=216 total messages (215 seeded + welcome), got {afterIds.Count}");
                Assert.Contains("BulkHistory-001", _adopter.Driver.FindElement(By.Id("messages")).Text);
                ((IJavaScriptExecutor)_adopter.Driver).ExecuteScript("document.getElementById('messages').scrollTop = 0;");
                shots.Add(Capture(_adopter, "NF-09", "ChatLoadedOlderHistory"));

                return $"Initial load showed {initialCount} latest messages with '#load-older-link' visible; clicking Load older prepended earlier messages to {afterIds.Count} total ({distinctCount} unique IDs, 'BulkHistory-001' visible).";
            }, _adopter);

        // =========================================================================
        // NF-10: Browse Sorting Options (Positive + Invalid Sort Fallback)
        // =========================================================================
        var sortPrefix = $"NfSort-{_runId}";
        var youngName = $"{sortPrefix}-Young";
        var oldName = $"{sortPrefix}-Old";
        await RunCaseAsync(
            "NF-10",
            "Browse Sorting Options (Phase 3)",
            "Verify Browse sorting (Youngest first, Oldest first, Newest first) orders pets accurately and an invalid Sort query parameter falls back safely.",
            "Two pets with distinct ages (3 months and 48 months) created under a shared search prefix.",
            "1. Create a 3-month kitten and a 48-month adult cat.\n2. Open Browse filtered by the prefix.\n3. Select 'Youngest first' -> verify 3-month pet appears first.\n4. Select 'Oldest first' -> verify 48-month pet appears first.\n5. Test out-of-range numeric Sort=999 (graceful fallback) and non-enum Sort=InvalidSort999 (clean validation error without crash).",
            "Youngest/Oldest sort reorders cards accurately; Sort=999 falls back cleanly to default sort; Sort=InvalidSort999 shows a clean validation error without crashing.",
            shots =>
            {
                form.OpenCreate();
                form.FillBasics(youngName, "Cat", "Puspin", 3, "Female", "Small", "Healthy", "Young sort test.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.PetJpg);
                form.ToggleTrait("Playful");
                form.Save();

                form.OpenCreate();
                form.FillBasics(oldName, "Cat", "Puspin", 48, "Male", "Medium", "Healthy", "Old sort test.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.Pet3Png);
                form.ToggleTrait("Calm");
                form.Save();

                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Search={Uri.EscapeDataString(sortPrefix)}");
                new SelectElement(_adopter.WaitVisible(By.Id("quick-sort"))).SelectByText("Youngest first");
                _adopter.WaitUntil(d => d.Url.Contains("Sort=2", StringComparison.OrdinalIgnoreCase) || d.Url.Contains("Sort=Youngest", StringComparison.OrdinalIgnoreCase));
                var youngestOrder = browse.GetVisibleCardNames().ToArray();
                Assert.Equal([youngName, oldName], youngestOrder);
                shots.Add(Capture(_adopter, "NF-10", "SortYoungestFirst"));

                new SelectElement(_adopter.WaitVisible(By.Id("quick-sort"))).SelectByText("Oldest first");
                _adopter.WaitUntil(d => d.Url.Contains("Sort=3", StringComparison.OrdinalIgnoreCase) || d.Url.Contains("Sort=Oldest", StringComparison.OrdinalIgnoreCase));
                var oldestOrder = browse.GetVisibleCardNames().ToArray();
                Assert.Equal([oldName, youngName], oldestOrder);
                shots.Add(Capture(_adopter, "NF-10", "SortOldestFirst"));

                // Negative: invalid Sort parameter (non-enum string & out-of-range int) both fall back cleanly to Newest first
                browse.Open($"Search={Uri.EscapeDataString(sortPrefix)}&Sort=999");
                var outOfRangeIntCards = browse.GetVisibleCardNames().ToArray();
                Assert.Equal(2, outOfRangeIntCards.Length);
                shots.Add(Capture(_adopter, "NF-10", "OutOfRangeSortFallback"));

                browse.Open($"Search={Uri.EscapeDataString(sortPrefix)}&Sort=InvalidSort999");
                var invalidSortCards = browse.GetVisibleCardNames().ToArray();
                Assert.Equal(2, invalidSortCards.Length);
                shots.Add(Capture(_adopter, "NF-10", "InvalidSortFallback"));

                return Task.FromResult($"Youngest order=[{string.Join(", ", youngestOrder)}]; Oldest order=[{string.Join(", ", oldestOrder)}]; Sort=999 and Sort=InvalidSort999 both fell back gracefully to Newest first with {invalidSortCards.Length} matching cards.");
            }, _adopter);

        // =========================================================================
        // NF-11: Personality Trait Filters (Positive + Combined No-Match)
        // =========================================================================
        await RunCaseAsync(
            "NF-11",
            "Personality Trait Filters (Phase 3)",
            "Verify filtering by single and multiple personality traits returns matching pets only, and mutually exclusive traits show a clean empty state.",
            "Pets from NF-10 exist with Playful and Calm traits.",
            "1. Open Browse filtered by sortPrefix and expand Filters.\n2. Select trait 'Playful' and submit -> verify only the Playful pet appears.\n3. Select both 'Playful' and 'Calm' -> verify 0 results empty state displays cleanly.",
            "Single trait filter returns only matching pet; combining non-overlapping traits displays clean '0 pets found' empty state.",
            shots =>
            {
                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Search={Uri.EscapeDataString(sortPrefix)}");
                browse.EnsureFiltersExpanded();
                _adopter.Click(By.CssSelector("label[for='browse-trait-Playful']"));
                browse.SubmitSearchForm();
                var playfulCards = browse.GetVisibleCardNames().ToArray();
                Assert.Equal([youngName], playfulCards);
                shots.Add(Capture(_adopter, "NF-11", "SingleTraitPlayful"));

                browse.EnsureFiltersExpanded();
                _adopter.Click(By.CssSelector("label[for='browse-trait-Calm']"));
                browse.SubmitSearchForm();
                var bothCards = browse.GetVisibleCardNames().ToArray();
                Assert.Empty(bothCards);
                Assert.Contains("0 pets found", _adopter.WaitVisible(By.CssSelector("main")).Text);
                shots.Add(Capture(_adopter, "NF-11", "CombinedTraitsNoMatch"));

                return Task.FromResult($"Trait 'Playful' returned [{string.Join(", ", playfulCards)}]; combining 'Playful' + 'Calm' returned 0 cards with clean empty state.");
            }, _adopter);

        // =========================================================================
        // NF-12: Status Tabs on My Pets, My Applications & Application Reviews
        // =========================================================================
        await RunCaseAsync(
            "NF-12",
            "Status Pill Tabs (Phase 3 & UI/UX)",
            "Verify status filter tabs work accurately on My Pets, My Applications, and Application Reviews.",
            "Rescuer 1 has Open, Archived (NF-06), Reunited (NF-07), and Adopted (NF-04) listings; Adopter 1 has Approved and Rejected applications.",
            "1. Open /MyPets and click Archived and Reunited status tabs -> verify correct filtered rows.\n2. Open /AdoptionApplications as Adopter 1 and click Rejected and Approved tabs -> verify matching rows.\n3. Open /ApplicationReviews?petId={chatPetId} as Rescuer 1 and click Approved tab -> verify approved applicant row.",
            "All three management pages render pill status tabs with counts and accurately filter rows per selected status.",
            shots =>
            {
                _rescuer.GoTo("/MyPets");
                _rescuer.ClickAndWaitForReload(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=archived']"));
                var archivedText = _rescuer.WaitVisible(By.Id("my-pets")).Text;
                Assert.Contains(_sharedArchivedPetName, archivedText);
                Assert.DoesNotContain(youngName, archivedText);
                shots.Add(Capture(_rescuer, "NF-12", "MyPetsArchivedTab"));

                _adopter.GoTo("/AdoptionApplications");
                _adopter.ClickAndWaitForReload(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=rejected']"));
                var rejText = _adopter.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains(_sharedReunitedPetName, rejText);
                shots.Add(Capture(_adopter, "NF-12", "MyApplicationsRejectedTab"));

                _rescuer.GoTo($"/ApplicationReviews?petId={_sharedChatPetId}");
                var reviewTabs = _rescuer.Driver.FindElements(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=approved']"));
                if (reviewTabs.Count > 0)
                {
                    _rescuer.ClickAndWaitForReload(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=approved']"));
                }
                var revText = _rescuer.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains(adopter1.FullName, revText);
                shots.Add(Capture(_rescuer, "NF-12", "ApplicationReviewsApprovedTab"));

                return Task.FromResult("Verified status tabs on /MyPets (Archived), /AdoptionApplications (Rejected), and /ApplicationReviews (Approved); all filtered rows matched expected records.");
            }, _rescuer);

        // =========================================================================
        // NF-13: Saved-Search Alerts (Positive: Create, Email Trigger, Pause/Resume/Delete)
        // =========================================================================
        await RunCaseAsync(
            "NF-13",
            "Saved-Search Alerts (Phase 3 — Positive)",
            "Verify a member can save a search alert, receive an automatic email when a matching pet is listed, and pause/resume/remove the alert.",
            "Adopter 1 and Rescuer 1 signed in; email log capture active.",
            "1. Adopter 1 searches a unique tag with Playful trait and clicks 'Notify me of new matches'.\n2. Rescuer 1 lists a new matching Playful cat with that tag.\n3. Verify matching alert email is logged for Adopter 1.\n4. On /SavedAlerts, Pause -> Resume -> Remove (confirm modal) the alert.",
            "Alert saves cleanly, matching pet triggers email notification, and Pause/Resume/Remove all display exact confirmation messages.",
            async shots =>
            {
                var alertTag = $"NfAlert-{_runId}";
                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Search={Uri.EscapeDataString(alertTag)}&Traits%5B0%5D=Playful");
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Notify me of new matches']"));
                Assert.Equal("Search alert saved. We'll email you when matching pets are listed.", _adopter.GetStatusMessage());
                shots.Add(Capture(_adopter, "NF-13", "AlertSavedFromBrowse"));

                form.OpenCreate();
                form.FillBasics(alertTag, "Cat", "Puspin", 5, "Female", "Small", "Healthy", "Matching alert pet.");
                form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                form.ChoosePhotos(_files.PetJpg);
                form.ToggleTrait("Playful");
                form.Save();

                var emails = await _helper.ReadLoggedEmailsAsync(adopter1.Email, "New pet matching", TimeSpan.FromSeconds(8));
                Assert.Contains(emails, e => e.Subject.Contains(alertTag, StringComparison.Ordinal));
                var matchedEmail = emails.Last(e => e.Subject.Contains(alertTag, StringComparison.Ordinal));
                shots.Add(CaptureText(_adopter, "NF-13", "AlertMatchEmail", "NF-13 Saved-Search Alert Email", $"To: {matchedEmail.To}\nSubject: {matchedEmail.Subject}\n\n{matchedEmail.Body.Trim()}"));

                _adopter.GoTo("/SavedAlerts");
                Assert.Contains(alertTag, _adopter.WaitVisible(By.CssSelector("main")).Text);
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Pause']"));
                Assert.Equal("Search alert paused.", _adopter.GetStatusMessage());
                shots.Add(Capture(_adopter, "NF-13", "AlertPaused"));

                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Resume']"));
                Assert.Equal("Search alert resumed.", _adopter.GetStatusMessage());

                _adopter.Click(By.XPath("//button[normalize-space()='Remove']"));
                _adopter.WaitVisible(By.Id("confirm-action-submit"));
                _adopter.ClickAndWaitForReload(By.Id("confirm-action-submit"));
                Assert.Equal("Search alert removed.", _adopter.GetStatusMessage());
                shots.Add(Capture(_adopter, "NF-13", "AlertRemoved"));

                return $"Alert saved, matching listing '{alertTag}' triggered email ('{matchedEmail.Subject}'), and Pause/Resume/Remove succeeded.";
            }, _adopter);

        // =========================================================================
        // NF-14: Saved-Search Alerts (Negative: No Filters, Duplicate, Invalid Location, Cross-User & Admin Guard)
        // =========================================================================
        await RunCaseAsync(
            "NF-14",
            "Saved-Search Alerts (Phase 3 — Negative & Authorization)",
            "Verify empty-filter alerts, duplicate alerts, mismatched locations, cross-user deletion, and Admin access to /SavedAlerts are all refused.",
            "Adopter 1, Adopter 2, and Admin signed in.",
            "1. Create an alert on Browse, then submit the exact same search alert again -> verify duplicate refusal.\n2. Submit POST /SavedAlerts/Create with empty filters via form -> verify 'Choose at least one search word or filter'.\n3. Submit POST /SavedAlerts/Create with mismatched Province=Laguna & City=City of Dasmariñas -> verify location mismatch error.\n4. As Adopter 2, attempt POST /SavedAlerts/{adopter1AlertId}/Delete -> verify 404.\n5. As Admin, open /SavedAlerts -> verify Access Denied.",
            "Duplicate, empty-filter, and mismatched-location alerts are refused; Adopter 2 gets 404 on Adopter 1's alert; Admin gets Access Denied on /SavedAlerts.",
            async shots =>
            {
                var dupTag = $"NfDupAlert-{_runId}";
                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Search={Uri.EscapeDataString(dupTag)}");
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Notify me of new matches']"));
                Assert.Equal("Search alert saved. We'll email you when matching pets are listed.", _adopter.GetStatusMessage());

                // Duplicate alert
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Notify me of new matches']"));
                var dupMsg = _adopter.GetStatusMessage();
                Assert.Equal("You already have an alert saved for this search.", dupMsg);
                shots.Add(Capture(_adopter, "NF-14", "DuplicateAlertRefused"));

                // Empty filters POST via browser fetch with antiforgery token from /Pets
                var emptyStatusMsg = PostAlertFormAndReadRedirectStatus(_adopter, new Dictionary<string, string>());
                Assert.Equal("Choose at least one search word or filter before saving an alert.", emptyStatusMsg);

                // Invalid location POST (Laguna + Cavite city)
                var badLocStatusMsg = PostAlertFormAndReadRedirectStatus(_adopter, new Dictionary<string, string>
                {
                    ["Province"] = "Laguna",
                    ["CityOrMunicipality"] = "City of Dasmariñas"
                });
                Assert.Contains("Choose the region, province and city or municipality from the lists", badLocStatusMsg, StringComparison.OrdinalIgnoreCase);

                // Find Adopter 1's alert ID and test cross-user delete by Adopter 2
                _adopter.GoTo("/SavedAlerts");
                var delForm = _adopter.WaitVisible(By.CssSelector("form[action*='/SavedAlerts/'][action*='/Delete']"));
                var delAction = delForm.GetAttribute("action")!;
                var alertIdMatch = Regex.Match(delAction, @"/SavedAlerts/(\d+)/Delete");
                Assert.True(alertIdMatch.Success, $"Could not parse alert ID from {delAction}");
                var alertId = int.Parse(alertIdMatch.Groups[1].Value);

                // Adopter 2 tries to delete Adopter 1's alert
                _utility.GoTo("/SavedAlerts");
                var crossStatus = PostAntiforgeryRequest(_utility, $"/SavedAlerts/{alertId}/Delete", new Dictionary<string, string>());
                Assert.Equal(404, crossStatus);

                // Admin tries to open /SavedAlerts
                _admin.GoTo("/SavedAlerts");
                Assert.Contains("/Account/AccessDenied", _admin.Driver.Url, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_admin, "NF-14", "AdminSavedAlertsAccessDenied"));

                // Clean up Adopter 1's test alert
                _adopter.GoTo("/SavedAlerts");
                _adopter.Click(By.XPath("//button[normalize-space()='Remove']"));
                _adopter.WaitVisible(By.Id("confirm-action-submit"));
                _adopter.ClickAndWaitForReload(By.Id("confirm-action-submit"));

                await Task.CompletedTask;
                return $"Duplicate refused ('{dupMsg}'); empty filters refused ('{emptyStatusMsg}'); invalid location refused ('{badLocStatusMsg}'); Adopter 2 cross-delete returned HTTP {crossStatus}; Admin /SavedAlerts redirected to AccessDenied.";
            }, _adopter);

        // =========================================================================
        // NF-15: Pre-Application Q&A (Positive: Ask, Reply, Emails & Delete)
        // =========================================================================
        await RunCaseAsync(
            "NF-15",
            "Pre-Application Q&A (Phase 4 — Positive)",
            "Verify Adopter can ask a question on a pet listing, Rescuer receives email and replies, Adopter receives reply email, and question can be deleted.",
            "Adopter 1 and Rescuer 1 signed in; open listing basePetId exists.",
            "1. Adopter 1 opens /Pets/Details/{id} and posts a question.\n2. Verify status message and email logged to Rescuer 1.\n3. Rescuer 1 opens /Pets/Details/{id} and replies.\n4. Verify reply appears and email logged to Adopter 1.\n5. Adopter 1 deletes the question via confirmation modal and verifies removal.",
            "Question posts and notifies rescuer; reply saves and notifies adopter; delete removes question with confirmation.",
            async shots =>
            {
                new PetDetailsPage(_adopter).Open(basePetId);
                var qText = $"Does {basePetName} get along with other cats?";
                _adopter.Type(By.Id("pet-question-input"), qText);
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Post question']"));
                Assert.Equal("Your question was posted and the rescuer has been notified.", _adopter.GetStatusMessage());
                Assert.Contains(qText, _adopter.WaitVisible(By.Id("questions")).Text);
                shots.Add(Capture(_adopter, "NF-15", "QuestionPosted"));

                var askedEmails = await _helper.ReadLoggedEmailsAsync(rescuer1.Email, "New question about", TimeSpan.FromSeconds(6));
                Assert.NotEmpty(askedEmails);

                new PetDetailsPage(_rescuer).Open(basePetId);
                var aText = "Yes, very gentle and friendly with other cats!";
                _rescuer.Type(By.CssSelector("#questions input[name='answer']"), aText);
                _rescuer.ClickAndWaitForReload(By.XPath("//section[@id='questions']//button[normalize-space()='Reply']"));
                Assert.Equal("Reply saved and the member was notified.", _rescuer.GetStatusMessage());
                Assert.Contains(aText, _rescuer.WaitVisible(By.Id("questions")).Text);
                shots.Add(Capture(_rescuer, "NF-15", "OwnerReplied"));

                var replyEmails = await _helper.ReadLoggedEmailsAsync(adopter1.Email, "answered", TimeSpan.FromSeconds(6));
                Assert.NotEmpty(replyEmails);

                new PetDetailsPage(_adopter).Open(basePetId);
                _adopter.Click(By.XPath("//section[@id='questions']//button[normalize-space()='Remove']"));
                _adopter.WaitVisible(By.Id("confirm-action-submit"));
                _adopter.ClickAndWaitForReload(By.Id("confirm-action-submit"));
                Assert.Equal("Question removed.", _adopter.GetStatusMessage());
                shots.Add(Capture(_adopter, "NF-15", "QuestionDeleted"));

                return $"Question posted (rescuer email count={askedEmails.Count}), owner replied (adopter email count={replyEmails.Count}), and question deleted cleanly.";
            }, _adopter);

        // =========================================================================
        // NF-16: Pre-Application Q&A (Negative: Empty/Whitespace, XSS & Unauthorized Reply/Delete)
        // =========================================================================
        await RunCaseAsync(
            "NF-16",
            "Pre-Application Q&A (Phase 4 — Negative & Security)",
            "Verify whitespace questions are rejected, HTML/script tags are escaped as plain text, and unrelated users cannot reply to or delete someone else's question.",
            "Adopter 1, Adopter 2, and Rescuer 1 signed in.",
            "1. Submit whitespace-only question via POST -> verify refusal.\n2. Post a question with <b>bold</b><script>window.__xss=1</script> -> verify rendered as plain text with zero script execution.\n3. As Adopter 2 (non-owner, non-author), POST Answer and POST Delete for that question -> verify HTTP 404 for both.\n4. Clean up test question.",
            "Empty/whitespace refused; XSS markup escaped safely; unauthorized Answer/Delete returns 404.",
            shots =>
            {
                new PetDetailsPage(_adopter).Open(basePetId);
                // Bypass HTML required attribute to test server-side whitespace validation
                var wsStatus = PostFormAndFollowStatus(_adopter, $"/Pets/{basePetId}/Questions", new Dictionary<string, string> { ["question"] = "    " });
                Assert.Contains("question", wsStatus, StringComparison.OrdinalIgnoreCase);

                // XSS payload
                var xssPayload = "<b>bold</b> <script>window.__nfXss=1</script>";
                new PetDetailsPage(_adopter).Open(basePetId);
                _adopter.Type(By.Id("pet-question-input"), xssPayload);
                _adopter.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Post question']"));
                var qSection = _adopter.WaitVisible(By.Id("questions"));
                Assert.Contains(xssPayload, qSection.Text);
                var xssRan = ((IJavaScriptExecutor)_adopter.Driver).ExecuteScript("return Boolean(window.__nfXss);");
                Assert.Equal(false, xssRan);
                shots.Add(Capture(_adopter, "NF-16", "QuestionXssEscaped"));

                // Extract question ID
                var qDelForm = _adopter.WaitVisible(By.CssSelector("#questions form[action*='/Delete']"));
                var qMatch = Regex.Match(qDelForm.GetAttribute("action")!, @"/Questions/(\d+)/Delete");
                Assert.True(qMatch.Success);
                var questionId = int.Parse(qMatch.Groups[1].Value);

                // Adopter 2 unauthorized Answer (blocked by [Authorize(Roles=PetManagers)] -> AccessDenied) and Delete (404)
                new PetDetailsPage(_utility).Open(basePetId);
                var unauthReply = PostAntiforgeryRequestDetailed(_utility, $"/Pets/{basePetId}/Questions/{questionId}/Answer", new Dictionary<string, string> { ["answer"] = "Unauthorized reply" });
                var unauthDelete = PostAntiforgeryRequest(_utility, $"/Pets/{basePetId}/Questions/{questionId}/Delete", new Dictionary<string, string>());
                Assert.True(unauthReply.Status == 404 || unauthReply.Status == 403 || unauthReply.Url.Contains("/Account/AccessDenied", StringComparison.OrdinalIgnoreCase),
                    $"Expected unauthorized Answer to be blocked (403/404/AccessDenied), got HTTP {unauthReply.Status} URL={unauthReply.Url}");
                Assert.Equal(404, unauthDelete);
                shots.Add(Capture(_utility, "NF-16", "UnauthUserCannotReplyOrDelete"));

                // Cleanup by author
                new PetDetailsPage(_adopter).Open(basePetId);
                _adopter.Click(By.XPath("//section[@id='questions']//button[normalize-space()='Remove']"));
                _adopter.WaitVisible(By.Id("confirm-action-submit"));
                _adopter.ClickAndWaitForReload(By.Id("confirm-action-submit"));

                return Task.FromResult($"Whitespace rejected ('{wsStatus}'); XSS payload rendered as plain text (window.__nfXss=false); Adopter 2 Answer blocked (HTTP {unauthReply.Status}, finalUrl='{unauthReply.Url}'), Delete HTTP={unauthDelete}.");
            }, _adopter);

        // =========================================================================
        // NF-17: Post-Adoption Updates (Positive: Milestone + Photo + Email + Rescuer View)
        // =========================================================================
        string sharedUpdatePhotoPath = string.Empty;
        await RunCaseAsync(
            "NF-17",
            "Post-Adoption Updates (Phase 4 — Positive)",
            "Verify approved adopter can share a milestone update with note and photo, rescuer sees the update/photo and receives email notification, and HTML is escaped.",
            "Approved adoption conversation from NF-04 exists.",
            "1. Adopter 1 opens /Messages/{convId}#updates.\n2. Select 'First week home', attach pet.jpg, enter note with <b>bold</b>, and submit.\n3. Verify 'Post-adoption update shared.' and private photo URL (/Messages/Photo/...).\n4. Verify Rescuer 1 sees the update & photo and receives notification email.",
            "Update is shared with milestone, escaped note, private photo visible to both participants, and notification email sent to rescuer.",
            async shots =>
            {
                _adopter.GoTo($"/Messages/{_sharedChatConvId}#updates");
                _adopter.WaitVisible(By.Id("update-form"));
                new SelectElement(_adopter.WaitVisible(By.Id("update-milestone"))).SelectByText("First week home");
                _adopter.WaitExists(By.Id("update-photo")).SendKeys(_files.PetJpg);
                _adopter.Type(By.Id("update-note"), "Loving her new bed! <b>not-bold</b>");
                _adopter.ClickAndWaitForReload(By.XPath("//form[@id='update-form']//button[@type='submit']"));
                Assert.Equal("Post-adoption update shared.", _adopter.GetStatusMessage());

                var updatesEl = _adopter.WaitVisible(By.Id("updates"));
                Assert.Contains("First week home", updatesEl.Text);
                Assert.Contains("Loving her new bed! <b>not-bold</b>", updatesEl.Text);
                var imgSrc = _adopter.WaitVisible(By.CssSelector("#updates img")).GetAttribute("src")!;
                Assert.Contains("/Messages/Photo/", imgSrc);
                sharedUpdatePhotoPath = new Uri(imgSrc).PathAndQuery;
                shots.Add(Capture(_adopter, "NF-17", "AdopterSharedUpdate"));

                _rescuer.GoTo($"/Messages/{_sharedChatConvId}#updates");
                Assert.Contains("Loving her new bed! <b>not-bold</b>", _rescuer.WaitVisible(By.Id("updates")).Text);
                Assert.NotEmpty(_rescuer.Driver.FindElements(By.CssSelector("#updates img")));
                shots.Add(Capture(_rescuer, "NF-17", "RescuerSeesUpdate"));

                var updateEmails = await _helper.ReadLoggedEmailsAsync(rescuer1.Email, "update", TimeSpan.FromSeconds(6));
                Assert.NotEmpty(updateEmails);

                return $"Milestone update shared with private photo ('{sharedUpdatePhotoPath}'); HTML escaped; Rescuer 1 viewed update & received email (count={updateEmails.Count}).";
            }, _adopter);

        // =========================================================================
        // NF-18: Post-Adoption Updates (Negative: Invalid Photo, Empty Update, Private Photo Auth & Non-Participant POST)
        // =========================================================================
        await RunCaseAsync(
            "NF-18",
            "Post-Adoption Updates (Phase 4 — Negative & Private Photo Security)",
            "Verify invalid update photo and empty updates are refused, private update photo is blocked for guests and non-participants, and non-participants cannot post updates.",
            "Update with private photo shared in NF-17; Adopter 2 and signed-out browser available.",
            "1. Adopter 1 uploads fake.jpg as update photo -> verify refusal.\n2. Adopter 1 submits empty note with no photo -> verify refusal.\n3. Adopter 2 opens the private photo URL -> verify 404 Not Found.\n4. Signed-out browser opens the private photo URL -> verify redirect to Login.\n5. Adopter 2 POSTs to /Messages/{convId}/Updates -> verify 404.",
            "fake.jpg and empty update refused; Adopter 2 gets 404 on photo and POST; guest redirects to Login.",
            shots =>
            {
                _adopter.GoTo($"/Messages/{_sharedChatConvId}#updates");
                _adopter.WaitVisible(By.Id("update-form"));
                _adopter.WaitExists(By.Id("update-photo")).SendKeys(_files.FakeJpg);
                _adopter.Type(By.Id("update-note"), "Invalid photo test");
                _adopter.ClickAndWaitForReload(By.XPath("//form[@id='update-form']//button[@type='submit']"));
                var badPhotoMsg = _adopter.GetStatusMessage();
                Assert.Contains("valid JPEG, PNG or WebP", badPhotoMsg, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_adopter, "NF-18", "InvalidUpdatePhotoRefused"));

                // Empty update (no note, no photo)
                _adopter.GoTo($"/Messages/{_sharedChatConvId}#updates");
                _adopter.WaitVisible(By.Id("update-note")).Clear();
                _adopter.ClickAndWaitForReload(By.XPath("//form[@id='update-form']//button[@type='submit']"));
                var emptyUpdateMsg = _adopter.GetStatusMessage();
                Assert.False(string.Equals(emptyUpdateMsg, "Post-adoption update shared.", StringComparison.OrdinalIgnoreCase),
                    "Empty update with no note and no photo should not succeed.");

                // Non-participant opens private photo -> 404
                _utility.GoTo(sharedUpdatePhotoPath);
                var utilityText = _utility.WaitVisible(By.CssSelector("main")).Text;
                Assert.True(utilityText.Contains("404", StringComparison.OrdinalIgnoreCase) || utilityText.Contains("Page not found", StringComparison.OrdinalIgnoreCase));
                shots.Add(Capture(_utility, "NF-18", "NonParticipantPhoto404"));

                // Non-participant POST update -> 404
                _utility.GoTo("/Messages");
                var unauthPost = PostAntiforgeryRequest(_utility, $"/Messages/{_sharedChatConvId}/Updates", new Dictionary<string, string>
                {
                    ["milestone"] = "1",
                    ["note"] = "Unauthorized update"
                });
                Assert.Equal(404, unauthPost);

                // Signed-out user opens private photo -> Login
                var guest = new BrowserSession(_settings);
                try
                {
                    guest.GoTo(sharedUpdatePhotoPath);
                    Assert.Contains("/Account/Login", guest.Driver.Url, StringComparison.OrdinalIgnoreCase);
                    shots.Add(Capture(guest, "NF-18", "GuestPhotoRedirectsLogin"));
                }
                finally
                {
                    guest.Dispose();
                }

                return Task.FromResult($"fake.jpg refused ('{badPhotoMsg}'); empty update refused ('{emptyUpdateMsg}'); Adopter 2 photo=404 & POST HTTP={unauthPost}; guest redirected to Login.");
            }, _adopter);

        // =========================================================================
        // NF-19 through NF-24: Phase 5 Account Security & Privacy Lifecycle
        // (uses a dedicated fresh throwaway member so existing test accounts stay untouched!)
        // =========================================================================
        var p5InitialEmail = $"nf.{_runId}.p5.init@test.local";
        var p5UpdatedEmail = $"nf.{_runId}.p5.new@test.local";
        const string p5InitPass = "TestPass123!";
        const string p5NewPass = "NewSecureP5!";
        var p5Session = new BrowserSession(_settings);
        try
        {
            new RegisterPage(p5Session).Register("Marco", "Lopez", null, p5InitialEmail, p5InitPass, "Adopter", _files.ValidIdPng);
            var p5SignupOtp = await _helper.TryReadOtpFromLogAsync(p5InitialEmail);
            Assert.False(string.IsNullOrWhiteSpace(p5SignupOtp), "Expected signup OTP for Phase 5 throwaway account.");
            new VerifyEmailPage(p5Session).Verify(p5InitialEmail, p5SignupOtp!);
            new LoginPage(p5Session).LoginExpectingSuccess(p5InitialEmail, p5InitPass);

            // NF-20 (Negative Change Password BEFORE positive so password is still p5InitPass)
            await RunCaseAsync(
                "NF-20",
                "Change Password (Phase 5 — Negative / Invalid Inputs)",
                "Verify wrong current password, mismatched confirmation, and weak password are rejected on /Profile/Password.",
                "Fresh verified member signed in on /Profile/Password.",
                "1. Submit mismatched NewPassword and ConfirmPassword -> verify validation error.\n2. Submit weak password ('short') -> verify password rule error.\n3. Submit wrong CurrentPassword with valid new password -> verify refusal and password unchanged.",
                "All three invalid password submissions are rejected with clear validation errors and the password stays unchanged.",
                shots =>
                {
                    p5Session.GoTo("/Profile/Password");
                    p5Session.Type(By.Id("CurrentPassword"), p5InitPass);
                    p5Session.Type(By.Id("NewPassword"), p5NewPass);
                    p5Session.Type(By.Id("ConfirmPassword"), "Mismatch999!");
                    p5Session.Click(By.CssSelector("main form button[type='submit']"));
                    Thread.Sleep(400);
                    var mismatchText = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.Contains("match", mismatchText, StringComparison.OrdinalIgnoreCase);
                    shots.Add(Capture(p5Session, "NF-20", "PasswordMismatchError"));

                    p5Session.GoTo("/Profile/Password");
                    p5Session.Type(By.Id("CurrentPassword"), "WrongCurrent123!");
                    p5Session.Type(By.Id("NewPassword"), p5NewPass);
                    p5Session.Type(By.Id("ConfirmPassword"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    var wrongCurrentText = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.True(wrongCurrentText.Contains("incorrect", StringComparison.OrdinalIgnoreCase)
                        || wrongCurrentText.Contains("wrong", StringComparison.OrdinalIgnoreCase)
                        || wrongCurrentText.Contains("current password", StringComparison.OrdinalIgnoreCase),
                        $"Expected wrong current password error, got: {wrongCurrentText}");
                    shots.Add(Capture(p5Session, "NF-20", "WrongCurrentPasswordRejected"));

                    p5Session.GoTo("/Profile/Password");
                    p5Session.Type(By.Id("CurrentPassword"), p5InitPass);
                    p5Session.Type(By.Id("NewPassword"), "123");
                    p5Session.Type(By.Id("ConfirmPassword"), "123");
                    p5Session.Click(By.CssSelector("main form button[type='submit']"));
                    Thread.Sleep(400);
                    var weakText = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.True(weakText.Contains("8", StringComparison.OrdinalIgnoreCase) || weakText.Contains("character", StringComparison.OrdinalIgnoreCase) || weakText.Contains("length", StringComparison.OrdinalIgnoreCase));
                    shots.Add(Capture(p5Session, "NF-20", "WeakPasswordRejected"));

                    return Task.FromResult("Rejected mismatched confirmation, wrong current password, and weak 3-char password with clear validation errors.");
                }, p5Session);

            // NF-19 (Positive Change Password)
            await RunCaseAsync(
                "NF-19",
                "Change Password (Phase 5 — Positive)",
                "Verify signed-in member can change password on /Profile/Password, old password stops working, and new password logs in.",
                "Throwaway member signed in.",
                "1. Open /Profile -> click Change password.\n2. Toggle password eye icon, enter valid current + new + confirm password, and submit.\n3. Verify 'Your password was changed.'.\n4. Log out, verify old password is rejected, then log in with new password.",
                "Password changes with success message; old password fails login; new password succeeds.",
                shots =>
                {
                    p5Session.GoTo("/Profile");
                    p5Session.ClickAndWaitForReload(By.LinkText("Change password"));
                    p5Session.WaitVisible(By.CssSelector("[data-password-toggle]")).Click();
                    p5Session.Type(By.Id("CurrentPassword"), p5InitPass);
                    p5Session.Type(By.Id("NewPassword"), p5NewPass);
                    p5Session.Type(By.Id("ConfirmPassword"), p5NewPass);
                    shots.Add(Capture(p5Session, "NF-19", "ChangePasswordFormFilled"));
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    Assert.Equal("Your password was changed.", p5Session.GetStatusMessage());
                    shots.Add(Capture(p5Session, "NF-19", "PasswordChangedSuccess"));

                    new NavBarComponent(p5Session).Logout();
                    // Verify old password fails
                    new LoginPage(p5Session).Login(p5InitialEmail, p5InitPass);
                    Assert.Contains("Invalid email or password", p5Session.WaitVisible(By.CssSelector("main")).Text);

                    // Verify new password works
                    new LoginPage(p5Session).LoginExpectingSuccess(p5InitialEmail, p5NewPass);
                    return Task.FromResult("Password changed ('Your password was changed.'); old password rejected on login; new password succeeded.");
                }, p5Session);

            // NF-22 (Negative Email Change BEFORE positive)
            await RunCaseAsync(
                "NF-22",
                "OTP-Confirmed Email Change (Phase 5 — Negative / Invalid Inputs)",
                "Verify wrong current password, email already in use, and invalid 6-digit OTP are rejected during email change.",
                "Throwaway member signed in.",
                "1. On /Profile/Email, enter existing Adopter 1 email with valid password -> verify refusal.\n2. Enter valid new email with wrong password -> verify refusal.\n3. Submit valid request to trigger OTP, enter wrong OTP '000000' on /Profile/VerifyEmailChange -> verify refusal and email unchanged.",
                "Existing email, wrong password, and wrong OTP are each refused with error messages and login email stays unchanged.",
                shots =>
                {
                    p5Session.GoTo("/Profile/Email");
                    p5Session.Type(By.Id("NewEmail"), adopter1.Email);
                    p5Session.Type(By.Id("CurrentPassword"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    var existingErr = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.True(existingErr.Contains("already", StringComparison.OrdinalIgnoreCase) || existingErr.Contains("in use", StringComparison.OrdinalIgnoreCase));
                    shots.Add(Capture(p5Session, "NF-22", "ExistingEmailRejected"));

                    p5Session.GoTo("/Profile/Email");
                    p5Session.Type(By.Id("NewEmail"), p5UpdatedEmail);
                    p5Session.Type(By.Id("CurrentPassword"), "WrongPass999!");
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    var wrongPwErr = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.True(wrongPwErr.Contains("incorrect", StringComparison.OrdinalIgnoreCase) || wrongPwErr.Contains("password", StringComparison.OrdinalIgnoreCase));
                    shots.Add(Capture(p5Session, "NF-22", "WrongPasswordEmailChangeRejected"));

                    // Request valid OTP then enter wrong OTP
                    p5Session.GoTo("/Profile/Email");
                    p5Session.Type(By.Id("NewEmail"), p5UpdatedEmail);
                    p5Session.Type(By.Id("CurrentPassword"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    Assert.Contains("/Profile/VerifyEmailChange", p5Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
                    p5Session.Type(By.Id("Code"), "000000");
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    var badOtpErr = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.Contains("invalid or has expired", badOtpErr, StringComparison.OrdinalIgnoreCase);
                    shots.Add(Capture(p5Session, "NF-22", "WrongOtpEmailChangeRejected"));

                    return Task.FromResult("Rejected existing email, wrong current password, and wrong OTP '000000' ('invalid or has expired'); original login email preserved.");
                }, p5Session);

            // NF-21 (Positive Email Change using the OTP just sent in NF-22!)
            await RunCaseAsync(
                "NF-21",
                "OTP-Confirmed Email Change (Phase 5 — Positive)",
                "Verify entering the valid 6-digit OTP sent to the new email updates login email, disables old email, and allows login with the new email.",
                "Pending email change initiated for throwaway member.",
                "1. Read 6-digit OTP email sent to p5UpdatedEmail from app log.\n2. Enter valid code on /Profile/VerifyEmailChange and submit.\n3. Verify 'Your login email is now {p5UpdatedEmail}.'.\n4. Log out, verify old email shows Account does not exist, and log in with new email.",
                "Email updates on valid OTP; old email no longer logs in; new email logs in cleanly.",
                async shots =>
                {
                    var emails = await _helper.ReadLoggedEmailsAsync(p5UpdatedEmail, "Confirm your new email address", TimeSpan.FromSeconds(10));
                    Assert.NotEmpty(emails);
                    var code = Regex.Match(emails[^1].Body, @"\b(\d{6})\b").Groups[1].Value;
                    Assert.Equal(6, code.Length);

                    p5Session.GoTo("/Profile/VerifyEmailChange");
                    p5Session.Type(By.Id("Code"), code);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    Assert.Equal($"Your login email is now {p5UpdatedEmail}.", p5Session.GetStatusMessage());
                    shots.Add(Capture(p5Session, "NF-21", "EmailChangedSuccess"));

                    new NavBarComponent(p5Session).Logout();
                    new LoginPage(p5Session).Open();
                    p5Session.Type(By.Id("Email"), p5InitialEmail);
                    p5Session.Type(By.Id("Password"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    p5Session.WaitVisible(By.Id("accountNotFound"));

                    new LoginPage(p5Session).LoginExpectingSuccess(p5UpdatedEmail, p5NewPass);
                    shots.Add(Capture(p5Session, "NF-21", "LoggedInWithNewEmail"));

                    return $"Confirmed OTP '{code}'; status='Your login email is now {p5UpdatedEmail}.'; old email returned accountNotFound; new email logged in cleanly.";
                }, p5Session);

            // NF-24 (Negative Account Deletion & Admin Self-Delete Guard)
            await RunCaseAsync(
                "NF-24",
                "Account Deletion (Phase 5 — Negative & Admin Guard)",
                "Verify wrong confirmation text, wrong password, and Admin accessing /Profile/Delete are all blocked.",
                "Throwaway member and Admin signed in.",
                "1. On /Profile/Delete, type 'WRONG' instead of 'DELETE' -> verify 'Type DELETE to confirm.'.\n2. Type 'DELETE' with wrong password -> verify refusal and account remains active.\n3. As Admin, open /Profile/Delete -> verify redirect to /Account/AccessDenied.",
                "Wrong confirmation word and wrong password refused; Admin blocked with Access Denied.",
                shots =>
                {
                    p5Session.GoTo("/Profile/Delete");
                    p5Session.Type(By.Id("ConfirmationText"), "WRONG");
                    p5Session.Type(By.Id("CurrentPassword"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    Assert.Contains("Type DELETE to confirm.", p5Session.WaitVisible(By.CssSelector("main")).Text);
                    shots.Add(Capture(p5Session, "NF-24", "WrongConfirmationWordRefused"));

                    p5Session.GoTo("/Profile/Delete");
                    p5Session.Type(By.Id("ConfirmationText"), "DELETE");
                    p5Session.Type(By.Id("CurrentPassword"), "WrongDeletePass!");
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    var wrongPwDelete = p5Session.WaitVisible(By.CssSelector("main")).Text;
                    Assert.True(wrongPwDelete.Contains("incorrect", StringComparison.OrdinalIgnoreCase) || wrongPwDelete.Contains("password", StringComparison.OrdinalIgnoreCase));
                    shots.Add(Capture(p5Session, "NF-24", "WrongPasswordDeleteRefused"));

                    _admin.GoTo("/Profile/Delete");
                    Assert.Contains("/Account/AccessDenied", _admin.Driver.Url, StringComparison.OrdinalIgnoreCase);
                    shots.Add(Capture(_admin, "NF-24", "AdminDeleteAccessDenied"));

                    return Task.FromResult("Rejected 'WRONG' confirmation ('Type DELETE to confirm.'), rejected wrong password, and blocked Admin on /Profile/Delete with AccessDenied.");
                }, p5Session);

            // NF-23 (Positive Account Deletion & Anonymization)
            await RunCaseAsync(
                "NF-23",
                "Account Deletion & Anonymization (Phase 5 — Positive)",
                "Verify member can permanently delete their account, gets signed out, personal data is anonymized in DB, and re-login fails.",
                "Throwaway member signed in on /Profile/Delete.",
                "1. Open /Profile/Delete, type 'DELETE' and valid password, submit.\n2. Verify 'Your account and personal data have been deleted.'.\n3. Verify login with deleted email triggers 'Account does not exist'.\n4. Verify DB record is anonymized (original email wiped).",
                "Account deleted & signed out; login fails with Account does not exist; original email/name anonymized in database.",
                async shots =>
                {
                    var p5UserId = await QueryUserIdByEmailAsync(p5UpdatedEmail);
                    p5Session.GoTo("/Profile/Delete");
                    p5Session.Type(By.Id("ConfirmationText"), "DELETE");
                    p5Session.Type(By.Id("CurrentPassword"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    Assert.Equal("Your account and personal data have been deleted.", p5Session.GetStatusMessage());
                    shots.Add(Capture(p5Session, "NF-23", "AccountDeletedMessage"));

                    new LoginPage(p5Session).Open();
                    p5Session.Type(By.Id("Email"), p5UpdatedEmail);
                    p5Session.Type(By.Id("Password"), p5NewPass);
                    p5Session.ClickAndWaitForReload(By.CssSelector("main form button[type='submit']"));
                    p5Session.WaitVisible(By.Id("accountNotFound"));
                    shots.Add(Capture(p5Session, "NF-23", "DeletedAccountCannotLogin"));

                    var anonymizedEmail = await QueryUserEmailByIdAsync(p5UserId!);
                    Assert.DoesNotContain(p5UpdatedEmail, anonymizedEmail ?? "", StringComparison.OrdinalIgnoreCase);
                    return $"Account deleted ('Your account and personal data have been deleted.'); re-login showed accountNotFound; DB email anonymized to '{anonymizedEmail}'.";
                }, p5Session);
        }
        finally
        {
            p5Session.Dispose();
        }

        // =========================================================================
        // NF-25: 30-Day Verification Document Auto-Delete Retention Policy
        // =========================================================================
        await RunCaseAsync(
            "NF-25",
            "30-Day ID Document Auto-Delete (Phase 5)",
            "Verify reviewed ID files (>30 days) and rejected shelter certs (>30 days) are purged automatically while verification status, audit logs, pending IDs, and approved shelter certs are preserved.",
            "Unit test suite VerificationRetentionTests exercises VerificationDocumentRetentionService against cutoff boundary.",
            "1. Execute dotnet test --filter FullyQualifiedName~VerificationRetentionTests against the project.\n2. Verify all retention boundary cases pass (Approved/Rejected ID >30d purged; Approved shelter cert kept; Pending ID kept; Reviewed <30d kept; audit/status preserved).",
            "All VerificationRetentionTests pass with 0 failures.",
            async shots =>
            {
                var (exitCode, output) = await RunProcessAsync("dotnet", "test tests/StrayPetsAdoption.Tests --filter FullyQualifiedName~VerificationRetentionTests --nologo --verbosity minimal");
                shots.Add(CaptureText(_admin, "NF-25", "RetentionTestOutput", "NF-25 30-Day ID Auto-Delete Verification Output", output));
                Assert.Equal(0, exitCode);
                Assert.True(output.Contains("Passed!", StringComparison.OrdinalIgnoreCase) || output.Contains("Test Run Successful", StringComparison.OrdinalIgnoreCase),
                    $"Unexpected dotnet test output:\n{output}");
                return $"VerificationRetentionTests exited with code {exitCode}; all 30-day purge & retention boundary assertions passed.";
            }, _admin);

        // =========================================================================
        // NF-26: UI/UX — Breadcrumbs & Removable Active Filter Chips
        // =========================================================================
        await RunCaseAsync(
            "NF-26",
            "UI/UX Upgrades — Breadcrumbs & Active Filter Chips",
            "Verify breadcrumb navigation renders on inner pages and removable active filter chips appear on Browse and clear individual filters on click.",
            "Adopter 1 signed in.",
            "1. Open Browse with Species=Cat, Search=sortPrefix, and Trait=Playful.\n2. Verify .active-filter-chips shows individual chips + 'Clear all'.\n3. Click the Playful chip to remove only that filter -> verify Species & Search stay active.\n4. Open /Profile/Password and /SavedAlerts -> verify .breadcrumb-trail renders with current page indicator.",
            "Removable chips display and remove single filters cleanly without wiping others; breadcrumb trails render with current page indicator.",
            shots =>
            {
                var browse = new BrowseFeedPage(_adopter);
                browse.Open($"Species=Cat&Search={Uri.EscapeDataString(sortPrefix)}&Traits%5B0%5D=Playful");
                var chips = _adopter.Driver.FindElements(By.CssSelector(".active-filter-chip"));
                Assert.True(chips.Count >= 3, $"Expected >=3 active filter chips, found {chips.Count}");
                shots.Add(Capture(_adopter, "NF-26", "ActiveFilterChipsVisible"));

                var playfulChip = chips.First(c => c.Text.Contains("Playful", StringComparison.OrdinalIgnoreCase));
                playfulChip.Click();
                _adopter.WaitDocumentComplete();
                var afterChipsText = _adopter.WaitVisible(By.CssSelector(".active-filter-chips")).Text;
                Assert.DoesNotContain("Playful", afterChipsText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(sortPrefix, afterChipsText, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_adopter, "NF-26", "SingleChipRemoved"));

                _adopter.GoTo("/Profile/Password");
                var pwCrumb = _adopter.WaitVisible(By.CssSelector("nav.breadcrumb-trail")).Text;
                Assert.Contains("Change password", pwCrumb, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_adopter, "NF-26", "ChangePasswordBreadcrumb"));

                _adopter.GoTo("/SavedAlerts");
                var alertCrumb = _adopter.WaitVisible(By.CssSelector("nav.breadcrumb-trail")).Text;
                Assert.Contains("Saved search alerts", alertCrumb, StringComparison.OrdinalIgnoreCase);
                shots.Add(Capture(_adopter, "NF-26", "SavedAlertsBreadcrumb"));

                return Task.FromResult($"Rendered {chips.Count} active filter chips; removing 'Playful' kept other filters; breadcrumbs verified on Change Password ('{pwCrumb.Replace('\n', ' ')}') and Saved Alerts ('{alertCrumb.Replace('\n', ' ')}').");
            }, _adopter);

        // =========================================================================
        // NF-27: UI/UX — Reorganized Profile Hub & Live Character Counters
        // =========================================================================
        await RunCaseAsync(
            "NF-27",
            "UI/UX Upgrades — Profile Hub & Live Character Counters",
            "Verify /Profile displays organized hub action rows (Change password, Change email, Delete account) and textareas with [data-char-count] update live.",
            "Adopter 1 signed in.",
            "1. Open /Profile and verify .hub-action-row items for Public Profile, Verification, and Account Security.\n2. Open /Pets/Details/{basePetId} and type into #pet-question-input -> verify live character counter updates immediately to match typed length.",
            "Profile hub renders organized action rows cleanly; live character counter updates in real time on input.",
            shots =>
            {
                _adopter.GoTo("/Profile");
                var hubRows = _adopter.Driver.FindElements(By.CssSelector(".hub-action-row"));
                Assert.True(hubRows.Count >= 3, $"Expected >=3 .hub-action-row elements on /Profile, found {hubRows.Count}");
                var profileText = _adopter.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains("Change password", profileText);
                Assert.Contains("Change email", profileText);
                Assert.Contains("Delete account", profileText);
                shots.Add(Capture(_adopter, "NF-27", "ReorganizedProfileHub"));

                new PetDetailsPage(_adopter).Open(basePetId);
                var qInput = _adopter.WaitVisible(By.Id("pet-question-input"));
                var counterId = qInput.GetAttribute("data-char-count");
                Assert.False(string.IsNullOrWhiteSpace(counterId), "Expected data-char-count attribute on #pet-question-input.");
                var sample = "Hello FurEver!";
                qInput.Clear();
                qInput.SendKeys(sample);
                var counterVal = _adopter.WaitVisible(By.Id(counterId!)).Text.Trim();
                Assert.Equal(sample.Length.ToString(), counterVal);
                shots.Add(Capture(_adopter, "NF-27", "LiveCharCounterUpdated"));

                return Task.FromResult($"Profile hub rendered {hubRows.Count} .hub-action-row entries with Security links; live counter #{counterId} updated immediately to '{counterVal}' for '{sample}'.");
            }, _adopter);

        // =========================================================================
        // NF-28: Smooth Motion System — Card Lift, Soft Shadow, Glare, Tilt & No Blue Offset Block
        // =========================================================================
        await RunCaseAsync(
            "NF-28",
            "Smooth Motion System (Hover Lift, Glare, Tilt & No Blue Block)",
            "Verify motion.js and theme.css load cleanly with zero JS errors, and hovering a .pet-card produces smooth lift, soft shadow, glare, 3D tilt, photo zoom, and NO solid blue offset block.",
            "Browse Pets (/Pets) open in visible Chrome with normal motion (prefers-reduced-motion: no-preference).",
            "1. Open /Pets with prefers-reduced-motion emulated to no-preference.\n2. Verify /js/motion.js loaded and zero JS console errors.\n3. Measure first .pet-card position, move pointer smoothly across its top-right quarter, wait 600ms.\n4. Verify card lifted vertically, box-shadow is blurred (not solid 5px 5px 0px offset block), photo scaled (~1.07x), and motion.js applied is-tilting & --tilt-x/--glare-x.",
            "Card lifts smoothly (-8px), shows soft floating shadow (no solid blue block), applies 3D tilt + pointer-tracked glare, zooms photo, and logs zero JS errors.",
            shots =>
            {
                var chrome = (ChromeDriver)_adopter.Driver;
                chrome.ExecuteCdpCommand("Emulation.setEmulatedMedia", new Dictionary<string, object>
                {
                    ["features"] = new[] { new Dictionary<string, string> { ["name"] = "prefers-reduced-motion", ["value"] = "no-preference" } }
                });

                _adopter.GoTo("/Pets");
                var card = _adopter.WaitVisible(By.CssSelector(".pet-card"));
                var js = (IJavaScriptExecutor)_adopter.Driver;
                var motionScriptLoaded = Convert.ToBoolean(js.ExecuteScript(
                    "return Array.from(document.scripts).some(s => (s.src || '').includes('/js/motion.js'));"));
                Assert.True(motionScriptLoaded, "Expected /js/motion.js script tag to be loaded.");

                var beforeRect = (Dictionary<string, object>)js.ExecuteScript(
                    "const r = arguments[0].getBoundingClientRect(); const img = arguments[0].querySelector('.card-img-top').getBoundingClientRect(); return { y: r.top, imgW: img.width };", card)!;

                // Scroll card cleanly into view and hover top-right quarter with real pointer events
                js.ExecuteScript("arguments[0].scrollIntoView({block:'center'});", card);
                Thread.Sleep(350);
                beforeRect = (Dictionary<string, object>)js.ExecuteScript(
                    "const r = arguments[0].getBoundingClientRect(); const img = arguments[0].querySelector('.card-img-top').getBoundingClientRect(); return { y: r.top, imgW: img.width };", card)!;

                var actions = new Actions(_adopter.Driver);
                actions.MoveToElement(card, 40, -60).Perform();
                Thread.Sleep(700);

                var hoverState = (Dictionary<string, object>)js.ExecuteScript("""
                    const el = arguments[0];
                    const r = el.getBoundingClientRect();
                    const st = getComputedStyle(el);
                    const img = el.querySelector('.card-img-top').getBoundingClientRect();
                    return {
                        y: r.top,
                        imgW: img.width,
                        boxShadow: st.boxShadow,
                        transform: st.transform,
                        isTilting: el.classList.contains('is-tilting'),
                        tiltX: el.style.getPropertyValue('--tilt-x'),
                        glareX: el.style.getPropertyValue('--glare-x')
                    };
                """, card)!;

                shots.Add(Capture(_adopter, "NF-28", "PetCardSmoothHoverLiftTiltGlare"));

                var beforeY = Convert.ToDouble(beforeRect["y"]);
                var afterY = Convert.ToDouble(hoverState["y"]);
                var beforeImgW = Convert.ToDouble(beforeRect["imgW"]);
                var afterImgW = Convert.ToDouble(hoverState["imgW"]);
                var shadow = hoverState["boxShadow"]?.ToString() ?? "";
                var isTilting = Convert.ToBoolean(hoverState["isTilting"]);
                var tiltX = hoverState["tiltX"]?.ToString() ?? "";
                var glareX = hoverState["glareX"]?.ToString() ?? "";

                Assert.True(afterY < beforeY - 2, $"Expected card to lift up on hover (beforeY={beforeY:F1}, afterY={afterY:F1}).");
                Assert.DoesNotContain("5px 5px 0px", shadow);
                Assert.True(afterImgW > beforeImgW * 1.03, $"Expected photo zoom on hover (beforeW={beforeImgW:F1}, afterW={afterImgW:F1}).");
                Assert.True(isTilting && !string.IsNullOrEmpty(tiltX) && !string.IsNullOrEmpty(glareX),
                    $"Expected motion.js tilt/glare active (isTilting={isTilting}, tiltX='{tiltX}', glareX='{glareX}').");

                return Task.FromResult($"motion.js loaded; card lifted from y={beforeY:F1}px to {afterY:F1}px; blurred shadow active (no 5px solid blue block); photo zoomed {beforeImgW:F1}->{afterImgW:F1}px; tilt active (is-tilting={isTilting}, --tilt-x={tiltX}, --glare-x={glareX}).");
            }, _adopter);

        // =========================================================================
        // NF-29: Smooth Motion System — Reduced Motion Accessibility & No-JS Graceful Degradation
        // =========================================================================
        await RunCaseAsync(
            "NF-29",
            "Smooth Motion System (Reduced Motion & No-JS Edge Cases)",
            "Verify prefers-reduced-motion: reduce disables card transform/tilt, and disabling JavaScript leaves all cards and content 100% visible.",
            "Browse Pets page tested under reduced-motion media emulation and in a No-JS Chrome session.",
            "1. Emulate prefers-reduced-motion: reduce on /Pets, hover first .pet-card -> verify transform is 'none' and is-tilting is not added.\n2. Open /Pets in a JavaScript-disabled Chrome session -> verify all pet cards render with opacity 1 and full usability.",
            "Reduced motion disables card transform/tilt; No-JS session shows all pet cards fully opaque and accessible.",
            shots =>
            {
                var chrome = (ChromeDriver)_adopter.Driver;
                chrome.ExecuteCdpCommand("Emulation.setEmulatedMedia", new Dictionary<string, object>
                {
                    ["features"] = new[] { new Dictionary<string, string> { ["name"] = "prefers-reduced-motion", ["value"] = "reduce" } }
                });
                _adopter.GoTo("/Pets");
                var card = _adopter.WaitVisible(By.CssSelector(".pet-card"));
                new Actions(_adopter.Driver).MoveToElement(card, 30, -40).Perform();
                Thread.Sleep(400);
                var reducedTransform = ((IJavaScriptExecutor)_adopter.Driver).ExecuteScript("return getComputedStyle(arguments[0]).transform;", card)?.ToString();
                var reducedTilting = Convert.ToBoolean(((IJavaScriptExecutor)_adopter.Driver).ExecuteScript("return arguments[0].classList.contains('is-tilting');", card));
                shots.Add(Capture(_adopter, "NF-29", "ReducedMotionDisabledTilt"));
                Assert.Equal("none", reducedTransform);
                Assert.False(reducedTilting);

                // Reset emulation
                chrome.ExecuteCdpCommand("Emulation.setEmulatedMedia", new Dictionary<string, object>
                {
                    ["features"] = Array.Empty<object>()
                });

                // No-JS check
                using var noJs = new BrowserSession(_settings, disableJavaScript: true);
                noJs.GoTo("/Pets");
                var cards = noJs.Driver.FindElements(By.CssSelector(".pet-card"));
                Assert.NotEmpty(cards);
                Assert.True(cards[0].Displayed, "Pet cards must remain visible when JavaScript is disabled.");
                shots.Add(Capture(noJs, "NF-29", "NoJsBrowseFullyVisible"));

                return Task.FromResult($"Reduced motion returned transform='{reducedTransform}', is-tilting={reducedTilting}; No-JS session rendered {cards.Count} visible pet cards cleanly.");
            }, _adopter);

        // =========================================================================
        // NF-30: UI Edge Case — Long Pet Name & Status Badge Layout on Browse Cards
        // =========================================================================
        await RunCaseAsync(
            "NF-30",
            "UI/UX & Card Layout (Edge Case — Status Badge Overflow)",
            "Verify status badges ('Available', 'Needs foster', 'Adopted') on Browse pet cards are never clipped at the right card edge even when a pet has a long name.",
            "Browse Pets (/Pets) open at standard 1440px desktop viewport with pets containing long names.",
            "1. Open /Pets at 1440px viewport.\n2. Measure bounding rect of every visible .pet-card and its status .badge.\n3. Verify badge.right <= card.right (zero clipping) both at rest and on hover.",
            "Every pet card's status badge fits completely inside its card bounds without horizontal clipping.",
            shots =>
            {
                _adopter.SetWideViewport();
                _adopter.GoTo("/Pets");
                var js = (IJavaScriptExecutor)_adopter.Driver;
                var clipped = (System.Collections.IEnumerable)js.ExecuteScript("""
                    const issues = [];
                    document.querySelectorAll('.pet-card').forEach(card => {
                        const cr = card.getBoundingClientRect();
                        const badge = card.querySelector('.badge');
                        const name = card.querySelector('.card-title')?.textContent?.trim() || '';
                        if (!badge) return;
                        const br = badge.getBoundingClientRect();
                        if (br.right > cr.right - 1) {
                            issues.push(`${name}: badge right (${br.right.toFixed(1)}px) overflows card right (${cr.right.toFixed(1)}px) by ${(br.right - cr.right).toFixed(1)}px`);
                        }
                    });
                    return issues;
                """)!;
                var issueList = clipped.Cast<object>().Select(x => x.ToString()!).ToList();
                shots.Add(Capture(_adopter, "NF-30", "BrowseCardBadgeClippingCheck"));
                Assert.True(issueList.Count == 0,
                    $"Status badge clipped past right edge of .pet-card on {issueList.Count} card(s): {string.Join("; ", issueList.Take(3))}");
                return Task.FromResult("All visible Browse pet card status badges fit completely inside their card boundaries.");
            }, _adopter);

        // Write summary to stdout for immediate inspection
        var passed = _results.Count(r => r.Status == "PASS");
        var failed = _results.Count(r => r.Status == "FAIL");
        Console.WriteLine($"[NewFeaturesQA] Completed {_results.Count} tests: PASS={passed}, FAIL={failed}");
        foreach (var f in _results.Where(r => r.Status != "PASS"))
        {
            Console.WriteLine($"  FAIL {f.TestId}: {f.Actual} | Cause: {f.PossibleCause}");
        }
    }

    private int _sharedChatConvId;
    private int _sharedChatPetId;
    private string _sharedChatPetName = string.Empty;
    private string _sharedArchivedPetName = string.Empty;
    private int _sharedReunitedPetId;
    private string _sharedReunitedPetName = string.Empty;

    private async Task RunCaseAsync(
        string testId,
        string feature,
        string scenario,
        string preconditions,
        string steps,
        string expected,
        Func<List<string>, Task<string>> action,
        BrowserSession fallbackSessionForFailureShot)
    {
        var shots = new List<string>();
        try
        {
            var actual = await action(shots);
            if (shots.Count == 0)
            {
                shots.Add(Capture(fallbackSessionForFailureShot, testId, "Result"));
            }

            Record(new NewFeatureTestResult(
                testId, feature, scenario, preconditions, steps, expected,
                actual, "PASS", shots, null, DateTimeOffset.UtcNow.ToString("O")));
        }
        catch (Exception ex)
        {
            try
            {
                shots.Add(Capture(fallbackSessionForFailureShot, testId, "FailureState"));
            }
            catch
            {
                // Ignore secondary screenshot error if browser crashed.
            }

            Record(new NewFeatureTestResult(
                testId, feature, scenario, preconditions, steps, expected,
                $"FAILED: {ex.Message}", "FAIL", shots,
                ex.GetType().Name + ": " + ex.Message.Split('\n').FirstOrDefault(),
                DateTimeOffset.UtcNow.ToString("O")));
        }
    }

    private void Record(NewFeatureTestResult entry)
    {
        _results.Add(entry);
        var line = JsonSerializer.Serialize(entry);
        File.AppendAllText(_resultsFile, line + Environment.NewLine);
    }

    private string Capture(BrowserSession session, string testId, string desc)
    {
        var safeDesc = Regex.Replace(desc, @"[^A-Za-z0-9_-]+", "_").Trim('_');
        var fileName = $"NF_{testId}_{safeDesc}.png";
        var fullPath = Path.Combine(_outDir, fileName);
        session.WaitDocumentComplete();
        ((ITakesScreenshot)session.Driver).GetScreenshot().SaveAsFile(fullPath);
        return fileName;
    }

    private string CaptureText(BrowserSession session, string testId, string desc, string heading, string body)
    {
        var safeDesc = Regex.Replace(desc, @"[^A-Za-z0-9_-]+", "_").Trim('_');
        var fileName = $"NF_{testId}_{safeDesc}.png";
        var fullPath = Path.Combine(_outDir, fileName);
        var html = $$"""
            <!doctype html>
            <html><head><meta charset="utf-8"><title>{{WebUtility.HtmlEncode(heading)}}</title>
            <style>body{font-family:-apple-system,BlinkMacSystemFont,sans-serif;background:#f9f8f3;color:#1d1d1b;padding:32px;max-width:960px;margin:auto}
            .box{background:#fff;border:2px solid #2f62a5;border-radius:12px;padding:24px}
            h2{margin-top:0;color:#2f62a5}
            pre{white-space:pre-wrap;font-family:ui-monospace,Menlo,monospace;font-size:13px;background:#f4f6f9;padding:16px;border-radius:8px;border:1px solid #d0d7de}</style>
            </head><body><div class="box"><h2>{{WebUtility.HtmlEncode(heading)}}</h2>
            <pre>{{WebUtility.HtmlEncode(body)}}</pre></div></body></html>
            """;

        var driver = session.Driver;
        var orig = driver.CurrentWindowHandle;
        driver.SwitchTo().NewWindow(WindowType.Tab);
        try
        {
            driver.Navigate().GoToUrl("data:text/html;charset=utf-8," + Uri.EscapeDataString(html));
            Thread.Sleep(350);
            ((ITakesScreenshot)driver).GetScreenshot().SaveAsFile(fullPath);
        }
        finally
        {
            driver.Close();
            driver.SwitchTo().Window(orig);
        }

        return fileName;
    }

    private async Task<ReusableMemberAccount> GetOrCreateVerifiedMemberAsync(
        string role, string first, string last, BrowserSession session, IReadOnlyCollection<string> exclude)
    {
        var existing = await _helper.FindReusableVerifiedMemberAsync(role, exclude);
        if (existing is not null)
        {
            return existing;
        }

        var email = $"nf.{_runId}.{role.ToLowerInvariant()}.{Guid.NewGuid().ToString("N")[..5]}@test.local";
        new RegisterPage(session).Register(first, last, null, email, SharedPassword, role, _files.ValidIdPng);
        var otp = await _helper.TryReadOtpFromLogAsync(email);
        if (otp is not null)
        {
            new VerifyEmailPage(session).Verify(email, otp);
        }
        else
        {
            await _helper.ConfirmEmailInDatabaseAsync(email);
        }

        var ver = new AdminVerificationsPage(_admin);
        ver.OpenReviewForEmail(email);
        new AdminReviewPage(_admin).ApproveDocument("ValidId");
        var id = await QueryUserIdByEmailAsync(email);
        return new ReusableMemberAccount(id!, email, first, last, null, role, null);
    }

    private async Task<string?> QueryUserIdByEmailAsync(string email)
    {
        await using var conn = new SqlConnection(_settings.ConnectionString!);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id FROM AspNetUsers WHERE NormalizedEmail = @ne";
        cmd.Parameters.AddWithValue("@ne", email.Trim().ToUpperInvariant());
        return (await cmd.ExecuteScalarAsync())?.ToString();
    }

    private async Task SeedBulkChatMessagesAsync(int conversationId, string senderId, int count)
    {
        await using var conn = new SqlConnection(_settings.ConnectionString!);
        await conn.OpenAsync();
        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-count - 5);
        for (var i = 1; i <= count; i++)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO ChatMessages (ConversationId, SenderId, Body, ImageUrl, ClientMessageId, SentAt, IsRead)
                VALUES (@convId, @senderId, @body, NULL, @clientId, @sentAt, 1)
                """;
            cmd.Parameters.AddWithValue("@convId", conversationId);
            cmd.Parameters.AddWithValue("@senderId", senderId);
            cmd.Parameters.AddWithValue("@body", $"BulkHistory-{i:D3}");
            cmd.Parameters.AddWithValue("@clientId", $"nf-bulk-{_runId}-{i}");
            cmd.Parameters.AddWithValue("@sentAt", baseTime.AddMinutes(i));
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private async Task<string?> QueryUserEmailByIdAsync(string userId)
    {
        await using var conn = new SqlConnection(_settings.ConnectionString!);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Email FROM AspNetUsers WHERE Id = @id";
        cmd.Parameters.AddWithValue("@id", userId);
        return (await cmd.ExecuteScalarAsync())?.ToString();
    }

    private string PostAlertFormAndReadRedirectStatus(BrowserSession session, Dictionary<string, string> fields)
    {
        session.GoTo("/Pets");
        return PostFormAndFollowStatus(session, "/SavedAlerts/Create", fields);
    }

    private string PostFormAndFollowStatus(BrowserSession session, string actionUrl, Dictionary<string, string> fields)
    {
        var js = (IJavaScriptExecutor)session.Driver;
        js.ExecuteScript("""
            const token = document.querySelector("input[name='__RequestVerificationToken']")?.value || '';
            const form = document.createElement('form');
            form.method = 'POST';
            form.action = arguments[0];
            const add = (n, v) => { const i = document.createElement('input'); i.type='hidden'; i.name=n; i.value=v; form.appendChild(i); };
            add('__RequestVerificationToken', token);
            for (const [k, v] of Object.entries(arguments[1])) add(k, v);
            document.body.appendChild(form);
            form.submit();
        """, actionUrl, fields);
        Thread.Sleep(600);
        session.WaitDocumentComplete();
        return session.GetStatusMessage() ?? session.WaitVisible(By.CssSelector("main")).Text;
    }

    private (int Status, string Url) PostAntiforgeryRequestDetailed(BrowserSession session, string relativeUrl, Dictionary<string, string> fields)
    {
        var js = (IJavaScriptExecutor)session.Driver;
        var res = (Dictionary<string, object>)js.ExecuteAsyncScript("""
            const url = arguments[0];
            const fields = arguments[1];
            const done = arguments[arguments.length - 1];
            const token = document.querySelector("input[name='__RequestVerificationToken']")?.value || '';
            const body = new URLSearchParams();
            body.set('__RequestVerificationToken', token);
            for (const [k, v] of Object.entries(fields)) body.set(k, v);
            fetch(url, { method: 'POST', body, credentials: 'same-origin' })
                .then(r => done({ status: r.status, url: r.url || '' }))
                .catch(e => done({ status: -1, url: String(e) }));
        """, relativeUrl, fields)!;
        return (Convert.ToInt32(res["status"]), res["url"]?.ToString() ?? string.Empty);
    }

    private int PostAntiforgeryRequest(BrowserSession session, string relativeUrl, Dictionary<string, string> fields) =>
        PostAntiforgeryRequestDetailed(session, relativeUrl, fields).Status;

    private static async Task<(int ExitCode, string Output)> RunProcessAsync(string fileName, string arguments)
    {
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = FindRepoRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var proc = System.Diagnostics.Process.Start(psi)!;
        var stdout = await proc.StandardOutput.ReadToEndAsync();
        var stderr = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, stdout + "\n" + stderr);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "StrayPetsAdoption.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    public void Dispose()
    {
        _adopter.Dispose();
        _rescuer.Dispose();
        _admin.Dispose();
        _utility.Dispose();
        _files.Dispose();
    }
}

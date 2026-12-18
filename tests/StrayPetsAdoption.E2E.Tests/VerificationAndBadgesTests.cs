using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run test identities for the cumulative
/// Verification (VER-01..VER-22) and Verified Badges (BDG-01..BDG-05) Selenium E2E suite.
/// </summary>
public sealed class VerificationWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession MemberSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Adopter1 { get; }
    public TestAccount Adopter2 { get; }
    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }
    public TestAccount Rescuer3 { get; }
    public TestAccount Shelter1 { get; }
    public TestAccount Shelter2 { get; }
    public TestAccount UnverifiedUser { get; }

    public int? Rescuer1PetId { get; set; }
    public string Rescuer1PetName { get; }
    public string? Rescuer1UserId { get; set; }

    public int? Shelter1PetId { get; set; }
    public string Shelter1PetName { get; }
    public string? Shelter1UserId { get; set; }

    public int? Rescuer2PetId { get; set; }
    public string Rescuer2PetName { get; }

    public string UpgradedShelterName { get; }

    public VerificationWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        MemberSession = new BrowserSession(Settings);

        Adopter1 = new($"Juan", $"Dela Cruz", null, $"e2e.{RunId}.adopter1@test.local", "Adopter");
        Adopter2 = new($"Maria Clara", $"Santos", null, $"e2e.{RunId}.adopter2@test.local", "Adopter");
        Rescuer1 = new($"Pedro", $"Bautista", null, $"e2e.{RunId}.rescuer1@test.local", "Rescuer");
        Rescuer2 = new($"Jose", $"Reyes", "Jr.", $"e2e.{RunId}.rescuer2@test.local", "Rescuer");
        Rescuer3 = new($"Elena", $"Mendoza", null, $"e2e.{RunId}.rescuer3@test.local", "Rescuer");
        Shelter1 = new($"Ana", $"Garcia", null, $"e2e.{RunId}.shelter1@test.local", "Shelter", $"Happy Paws {RunId}");
        Shelter2 = new($"Lito", $"Navarro", null, $"e2e.{RunId}.shelter2@test.local", "Shelter", $"Safe Haven {RunId}");
        UnverifiedUser = new($"Noel", $"Unverified", null, $"e2e.{RunId}.unverified@test.local", "Adopter");

        Rescuer1PetName = $"Muning {RunId}";
        Shelter1PetName = $"Bantay {RunId}";
        Rescuer2PetName = $"Tala {RunId}";
        UpgradedShelterName = $"Reyes Animal Sanctuary {RunId}";
    }

    public async Task RegisterAndVerifyEmailAsync(BrowserSession session, TestAccount account, string? certPath = null)
    {
        var registerPage = new RegisterPage(session);
        registerPage.Register(
            account.GivenName,
            account.Surname,
            account.Suffix,
            account.Email,
            Password,
            account.Role,
            Files.ValidIdPng, Files.IdSelfiePng,
            account.ShelterName,
            certPath);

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

    public void RunWithScreenshotOnFailure(string testName, Action action)
    {
        try
        {
            action();
        }
        catch
        {
            TryCapture("admin", testName, AdminSession);
            TryCapture("member", testName, MemberSession);
            throw;
        }
    }

    public async Task RunWithScreenshotOnFailureAsync(string testName, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch
        {
            TryCapture("admin", testName, AdminSession);
            TryCapture("member", testName, MemberSession);
            throw;
        }
    }

    private static void TryCapture(string prefix, string testName, BrowserSession session)
    {
        try { session.CaptureScreenshot($"{prefix}-{testName}"); } catch { /* ignore screenshot failures */ }
    }

    public void Dispose()
    {
        AdminSession.Dispose();
        MemberSession.Dispose();
        Files.Dispose();
    }
}

public sealed record TestAccount(
    string GivenName,
    string Surname,
    string? Suffix,
    string Email,
    string Role,
    string? ShelterName = null)
{
    public string FullName => string.IsNullOrEmpty(Suffix)
        ? $"{GivenName} {Surname}"
        : $"{GivenName} {Surname} {Suffix}";
}

[Trait("Category", "E2E")]
[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class VerificationAndBadgesTests(VerificationWorkflowFixture fx)
    : IClassFixture<VerificationWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public Task Step01_RegisterAccounts_And_CheckPendingRestrictions_VER01_To_VER03() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step01_RegisterAccounts_And_CheckPendingRestrictions_VER01_To_VER03), async () =>
        {
            // Seed accounts for the cumulative workflow (and keep UnverifiedUser unconfirmed for VER-05).
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Adopter1);
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Adopter2);
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Rescuer1);
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Rescuer2);
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Shelter1, fx.Files.ShelterCertPdf);
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Shelter2, fx.Files.ShelterCertPng);

            new RegisterPage(fx.MemberSession).Register(
                fx.UnverifiedUser.GivenName,
                fx.UnverifiedUser.Surname,
                fx.UnverifiedUser.Suffix,
                fx.UnverifiedUser.Email,
                fx.Password,
                fx.UnverifiedUser.Role,
                fx.Files.ValidIdPng, fx.Files.IdSelfiePng);

            var login = new LoginPage(fx.MemberSession);
            var nav = new NavBarComponent(fx.MemberSession);
            var accountPage = new AccountVerificationPage(fx.MemberSession);

            // VER-01 & VER-03: Adopter 1 pending ID status, no upload form, no verified badge.
            login.Login(fx.Adopter1.Email, fx.Password);
            accountPage.Open();
            var adopter1Text = accountPage.GetMainText();
            Assert.Contains("Pending review", adopter1Text);
            Assert.False(accountPage.HasValidIdUploadForm(), "VER-01: Pending ID should not render upload form.");
            Assert.False(nav.HasAnyVerifiedBadgeInHeader(), "VER-03: Unapproved Adopter 1 should not have a verified badge.");
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-01", "Adopter1PendingReview",
                "Adopter 1 Account & Verification page displays 'Pending review' with no upload form.");
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-03", "UnapprovedNoVerifiedBadge",
                "Unapproved Adopter 1 shows no Verified badge in navbar or account menu.");

            // VER-02 & VER-03: Rescuer 1 blocked from List a pet.
            nav.Logout();
            login.Login(fx.Rescuer1.Email, fx.Password);
            nav.ClickListAPetFromMenu();
            fx.MemberSession.WaitUntil(d => d.Url.EndsWith("/Profile", StringComparison.OrdinalIgnoreCase)
                || d.Url.Contains("/Profile?", StringComparison.OrdinalIgnoreCase),
                "VER-02: Rescuer 1 should be redirected to /Profile.");
            Assert.Contains(
                "Your account must be verified before you can create or edit listings.",
                fx.MemberSession.GetStatusMessage());
            Assert.False(nav.HasAnyVerifiedBadgeInHeader(), "VER-03: Unapproved Rescuer 1 should not have a verified badge.");
            var rescuerBlockedShot = RetestRecorder.Capture(fx.MemberSession, 2, "VER-02", "RescuerBlockedListPet");
            fx.Rescuer1UserId = accountPage.GetAccountProfileId();

            // VER-02 & VER-03: Shelter 1 blocked from List a pet.
            nav.Logout();
            login.Login(fx.Shelter1.Email, fx.Password);
            nav.ClickListAPetFromMenu();
            fx.MemberSession.WaitUntil(d => d.Url.EndsWith("/Profile", StringComparison.OrdinalIgnoreCase)
                || d.Url.Contains("/Profile?", StringComparison.OrdinalIgnoreCase),
                "VER-02: Shelter 1 should be redirected to /Profile.");
            Assert.Contains(
                "Your account must be verified before you can create or edit listings.",
                fx.MemberSession.GetStatusMessage());
            Assert.False(nav.HasAnyVerifiedBadgeInHeader(), "VER-03: Unapproved Shelter 1 should not have a verified badge.");
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-02", "ShelterBlockedListPet",
                "Both Rescuer 1 and Shelter 1 were redirected to Account & verification with: 'Your account must be verified before you can create or edit listings.'",
                rescuerBlockedShot);
            fx.Shelter1UserId = accountPage.GetAccountProfileId();
        });

    [Fact, TestPriority(2)]
    public void Step02_AdminQueue_DocumentPreview_Download_Security_And_Encryption_VER05_To_VER10() =>
        fx.RunWithScreenshotOnFailure(nameof(Step02_AdminQueue_DocumentPreview_Download_Security_And_Encryption_VER05_To_VER10), () =>
        {
            new LoginPage(fx.AdminSession).Login(fx.Settings.AdminEmail, fx.Settings.AdminPassword);
            var queuePage = new AdminVerificationsPage(fx.AdminSession);
            queuePage.Open();
            var rows = queuePage.GetQueueRows();

            // VER-05: Confirmed accounts listed oldest first; unverified email account excluded.
            Assert.DoesNotContain(rows, r => string.Equals(r.Email, fx.UnverifiedUser.Email, StringComparison.OrdinalIgnoreCase));
            var idxAdopter1 = FindQueueIndex(rows, fx.Adopter1.Email);
            var idxAdopter2 = FindQueueIndex(rows, fx.Adopter2.Email);
            var idxRescuer1 = FindQueueIndex(rows, fx.Rescuer1.Email);
            var idxRescuer2 = FindQueueIndex(rows, fx.Rescuer2.Email);
            var idxShelter1 = FindQueueIndex(rows, fx.Shelter1.Email);
            Assert.True(idxAdopter1 < idxAdopter2 && idxAdopter2 < idxRescuer1 && idxRescuer1 < idxRescuer2 && idxRescuer2 < idxShelter1,
                "VER-05: Expected confirmed-email pending users to be ordered oldest first.");
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-05", "AdminVerificationQueue",
                "Verified-email accounts appear oldest first in Admin Verification Queue; unverified email account is excluded.");

            // VER-06: Adopter 1 ID image is previewed and opens in a new tab.
            queuePage.OpenReviewForEmail(fx.Adopter1.Email);
            var reviewPage = new AdminReviewPage(fx.AdminSession);
            Assert.True(reviewPage.HasIdImagePreviewLoaded(), "VER-06: Adopter ID preview image did not load.");
            var adopterDocUrl = reviewPage.GetDocumentUrls().Single();
            var previewAnchor = fx.AdminSession.WaitVisible(By.XPath("//a[@target='_blank' and .//img[@alt='Submitted document']]"));
            Assert.Equal("_blank", previewAnchor.GetAttribute("target"));
            var reviewPreviewShot = RetestRecorder.Capture(fx.AdminSession, 2, "VER-06", "IdImageReviewPreview");

            // Open in new tab and verify image renders cleanly.
            var originalWindow = fx.AdminSession.Driver.CurrentWindowHandle;
            previewAnchor.Click();
            fx.AdminSession.WaitUntil(d => d.WindowHandles.Count == 2, "VER-06: Expected preview to open a new tab.");
            var newTab = fx.AdminSession.Driver.WindowHandles.First(h => h != originalWindow);
            fx.AdminSession.Driver.SwitchTo().Window(newTab);
            fx.AdminSession.WaitUntil(d => d.Url.Contains("/Admin/Verifications/Document", StringComparison.OrdinalIgnoreCase),
                "VER-06: New tab should show document URL.");
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-06", "IdImageOpenedInNewTab",
                "Adopter ID image loaded in review preview and opened in a new browser tab.", reviewPreviewShot);
            fx.AdminSession.Driver.Close();
            fx.AdminSession.Driver.SwitchTo().Window(originalWindow);

            // VER-07: Shelter 1 shows ID preview AND Open PDF link, with separate Approve/Reject forms.
            queuePage.OpenReviewForEmail(fx.Shelter1.Email);
            Assert.True(reviewPage.HasIdImagePreviewLoaded(), "VER-07: Shelter 1 ID preview image did not load.");
            var openPdf = reviewPage.FindOpenPdfLink();
            Assert.NotNull(openPdf);
            Assert.Equal("_blank", openPdf!.GetAttribute("target"));
            Assert.Equal(2, fx.AdminSession.Driver.FindElements(By.XPath("//button[normalize-space()='Approve']")).Count);
            Assert.Equal(2, fx.AdminSession.Driver.FindElements(By.XPath("//button[normalize-space()='Reject']")).Count);
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-07", "ShelterReviewIdAndPdf",
                "Shelter 1 review shows ID preview, Open PDF link, and separate Approve/Reject decision forms.");

            // VER-08: Download both ID and PDF certificate, open in Chrome tabs, and verify valid file headers.
            fx.AdminSession.ClearDownloads();
            var downloadLinks = fx.AdminSession.Driver.FindElements(By.XPath("//a[normalize-space()='Download']"));
            Assert.Equal(2, downloadLinks.Count);
            downloadLinks[0].Click();
            var downloadedId = fx.AdminSession.WaitForDownloadedFile("ValidId");
            var idBytes = File.ReadAllBytes(downloadedId);
            Assert.True(idBytes.Length > 8 && idBytes[0] == 0x89 && idBytes[1] == 0x50, "VER-08: Downloaded ID is not a valid PNG.");
            var idOpenShot = RetestRecorder.CaptureUrlInNewTab(fx.AdminSession, 2, "VER-08", "DownloadedIdOpened", new Uri(downloadedId).AbsoluteUri);

            downloadLinks[1].Click();
            var downloadedCert = fx.AdminSession.WaitForDownloadedFile("ShelterCertificate");
            var certHeader = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(downloadedCert), 0, 5);
            Assert.Equal("%PDF-", certHeader);
            var pdfOpenShot = RetestRecorder.CaptureUrlInNewTab(fx.AdminSession, 2, "VER-08", "DownloadedPdfOpened", new Uri(downloadedCert).AbsoluteUri);
            RetestRecorder.Record(2, "VER-08", RetestRecorder.GetExpected("VER-08"),
                $"Downloaded Valid ID ({idBytes.Length} bytes PNG) and Shelter Certificate (%PDF-); both opened cleanly in Chrome.",
                "PASSED", idOpenShot, pdfOpenShot);

            // VER-09: Document URL blocked when signed out (Login) and when signed in as Adopter 1 (AccessDenied).
            using (var anonSession = new BrowserSession(fx.Settings))
            {
                anonSession.GoTo(adopterDocUrl);
                anonSession.WaitUntil(d => d.Url.Contains("/login", StringComparison.OrdinalIgnoreCase),
                    "VER-09: Signed-out user should be redirected to Login.");
                var docSignedOutShot = RetestRecorder.Capture(anonSession, 2, "VER-09", "DocSignedOutLogin");

                new LoginPage(anonSession).Login(fx.Adopter1.Email, fx.Password);
                anonSession.GoTo(adopterDocUrl);
                anonSession.WaitUntil(d => d.Url.Contains("/access-denied", StringComparison.OrdinalIgnoreCase),
                    "VER-09: Adopter should get Access Denied on document URL.");
                RetestRecorder.RecordPassed(anonSession, 2, "VER-09", "DocAdopterAccessDenied",
                    "Signed-out visit redirected to /login; Adopter 1 visit returned /access-denied.",
                    docSignedOutShot);
            }

            // VER-10: Strict check on all files in VerificationDocs folder (including startup keycheck).
            var allDocPaths = fx.Helper.ListAllVerificationDocPaths();
            var nonEncNames = allDocPaths
                .Select(Path.GetFileName)
                .Where(n => n is not null && !n.EndsWith(".enc", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var encryptedDocs = fx.Helper.ListEncryptedVerificationDocPaths();
            var sampleEncInfo = encryptedDocs.Count > 0
                ? BitConverter.ToString(File.ReadAllBytes(encryptedDocs[0]).Take(16).ToArray())
                : "none";
            var summaryBody = $"Directory: {Path.Combine(fx.Settings.StorageRoot ?? "", "VerificationDocs")}\n"
                + $"Total files: {allDocPaths.Count}\n"
                + $"Non-.enc files found: {(nonEncNames.Count == 0 ? "None" : string.Join(", ", nonEncNames))}\n"
                + $"Sample .enc file: {(encryptedDocs.Count > 0 ? Path.GetFileName(encryptedDocs[0]) : "none")}\n"
                + $"Sample .enc leading bytes (encrypted): {sampleEncInfo}";
            var ver10Shot = RetestRecorder.CaptureTextInNewTab(fx.AdminSession, 2, "VER-10", "VerificationDocsFolderCheck",
                "Storage:Root/VerificationDocs Inspection (VER-10)", summaryBody);

            if (nonEncNames.Count > 0)
            {
                RetestRecorder.Record(2, "VER-10", RetestRecorder.GetExpected("VER-10"),
                    $"Stored verification documents end in .enc and contain unreadable ciphertext ({sampleEncInfo}), but the VerificationDocs folder also contains non-.enc file(s): {string.Join(", ", nonEncNames)}.",
                    "FAILED", ver10Shot);
            }
            else
            {
                RetestRecorder.Record(2, "VER-10", RetestRecorder.GetExpected("VER-10"),
                    $"All {allDocPaths.Count} files in VerificationDocs end in .enc and contain unreadable encrypted bytes ({sampleEncInfo}).",
                    "PASSED", ver10Shot);
            }
        });

    [Fact, TestPriority(3)]
    public void Step03_AdminDecisions_BlockedAdopterApply_And_Concurrency_VER11_To_VER14_And_VER04() =>
        fx.RunWithScreenshotOnFailure(nameof(Step03_AdminDecisions_BlockedAdopterApply_And_Concurrency_VER11_To_VER14_And_VER04), () =>
        {
            var queuePage = new AdminVerificationsPage(fx.AdminSession);
            var reviewPage = new AdminReviewPage(fx.AdminSession);

            // VER-11: Reject Adopter 2's ID without reason (refused), then with reason ("Document rejected.").
            queuePage.OpenReviewForEmail(fx.Adopter2.Email);
            reviewPage.RejectDocument("ValidId", string.Empty, bypassHtmlRequired: true);
            Assert.Contains("Enter a rejection reason", fx.AdminSession.GetStatusMessage());
            var emptyRejectShot = RetestRecorder.Capture(fx.AdminSession, 2, "VER-11", "RejectWithoutReasonRefused");
            reviewPage.RejectDocument("ValidId", "Blurry ID photo");
            Assert.Equal("Document rejected.", fx.AdminSession.GetStatusMessage());
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.CssSelector("h1 .verified-tag")));
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-11", "RejectWithReasonSuccess",
                "Rejecting without a reason was refused ('Enter a rejection reason...'); rejecting with a reason succeeded with 'Document rejected.'",
                emptyRejectShot);

            // VER-12: Approve Rescuer 1, Rescuer 2, and Shelter 1's ID only.
            queuePage.OpenReviewForEmail(fx.Rescuer1.Email);
            reviewPage.ApproveDocument("ValidId");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            queuePage.OpenReviewForEmail(fx.Rescuer2.Email);
            reviewPage.ApproveDocument("ValidId");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            queuePage.OpenReviewForEmail(fx.Shelter1.Email);
            reviewPage.ApproveDocument("ValidId");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());
            var approvedAdminShot = RetestRecorder.Capture(fx.AdminSession, 2, "VER-12", "ShelterIdOnlyApprovedAdmin");

            // Shelter 1 (still signed in on MemberSession) still cannot list pets and has no badge.
            var nav = new NavBarComponent(fx.MemberSession);
            fx.MemberSession.GoTo("/MyPets/Create");
            fx.MemberSession.WaitUntil(d => d.Url.EndsWith("/Profile", StringComparison.OrdinalIgnoreCase),
                "VER-12: Shelter 1 with only ID approved should still be blocked from creating listings.");
            Assert.False(nav.HasAnyVerifiedBadgeInHeader(), "VER-12: Shelter 1 should have no badge before certificate approval.");
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-12", "ShelterIdOnlyStillBlocked",
                "Approved IDs for Rescuer 1, Rescuer 2, and Shelter 1 ('Document approved.'); Shelter 1 still cannot list pets and has no badge.",
                approvedAdminShot);

            // VER-13: Approve Shelter 1's certificate -> Shelter 1 can now list pets.
            reviewPage.ApproveDocument("ShelterCertificate");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            fx.Shelter1PetId = new PetCreatePage(fx.MemberSession).CreatePet(
                fx.Shelter1PetName,
                "Dog",
                "Aspin",
                12,
                "Male",
                "Medium",
                "Healthy and vaccinated",
                "Rescued near the market and ready for adoption.",
                fx.Files.PetJpg);
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-13", "ShelterCertApprovedCanList",
                $"Approved Shelter 1's certificate ('Document approved.'); Shelter 1 listed pet '{fx.Shelter1PetName}' successfully.");

            // Rescuer 1 lists a pet so VER-04 and BDG-02..04 have a Rescuer listing too.
            nav.Logout();
            new LoginPage(fx.MemberSession).Login(fx.Rescuer1.Email, fx.Password);
            fx.Rescuer1PetId = new PetCreatePage(fx.MemberSession).CreatePet(
                fx.Rescuer1PetName,
                "Cat",
                "Puspin",
                6,
                "Female",
                "Small",
                "Healthy, dewormed",
                "Friendly kitten looking for a loving indoor home.",
                fx.Files.PetJpg);

            // VER-04: Before approving Adopter 1, Adopter 1 clicks Apply to adopt -> sent to /Profile with error message.
            nav.Logout();
            new LoginPage(fx.MemberSession).Login(fx.Adopter1.Email, fx.Password);
            var petDetails = new PetDetailsPage(fx.MemberSession);
            petDetails.Open(fx.Rescuer1PetId.Value);
            petDetails.ClickApplyToAdopt();
            fx.MemberSession.WaitUntil(d => d.Url.EndsWith("/Profile", StringComparison.OrdinalIgnoreCase),
                "VER-04: Unapproved Adopter 1 should be redirected to /Profile.");
            Assert.Equal("Your ID must be approved before you can apply to adopt.", fx.MemberSession.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-04", "AdopterBlockedBeforeIdApproval",
                "Unapproved Adopter 1 clicking Apply to adopt was sent to /Profile with: 'Your ID must be approved before you can apply to adopt.'");

            // VER-14: Open Adopter 1's review in two tabs, approve in Tab 1, reject in Tab 2 -> second refused.
            var reviewUrl = queuePage.OpenReviewForEmail(fx.Adopter1.Email);
            var tab1 = fx.AdminSession.Driver.CurrentWindowHandle;
            ((IJavaScriptExecutor)fx.AdminSession.Driver).ExecuteScript("window.open(arguments[0], '_blank');", reviewUrl);
            fx.AdminSession.WaitUntil(d => d.WindowHandles.Count == 2, "VER-14: Expected second review tab.");
            var tab2 = fx.AdminSession.Driver.WindowHandles.First(h => h != tab1);

            fx.AdminSession.Driver.SwitchTo().Window(tab1);
            reviewPage.ApproveDocument("ValidId");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            fx.AdminSession.Driver.SwitchTo().Window(tab2);
            reviewPage.RejectDocument("ValidId", "Concurrent rejection attempt");
            Assert.Equal("This action is not allowed for the item's current state.", fx.AdminSession.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-14", "ConcurrentReviewConflictRefused",
                "Second concurrent tab review was refused with: 'This action is not allowed for the item's current state.'");
            fx.AdminSession.Driver.Close();
            fx.AdminSession.Driver.SwitchTo().Window(tab1);
        });

    [Fact, TestPriority(4)]
    public void Step04_Reupload_LiveBadgeRefresh_And_ShelterReupload_VER15_To_VER18() =>
        fx.RunWithScreenshotOnFailure(nameof(Step04_Reupload_LiveBadgeRefresh_And_ShelterReupload_VER15_To_VER18), () =>
        {
            var queuePage = new AdminVerificationsPage(fx.AdminSession);
            var reviewPage = new AdminReviewPage(fx.AdminSession);

            // Use a dedicated session for Adopter 2 so VER-17 proves verification takes effect without re-login.
            using (var adopter2Session = new BrowserSession(fx.Settings))
            {
                new LoginPage(adopter2Session).Login(fx.Adopter2.Email, fx.Password);
                var adopter2Profile = new AccountVerificationPage(adopter2Session);
                adopter2Profile.Open();

                // VER-15: Rejected status, rejection reason, and upload form visible.
                var textBefore = adopter2Profile.GetMainText();
                Assert.Contains("Rejected", textBefore);
                Assert.Contains("Blurry ID photo", textBefore);
                Assert.True(adopter2Profile.HasValidIdUploadForm(), "VER-15: Expected upload form after rejection.");
                RetestRecorder.RecordPassed(adopter2Session, 2, "VER-15", "Adopter2RejectedWithReason",
                    "Adopter 2 Account & verification shows Rejected status, rejection reason 'Blurry ID photo', and upload form.");

                // VER-16: Upload new ID -> pending status & back in Admin queue.
                adopter2Profile.UploadValidId(fx.Files.ValidIdReplacementPng, fx.Files.IdSelfieReplacementJpg);
                Assert.Equal("Your ID was submitted for review.", adopter2Session.GetStatusMessage());
                Assert.Contains("Pending review", adopter2Profile.GetMainText());
                var reuploadShot = RetestRecorder.Capture(adopter2Session, 2, "VER-16", "Adopter2PendingAfterReupload");

                queuePage.OpenReviewForEmail(fx.Adopter2.Email);
                RetestRecorder.RecordPassed(fx.AdminSession, 2, "VER-16", "Adopter2BackInQueue",
                    "Uploading new ID displayed 'Your ID was submitted for review.', switched status to Pending review, and returned account to Admin queue.",
                    reuploadShot);

                // VER-17: Admin approves new ID -> Adopter 2 is verified immediately without logging in again.
                reviewPage.ApproveDocument("ValidId");
                Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

                adopter2Profile.Open();
                var adopter2Nav = new NavBarComponent(adopter2Session);
                Assert.Contains("Verified Adopter", adopter2Nav.GetWideBarVerifiedBadge());
                RetestRecorder.RecordPassed(adopter2Session, 2, "VER-17", "Adopter2VerifiedWithoutRelogin",
                    "After Admin approval, Adopter 2 showed 'Verified Adopter' badge without logging in again.");
            }

            // VER-18: Reject Shelter 2's certificate; Shelter 2 sees reason, re-uploads; Admin approves.
            queuePage.OpenReviewForEmail(fx.Shelter2.Email);
            reviewPage.ApproveDocument("ValidId");
            reviewPage.RejectDocument("ShelterCertificate", "Expired permit");
            Assert.Equal("Document rejected.", fx.AdminSession.GetStatusMessage());

            new NavBarComponent(fx.MemberSession).Logout();
            new LoginPage(fx.MemberSession).Login(fx.Shelter2.Email, fx.Password);
            var shelter2Profile = new AccountVerificationPage(fx.MemberSession);
            shelter2Profile.Open();
            var shelter2Text = shelter2Profile.GetMainText();
            Assert.Contains("Rejected", shelter2Text);
            Assert.Contains("Expired permit", shelter2Text);
            var shelter2RejectShot = RetestRecorder.Capture(fx.MemberSession, 2, "VER-18", "Shelter2RejectedReason");

            shelter2Profile.SubmitShelterUpgrade(fx.Shelter2.ShelterName!, fx.Files.ShelterCertPdf);
            Assert.Equal("Your shelter documents were submitted for review.", fx.MemberSession.GetStatusMessage());

            queuePage.OpenReviewForEmail(fx.Shelter2.Email);
            reviewPage.ApproveDocument("ShelterCertificate");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            shelter2Profile.Open();
            Assert.Contains("Verified Shelter", new NavBarComponent(fx.MemberSession).GetWideBarVerifiedBadge());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-18", "Shelter2ReuploadApproved",
                "Shelter 2 saw rejection reason 'Expired permit', submitted a new certificate, and became Verified Shelter upon Admin approval.",
                shelter2RejectShot);
        });

    [Fact, TestPriority(5)]
    public Task Step05_RescuerToShelterUpgrade_VER19_To_VER22() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step05_RescuerToShelterUpgrade_VER19_To_VER22), async () =>
        {
            var memberNav = new NavBarComponent(fx.MemberSession);
            memberNav.Logout();

            // VER-19: Register Rescuer 3, verify email, and without approving ID verify no shelter upgrade form is shown.
            await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Rescuer3);
            new LoginPage(fx.MemberSession).Login(fx.Rescuer3.Email, fx.Password);
            var profilePage = new AccountVerificationPage(fx.MemberSession);
            profilePage.Open();
            Assert.False(profilePage.HasShelterUploadForm(), "VER-19: Unapproved rescuer must not see shelter upgrade form.");
            Assert.Contains("You can apply for a shelter upgrade once your ID is approved.", profilePage.GetMainText());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-19", "UnapprovedRescuerNoUpgradeForm",
                "Unapproved Rescuer 3 shows no shelter upgrade form ('You can apply for a shelter upgrade once your ID is approved.').");

            // VER-20: Rescuer 2 (approved) lists a pet first, then submits a shelter upgrade.
            memberNav.Logout();
            new LoginPage(fx.MemberSession).Login(fx.Rescuer2.Email, fx.Password);
            fx.Rescuer2PetId = new PetCreatePage(fx.MemberSession).CreatePet(
                fx.Rescuer2PetName,
                "Cat",
                "Puspin",
                10,
                "Male",
                "Medium",
                "Healthy",
                "Playful orange tabby rescued from the street.",
                fx.Files.PetJpg);

            profilePage.Open();
            profilePage.SubmitShelterUpgrade(fx.UpgradedShelterName, fx.Files.ShelterCertPdf);
            Assert.Equal("Your shelter documents were submitted for review.", fx.MemberSession.GetStatusMessage());
            Assert.Contains("Pending", profilePage.GetMainText());
            Assert.Contains("Verified Rescuer", memberNav.GetWideBarVerifiedBadge());
            var ver20Shot = RetestRecorder.Capture(fx.MemberSession, 2, "VER-20", "PendingUpgradeKeepsVerifiedRescuer");

            // Rescuer 2 can still access List a pet while upgrade is pending.
            fx.MemberSession.GoTo("/MyPets/Create");
            fx.MemberSession.WaitVisible(By.Id("Name"));
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-20", "PendingUpgradeCanStillList",
                "Rescuer 2 upgrade status is Pending while retaining Verified Rescuer badge and access to List a pet.",
                ver20Shot);

            // VER-21: Admin rejects upgrade -> still Verified Rescuer, rejection reason shown.
            var queuePage = new AdminVerificationsPage(fx.AdminSession);
            var reviewPage = new AdminReviewPage(fx.AdminSession);
            queuePage.OpenReviewForEmail(fx.Rescuer2.Email);
            reviewPage.RejectDocument("ShelterCertificate", "Permit scan is cropped");
            Assert.Equal("Document rejected.", fx.AdminSession.GetStatusMessage());

            profilePage.Open();
            Assert.Contains("Verified Rescuer", memberNav.GetWideBarVerifiedBadge());
            Assert.Contains("Permit scan is cropped", profilePage.GetMainText());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-21", "RejectedUpgradeKeepsRescuer",
                "Rejected upgrade shows reason 'Permit scan is cropped' while keeping Verified Rescuer status and badge.");

            // VER-22: Submit again and approve -> Shelter role, Verified Shelter badge, shelter name shown, existing listing kept.
            profilePage.SubmitShelterUpgrade(fx.UpgradedShelterName, fx.Files.ShelterCertPdf);
            queuePage.OpenReviewForEmail(fx.Rescuer2.Email);
            reviewPage.ApproveDocument("ShelterCertificate");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());

            profilePage.Open();
            var pageText = profilePage.GetMainText();
            Assert.Contains("Shelter", pageText);
            Assert.Contains(fx.UpgradedShelterName, pageText);
            Assert.Contains("Verified Shelter", memberNav.GetWideBarVerifiedBadge());
            var ver22ProfileShot = RetestRecorder.Capture(fx.MemberSession, 2, "VER-22", "UpgradedAccountShelter");

            var petDetails = new PetDetailsPage(fx.MemberSession);
            petDetails.Open(fx.Rescuer2PetId.Value);
            Assert.Contains(fx.UpgradedShelterName, petDetails.GetListedByText());
            Assert.Contains("Verified Shelter", petDetails.GetListedByBadgeText());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "VER-22", "UpgradedShelterExistingListing",
                $"Rescuer 2 became Shelter ('{fx.UpgradedShelterName}') with Verified Shelter badge, keeping existing listing '{fx.Rescuer2PetName}'.",
                ver22ProfileShot);
        });

    [Fact, TestPriority(6)]
    public void Step06_VerifiedBadgesAcrossSite_BDG01_To_BDG05() =>
        fx.RunWithScreenshotOnFailure(nameof(Step06_VerifiedBadgesAcrossSite_BDG01_To_BDG05), () =>
        {
            var nav = new NavBarComponent(fx.MemberSession);
            var login = new LoginPage(fx.MemberSession);

            // BDG-01: Check wide and narrow header badges for Shelter (currently signed in as upgraded Rescuer 2),
            // Rescuer 1, and Adopter 1.
            AssertBadgeInWideAndNarrowHeader(fx.MemberSession, nav, "Verified Shelter");
            var bdgShelterShot = RetestRecorder.Capture(fx.MemberSession, 2, "BDG-01", "HeaderVerifiedShelter");

            nav.Logout();
            login.Login(fx.Rescuer1.Email, fx.Password);
            AssertBadgeInWideAndNarrowHeader(fx.MemberSession, nav, "Verified Rescuer");
            var bdgRescuerShot = RetestRecorder.Capture(fx.MemberSession, 2, "BDG-01", "HeaderVerifiedRescuer");

            nav.Logout();
            login.Login(fx.Adopter1.Email, fx.Password);
            AssertBadgeInWideAndNarrowHeader(fx.MemberSession, nav, "Verified Adopter");
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "BDG-01", "HeaderVerifiedAdopter",
                "Verified Adopter, Verified Rescuer, and Verified Shelter badges appear next to Log out on wide windows and inside the account menu on narrow windows.",
                bdgShelterShot, bdgRescuerShot);

            // Adopter 1 applies for Rescuer 1's pet so BDG-04 can check applicant badge on owner's Applications page.
            new ApplyPage(fx.MemberSession).SubmitApplication(fx.Rescuer1PetId!.Value, "I have a safe indoor home and experience with cats.");

            // BDG-02: Pet cards in Browse pets show "By [name]" with Verified tag.
            var browse = new BrowsePetsPage(fx.MemberSession);
            browse.Search(fx.Rescuer1PetName);
            Assert.Contains(fx.Rescuer1.FullName, browse.GetCardOwnerLine(fx.Rescuer1PetName));
            Assert.Contains("Verified Rescuer", browse.GetCardVerifiedBadgeText(fx.Rescuer1PetName));
            var bdg2Rescuer = RetestRecorder.Capture(fx.MemberSession, 2, "BDG-02", "BrowseCardVerifiedRescuer");

            browse.Search(fx.Shelter1PetName);
            Assert.Contains(fx.Shelter1.ShelterName!, browse.GetCardOwnerLine(fx.Shelter1PetName));
            Assert.Contains("Verified Shelter", browse.GetCardVerifiedBadgeText(fx.Shelter1PetName));
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "BDG-02", "BrowseCardVerifiedShelter",
                "Browse cards display 'By [name]' alongside Verified Rescuer and Verified Shelter tags.",
                bdg2Rescuer);

            // BDG-03: Pet details beside Listed by (including shelter name).
            var details = new PetDetailsPage(fx.MemberSession);
            details.Open(fx.Rescuer1PetId.Value);
            Assert.Contains(fx.Rescuer1.FullName, details.GetListedByText());
            Assert.Contains("Verified Rescuer", details.GetListedByBadgeText());
            var bdg3Rescuer = RetestRecorder.Capture(fx.MemberSession, 2, "BDG-03", "DetailsListedByRescuer");

            details.Open(fx.Shelter1PetId!.Value);
            Assert.Contains(fx.Shelter1.ShelterName!, details.GetListedByText());
            Assert.Contains("Verified Shelter", details.GetListedByBadgeText());
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "BDG-03", "DetailsListedByShelter",
                "Pet Details Listed by displays Rescuer name + Verified Rescuer and Shelter name + Verified Shelter.",
                bdg3Rescuer);

            // BDG-04: Applicant's name on the owner's Applications page shows Verified Adopter.
            nav.Logout();
            login.Login(fx.Rescuer1.Email, fx.Password);
            var reviews = new ApplicationReviewsPage(fx.MemberSession);
            reviews.Open(fx.Rescuer1PetId.Value);
            Assert.Contains("Verified Adopter", reviews.GetApplicantBadgeText(fx.Adopter1.FullName));
            RetestRecorder.RecordPassed(fx.MemberSession, 2, "BDG-04", "OwnerApplicationsVerifiedAdopter",
                $"Owner's Applications page displays applicant '{fx.Adopter1.FullName}' with 'Verified Adopter' badge.");

            // BDG-05: Pending account (Rescuer 3) has no badge anywhere.
            nav.Logout();
            login.Login(fx.Rescuer3.Email, fx.Password);
            Assert.False(nav.HasAnyVerifiedBadgeInHeader(), "BDG-05: Pending account must not show a header badge.");
            var pendingNoBadgeShot = RetestRecorder.Capture(fx.MemberSession, 2, "BDG-05", "PendingNoBadgeHeader");

            // BDG-05: Suspended account (suspend Rescuer 1, verify badge disappears and public profile is hidden, then reinstate).
            var usersAdmin = new AdminUsersPage(fx.AdminSession);
            usersAdmin.SuspendByEmail(fx.Rescuer1.Email, "E2E badge suspension check");

            var publicProfile = new PublicProfilePage(fx.AdminSession);
            fx.AdminSession.GoTo($"/Profile/Details/{fx.Rescuer1UserId}");
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.CssSelector(".profile-meta .verified-tag")));

            fx.AdminSession.GoTo($"/Admin/Users?search={Uri.EscapeDataString(fx.Rescuer1.Email)}");
            fx.AdminSession.Click(By.XPath($"//table//tr[contains(., '{fx.Rescuer1.Email}')]//a"));
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.CssSelector("h1 .verified-tag")));
            RetestRecorder.RecordPassed(fx.AdminSession, 2, "BDG-05", "SuspendedAccountNoBadge",
                "Pending account (Rescuer 3) and suspended account (Rescuer 1) display no Verified badge anywhere.",
                pendingNoBadgeShot);

            usersAdmin.ReinstateByEmail(fx.Rescuer1.Email, "E2E check complete");
            publicProfile.Open(fx.Rescuer1UserId!);
            Assert.Contains("Verified Rescuer", publicProfile.GetVerifiedBadgeText());
        });

    private static int FindQueueIndex(IReadOnlyList<PendingVerificationRow> rows, string email)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            if (string.Equals(rows[i].Email, email, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        throw new InvalidOperationException($"Email '{email}' was not found in verification queue.");
    }

    private static void AssertBadgeInWideAndNarrowHeader(BrowserSession session, NavBarComponent nav, string expectedBadge)
    {
        session.SetWideViewport();
        Assert.Contains(expectedBadge, nav.GetWideBarVerifiedBadge());
        Assert.Contains(expectedBadge, nav.GetAccountMenuVerifiedBadge());

        session.SetNarrowViewport();
        Assert.Null(nav.GetWideBarVerifiedBadge());
        Assert.Contains(expectedBadge, nav.GetAccountMenuVerifiedBadge());

        session.SetWideViewport();
    }
}

using System.Diagnostics;
using System.Text;
using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and reused test accounts for Section 13:
/// Audit log, history and demo data (ALG-01..ALG-04, HIS-01..HIS-02, DEV-01..DEV-03).
/// </summary>
public sealed class AuditHistoryAndDemoWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Adopter1Session { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Adopter1 { get; private set; } = default!;
    public TestAccount Rescuer1 { get; private set; } = default!;
    public TestAccount Rescuer2 { get; private set; } = default!;

    public string PetHistoryName { get; }
    public string PetRemovedAuditName { get; }
    public int PetHistoryId { get; set; }
    public int PetRemovedAuditId { get; set; }
    public int HistoryConvId { get; set; }

    public AuditHistoryAndDemoWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);

        PetHistoryName = $"HistCat {RunId}";
        PetRemovedAuditName = $"AuditRemDog {RunId}";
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
            await RegisterAndConfirmAsync(Rescuer1Session, account);
            pendingApproval.Add(account.Email);
            return account;
        }

        Adopter1 = await ResolveOrCreateAsync("Adopter", "Clara", "Audit", $"e2e.{RunId}.alg.adopter1@test.local");
        Rescuer1 = await ResolveOrCreateAsync("Rescuer", "Mila", "Audit", $"e2e.{RunId}.alg.rescuer1@test.local");
        Rescuer2 = await ResolveOrCreateAsync("Rescuer", "Rico", "Audit", $"e2e.{RunId}.alg.rescuer2@test.local");

        AdminSession.ClearSession();
        new LoginPage(AdminSession).LoginExpectingSuccess(Settings.AdminEmail!, Settings.AdminPassword!);
        if (pendingApproval.Count > 0)
        {
            var queue = new AdminVerificationsPage(AdminSession);
            var review = new AdminReviewPage(AdminSession);
            foreach (var email in pendingApproval)
            {
                queue.OpenReviewForEmail(email);
                review.ApproveDocument("ValidId");
            }
        }
    }

    public async Task RegisterAndConfirmAsync(BrowserSession session, TestAccount account, string? certPath = null)
    {
        session.ClearSession();
        new RegisterPage(session).Register(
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

    public static string FindRepoRoot()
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

        throw new DirectoryNotFoundException("Could not locate repository root containing StrayPetsAdoption.slnx.");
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
public sealed class AuditHistoryAndDemoDataTests(AuditHistoryAndDemoWorkflowFixture fixture)
    : IClassFixture<AuditHistoryAndDemoWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_AuditLog_Filtering_Search_And_AccessControl_ALG01_To_ALG04()
    {
        await fixture.InitializeReusableAccountsAsync();

        // Ensure ValidIdApproved and ShelterApproved exist in ModerationLogs before checking ALG-01.
        if (!await fixture.Helper.HasModerationActionAsync("ShelterApproved"))
        {
            var shelter = new TestAccount("Ana", "AuditShelter", null, $"e2e.{fixture.RunId}.alg.shelter@test.local", "Shelter", $"Audit Shelter {fixture.RunId}");
            await fixture.RegisterAndConfirmAsync(fixture.Rescuer1Session, shelter, fixture.Files.ShelterCertPng);
            var queue = new AdminVerificationsPage(fixture.AdminSession);
            var review = new AdminReviewPage(fixture.AdminSession);
            queue.OpenReviewForEmail(shelter.Email);
            review.ApproveDocument("ValidId");
            review.ApproveDocument("ShelterCertificate");
        }

        // Rescuer1 logs in and creates PetHistory and PetRemovedAudit.
        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        fixture.PetHistoryId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetHistoryName, "Cat", "Puspin", 11, "Female", "Small", "Healthy", "History preservation test pet.", fixture.Files.PetJpg);
        fixture.PetRemovedAuditId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.PetRemovedAuditName, "Dog", "Aspin", 16, "Male", "Medium", "Healthy", "Audit search removed listing.", fixture.Files.Pet2Jpg);

        // Perform real moderation actions: suspend + reinstate Rescuer2, edit, remove (with <b>bold</b> reason) + restore.
        var adminUsers = new AdminUsersPage(fixture.AdminSession);
        adminUsers.SuspendByEmail(fixture.Rescuer2.Email, $"Suspend check {fixture.RunId}");
        adminUsers.ReinstateByEmail(fixture.Rescuer2.Email, $"Reinstate check {fixture.RunId}");

        var adminListings = new AdminListingsPage(fixture.AdminSession);
        adminListings.Inspect(fixture.PetRemovedAuditId);
        adminListings.SaveChanges(newHealthStatus: "Healthy (audited)", reason: $"Edit listing check {fixture.RunId}");

        var boldReason = $"Removed <b>bold</b> audit {fixture.RunId}";
        adminListings.RemoveListing(fixture.PetRemovedAuditId, boldReason);

        // ALG-01: Open Audit log from the menu -> newest first, 25/page, no edit/delete controls.
        var adminNav = new NavBarComponent(fixture.AdminSession);
        adminNav.OpenAccountMenu();
        fixture.AdminSession.ClickAndWaitForReload(By.XPath("//ul[contains(@class,'account-menu')]//a[normalize-space()='Audit log']"));
        fixture.AdminSession.WaitVisible(By.XPath("//h1[normalize-space()='Audit log']"));

        var audit = new AdminAuditLogsPage(fixture.AdminSession);
        Assert.False(audit.HasEditOrDeleteControls());

        var rows = audit.GetRows();
        Assert.NotEmpty(rows);
        Assert.InRange(rows.Count, 1, 25);
        Assert.Equal("ListingRemoved", rows[0].Action);
        Assert.Contains(fixture.PetRemovedAuditName, rows[0].Listing);
        Assert.Contains(boldReason, rows[0].Reason);
        Assert.Equal(fixture.Settings.AdminEmail, rows[0].AdminEmail, ignoreCase: true);
        var alg01Page1Shot = RetestRecorder.Capture(fixture.AdminSession, 14, "ALG-01", "AuditLogNewestFirst");

        if (audit.GetTotalEntriesCount() > 25)
        {
            Assert.Equal(25, rows.Count);
            Assert.True(audit.HasNextLink());
            audit.ClickNext();
            Assert.Contains("Page 2 of", audit.GetPageIndicatorText());
            Assert.True(audit.HasPreviousLink());
            audit.ClickPrevious();
            Assert.Contains("Page 1 of", audit.GetPageIndicatorText());
        }
        RetestRecorder.Record(14, "ALG-01", RetestRecorder.GetExpected("ALG-01"),
            $"Audit log lists moderation actions newest first ({rows.Count} on page 1, newest='{rows[0].Action}' on '{rows[0].Listing}') with no edit/delete controls.",
            "PASSED", alg01Page1Shot);

        // ALG-02: Filter by ListingRemoved, check dropdown retains selection and paging keeps filter; Clear resets.
        audit.FilterBy(action: "ListingRemoved");
        Assert.Equal("ListingRemoved", audit.GetSelectedActionValue());
        var filteredRows = audit.GetRows();
        Assert.NotEmpty(filteredRows);
        Assert.All(filteredRows, r => Assert.Equal("ListingRemoved", r.Action));
        var alg02FilteredShot = RetestRecorder.Capture(fixture.AdminSession, 14, "ALG-02", "FilteredListingRemoved");

        if (audit.HasNextLink())
        {
            audit.ClickNext();
            Assert.Equal("ListingRemoved", audit.GetSelectedActionValue());
            Assert.All(audit.GetRows(), r => Assert.Equal("ListingRemoved", r.Action));
            audit.ClickPrevious();
        }

        audit.ClickClear();
        Assert.Equal(string.Empty, audit.GetSelectedActionValue());
        Assert.Contains(audit.GetRows(), r => r.Action != "ListingRemoved");
        RetestRecorder.RecordPassed(fixture.AdminSession, 14, "ALG-02", "ClearedFilter",
            "Filtering by ListingRemoved retained dropdown selection and listed only ListingRemoved rows; Clear restored all actions.",
            alg02FilteredShot);

        // ALG-03: Search by reason fragment (including <b>bold</b> plain text), member email, admin email, and removed pet name.
        audit.FilterBy(search: $"<b>bold</b> audit {fixture.RunId}");
        var reasonRows = audit.GetRows();
        Assert.NotEmpty(reasonRows);
        Assert.Contains(boldReason, reasonRows[0].Reason);
        Assert.Empty(reasonRows[0].ReasonCell.FindElements(By.TagName("b")));
        var alg03BoldShot = RetestRecorder.Capture(fixture.AdminSession, 14, "ALG-03", "SearchPlainTextBoldReason");

        audit.ClickClear();
        audit.FilterBy(search: fixture.Rescuer2.Email);
        var memberRows = audit.GetRows();
        Assert.Contains(memberRows, r => string.Equals(r.Member, fixture.Rescuer2.Email, StringComparison.OrdinalIgnoreCase) && r.Action == "UserReinstated");

        audit.ClickClear();
        audit.FilterBy(search: fixture.Settings.AdminEmail);
        Assert.NotEmpty(audit.GetRows());

        audit.ClickClear();
        audit.FilterBy(search: fixture.PetRemovedAuditName);
        var removedPetRows = audit.GetRows();
        Assert.Contains(removedPetRows, r => r.Listing.Contains(fixture.PetRemovedAuditName, StringComparison.Ordinal) && r.Action == "ListingRemoved");
        RetestRecorder.RecordPassed(fixture.AdminSession, 14, "ALG-03", "SearchRemovedPetName",
            "Search matched reason fragment (showing '<b>bold</b>' as plain text), member email, admin email, and removed listing by name.",
            alg03BoldShot);

        // ALG-04: Adopter 1 opens /Admin/AuditLogs -> Access denied.
        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        fixture.Adopter1Session.GoTo("/Admin/AuditLogs");
        fixture.Adopter1Session.WaitUntil(d => d.Url.Contains("/access-denied", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Access denied", fixture.Adopter1Session.WaitVisible(By.CssSelector("h1")).Text.Trim());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 14, "ALG-04", "AdopterAccessDenied",
            "Adopter 1 opening /Admin/AuditLogs received 'Access denied'.");
    }

    [Fact, TestPriority(2)]
    public void Step02_HistoryPreservation_OnAdminRemoval_And_OwnerArchive_HIS01_HIS02()
    {
        // Approve Adopter1 for PetHistory and post a chat message.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(fixture.PetHistoryId, "Approved adoption for HIS-01/HIS-02.");
        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.PetHistoryId);
        reviews.ApproveForApplicant(fixture.Adopter1.FullName);

        var a1Chat = new AdopterApplicationsPage(fixture.Adopter1Session).ClickOpenChatForPet(fixture.PetHistoryName);
        fixture.HistoryConvId = a1Chat.GetConversationId();
        var historyMsg = $"Preserved history message {fixture.RunId}";
        a1Chat.SendTextWithButton(historyMsg);

        void AssertHistoryPreservedWhileHiddenFromPublic(string scenarioLabel)
        {
            using (var guest = new BrowserSession(fixture.Settings))
            {
                var browse = new BrowsePetsPage(guest);
                browse.Search(fixture.PetHistoryName);
                Assert.Null(browse.FindCardByPetName(fixture.PetHistoryName));

                guest.GoTo($"/Pets/Details/{fixture.PetHistoryId}");
                Assert.Equal("Page not found", guest.WaitVisible(By.CssSelector("h1")).Text.Trim());
            }

            var a1Apps = new AdopterApplicationsPage(fixture.Adopter1Session);
            a1Apps.Open();
            Assert.NotEmpty(a1Apps.GetRowsForPet(fixture.PetHistoryName));
            var openHref = a1Apps.GetOpenChatHrefForPet(fixture.PetHistoryName);
            Assert.NotNull(openHref);

            var inbox = new ChatInboxPage(fixture.Adopter1Session);
            inbox.Open();
            Assert.Contains(inbox.GetItems(), row => row.Text.Contains(fixture.PetHistoryName, StringComparison.Ordinal));

            a1Chat.Open(fixture.HistoryConvId);
            Assert.Contains(historyMsg, a1Chat.GetMessagesText());

            var r1Chat = new ChatConversationPage(fixture.Rescuer1Session);
            r1Chat.Open(fixture.HistoryConvId);
            Assert.Contains(historyMsg, r1Chat.GetMessagesText());

            var r1Reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
            r1Reviews.Open(fixture.PetHistoryId);
            Assert.NotNull(r1Reviews.GetOpenChatHrefForApplicant(fixture.Adopter1.FullName));
        }

        // HIS-01: Remove PetHistory as Admin -> hidden publicly, history & chat preserved.
        var adminListings = new AdminListingsPage(fixture.AdminSession);
        adminListings.RemoveListing(fixture.PetHistoryId, "Removed for HIS-01 history check.");
        AssertHistoryPreservedWhileHiddenFromPublic("HIS-01");
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 14, "HIS-01", "AdminRemovedHistoryAndChatPreserved",
            "After Admin removed listing, Browse/Details returned 'Page not found', while Adopter 1 My applications + Open chat, Messages, and Rescuer 1 Applications + chat stayed accessible.");

        // HIS-02: Restore PetHistory as Admin, then Rescuer1 chooses Delete -> archived -> still hidden publicly, history & chat preserved.
        adminListings.RestoreListing(fixture.PetHistoryId, "Restored before HIS-02 archive check.");
        fixture.Rescuer1Session.GoTo($"/MyPets/Delete/{fixture.PetHistoryId}");
        fixture.Rescuer1Session.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Delete']"));
        Assert.Contains("Listing archived to preserve its history.", fixture.Rescuer1Session.GetStatusMessage());
        Assert.Contains("Archived", new MyPetsPage(fixture.Rescuer1Session).GetRowText(fixture.PetHistoryName));

        AssertHistoryPreservedWhileHiddenFromPublic("HIS-02");
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 14, "HIS-02", "OwnerArchivedHistoryAndChatPreserved",
            "After Rescuer 1 deleted listing with applications (archived instead), public access returned 'Page not found', while applications and chat remained reachable for both members.");
    }

    [Fact, TestPriority(3)]
    public async Task Step03_DemoData_DevelopmentSeed_Idempotency_And_QaProfile_DEV01_To_DEV03()
    {
        var repoRoot = AuditHistoryAndDemoWorkflowFixture.FindRepoRoot();
        var devDbName = $"StrayPetsAdoption_E2E_Dev_{fixture.RunId}";
        var qaDbName = $"StrayPetsAdoption_E2E_Qa_{fixture.RunId}";
        var devConnStr = fixture.Helper.BuildThrowawayConnectionString(devDbName);
        var qaConnStr = fixture.Helper.BuildThrowawayConnectionString(qaDbName);
        var devStorage = Path.Combine(Path.GetTempPath(), $"spap-e2e-devstore-{fixture.RunId}");
        var qaStorage = Path.Combine(Path.GetTempPath(), $"spap-e2e-qastore-{fixture.RunId}");
        Directory.CreateDirectory(devStorage);
        Directory.CreateDirectory(qaStorage);

        async Task<StartedAppHandle> StartTempWebAsync(string launchProfile, string url, string connStr, string storageRoot)
        {
            var psi = new ProcessStartInfo("dotnet", $"run --project src/StrayPetsAdoption.Web --no-build --launch-profile {launchProfile} -- --urls {url}")
            {
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.Environment["ConnectionStrings__DefaultConnection"] = connStr;
            psi.Environment["Storage__Root"] = storageRoot;
            psi.Environment["Site__BaseUrl"] = url;
            psi.Environment["Smtp__Host"] = string.Empty;

            var logs = new StringBuilder();
            var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (logs) logs.AppendLine(e.Data); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (logs) logs.AppendLine(e.Data); };
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
            while (DateTime.UtcNow < deadline)
            {
                if (proc.HasExited)
                {
                    string captured;
                    lock (logs) captured = logs.ToString();
                    throw new InvalidOperationException($"Temporary StrayPetsAdoption.Web ({launchProfile}) exited early with {proc.ExitCode}:\n{captured}");
                }

                try
                {
                    var resp = await http.GetAsync(url);
                    if (resp.IsSuccessStatusCode)
                    {
                        await Task.Delay(500);
                        return new StartedAppHandle(proc, logs);
                    }
                }
                catch
                {
                    // startup still warming up
                }

                await Task.Delay(500);
            }

            throw new TimeoutException($"Timed out waiting for temporary web server {url} ({launchProfile}).");
        }

        try
        {
            var devUrl = "http://localhost:5199";
            var devSettings = LoadSettingsForBaseUrl(devUrl);

            // DEV-01: Fresh throw-away DB with --launch-profile http -> 3 demo accounts + 5 Puspin cats + no emails sent.
            string firstStartLogs;
            using (var devApp = await StartTempWebAsync("http", devUrl, devConnStr, devStorage))
            {
                firstStartLogs = devApp.ReadLogs();
                Assert.Contains("Demo data added:", firstStartLogs);
                Assert.DoesNotContain("EMAIL NOT SENT", firstStartLogs);

                using var browser = new BrowserSession(devSettings);
                browser.GoTo("/Pets");
                browser.WaitVisible(By.Id("browse-title"));
                var cards = browser.Driver.FindElements(By.CssSelector("article.pet-card"));
                Assert.Equal(5, cards.Count);

                foreach (var expectedName in new[] { "Mingming", "Kahel", "Tisoy", "Muning", "Itim" })
                {
                    var card = cards.Single(c => c.Text.Contains(expectedName, StringComparison.Ordinal));
                    var img = card.FindElement(By.TagName("img"));
                    Assert.True(((IJavaScriptExecutor)browser.Driver).ExecuteScript("return arguments[0].complete && arguments[0].naturalWidth > 0;", img) is true);
                }

                var tisoyCard = cards.Single(c => c.Text.Contains("Tisoy", StringComparison.Ordinal));
                var kahelCard = cards.Single(c => c.Text.Contains("Kahel", StringComparison.Ordinal));
                var mingmingCard = cards.Single(c => c.Text.Contains("Mingming", StringComparison.Ordinal));
                var muningCard = cards.Single(c => c.Text.Contains("Muning", StringComparison.Ordinal));
                var itimCard = cards.Single(c => c.Text.Contains("Itim", StringComparison.Ordinal));

                Assert.Contains("Dasmariñas", mingmingCard.Text);
                Assert.Contains("Available", mingmingCard.Text);
                Assert.Contains("Dasmariñas", kahelCard.Text);
                Assert.Contains("Needs foster", kahelCard.Text);
                Assert.Contains("Dasmariñas", tisoyCard.Text);
                Assert.Contains("Pending", tisoyCard.Text);
                Assert.Contains("Quezon City", muningCard.Text);
                Assert.Contains("Available", muningCard.Text);
                Assert.Contains("Quezon City", itimCard.Text);
                Assert.Contains("Available", itimCard.Text);

                var nav = new NavBarComponent(browser);
                new LoginPage(browser).LoginExpectingSuccess("adopter@test.local", "DevPass123!");
                Assert.Contains("Maria", nav.GetAccountButtonLabel());
                var adopterApps = new AdopterApplicationsPage(browser);
                adopterApps.Open();
                Assert.NotEmpty(adopterApps.GetRowsForPet("Tisoy"));
                nav.Logout();

                new LoginPage(browser).LoginExpectingSuccess("rescuer@test.local", "DevPass123!");
                Assert.Equal("Verified Rescuer", nav.GetWideBarVerifiedBadge());
                nav.Logout();

                new LoginPage(browser).LoginExpectingSuccess("shelter@test.local", "DevPass123!");
                Assert.Equal("Verified Shelter", nav.GetWideBarVerifiedBadge());
                nav.OpenMyProfile();
                Assert.Contains("Pasig Paws Rescue Shelter", browser.WaitVisible(By.Id("profile-name")).Text);

                browser.GoTo("/Pets");
                browser.WaitVisible(By.Id("browse-title"));
                RetestRecorder.RecordPassed(browser, 14, "DEV-01", "DevProfileFiveDemoPuspins",
                    "New throw-away DB with --launch-profile http seeded 3 verified demo accounts, 5 Puspin cats (3 Dasmariñas [Available, Needs foster, Pending], 2 Quezon City [Available]), and sent 0 emails.");
            }

            // DEV-02: Stop and start again on the same DB -> nothing added a second time; also start against normal DB -> no demo data added.
            using (var devRestart = await StartTempWebAsync("http", devUrl, devConnStr, devStorage))
            {
                var restartLogs = devRestart.ReadLogs();
                Assert.DoesNotContain("Demo data added:", restartLogs);
                Assert.Equal(4, await fixture.Helper.CountUsersInDatabaseAsync(devConnStr)); // 1 admin + 3 demo

                using var browser = new BrowserSession(devSettings);
                browser.GoTo("/Pets");
                Assert.Equal(5, browser.Driver.FindElements(By.CssSelector("article.pet-card")).Count);
                var dev02DemoRestartShot = RetestRecorder.Capture(browser, 14, "DEV-02", "DemoDbRestartIdempotent");

                // Also test starting http profile on the normal database (which already contains non-admin accounts).
                var normalDbCountBefore = await fixture.Helper.CountUsersInDatabaseAsync(fixture.Settings.ConnectionString!);
                var normalUrl = "http://localhost:5197";
                var normalSettings = LoadSettingsForBaseUrl(normalUrl);
                using var normalStart = await StartTempWebAsync("http", normalUrl, fixture.Settings.ConnectionString!, fixture.Settings.StorageRoot!);
                var normalLogs = normalStart.ReadLogs();
                var normalDbCountAfter = await fixture.Helper.CountUsersInDatabaseAsync(fixture.Settings.ConnectionString!);
                Assert.DoesNotContain("Demo data added:", normalLogs);
                Assert.Equal(normalDbCountBefore, normalDbCountAfter);

                using var normalBrowser = new BrowserSession(normalSettings);
                normalBrowser.GoTo("/Pets");
                normalBrowser.WaitVisible(By.Id("browse-title"));
                RetestRecorder.RecordPassed(normalBrowser, 14, "DEV-02", "NormalDbNoDemoDataAdded",
                    $"Restarting demo DB kept exact 4 users / 5 pets; starting http profile on normal DB (with {normalDbCountBefore} users) logged no demo seed and kept user count at {normalDbCountAfter}.",
                    dev02DemoRestartShot);
            }

            // DEV-03: New empty database with --launch-profile qa -> 0 listings, only Admin user exists (no demo data).
            var qaUrl = "http://localhost:5198";
            var qaSettings = LoadSettingsForBaseUrl(qaUrl);
            using (var qaApp = await StartTempWebAsync("qa", qaUrl, qaConnStr, qaStorage))
            {
                Assert.Equal(1, await fixture.Helper.CountUsersInDatabaseAsync(qaConnStr)); // Admin only

                using var browser = new BrowserSession(qaSettings);
                browser.GoTo("/Pets");
                browser.WaitVisible(By.Id("browse-title"));
                Assert.Empty(browser.Driver.FindElements(By.CssSelector("article.pet-card")));
                var qaBrowseShot = RetestRecorder.Capture(browser, 14, "DEV-03", "QaProfileZeroListings");

                var login = new LoginPage(browser);
                login.Open();
                browser.Type(By.Id("Email"), "adopter@test.local");
                browser.Type(By.Id("Password"), "DevPass123!");
                browser.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
                Assert.Contains("Account does not exist", browser.WaitVisible(By.Id("accountNotFound")).Text);
                RetestRecorder.RecordPassed(browser, 14, "DEV-03", "QaProfileDemoAccountNotFound",
                    "New empty DB with --launch-profile qa had 1 user (Admin only), 0 pet listings, and adopter@test.local showed 'Account does not exist'.",
                    qaBrowseShot);
            }
        }
        finally
        {
            await fixture.Helper.DropDatabaseIfExistsAsync(devDbName);
            await fixture.Helper.DropDatabaseIfExistsAsync(qaDbName);
            try { if (Directory.Exists(devStorage)) Directory.Delete(devStorage, recursive: true); } catch { }
            try { if (Directory.Exists(qaStorage)) Directory.Delete(qaStorage, recursive: true); } catch { }
        }
    }

    private sealed class StartedAppHandle(Process process, StringBuilder logs) : IDisposable
    {
        public string ReadLogs()
        {
            lock (logs)
            {
                return logs.ToString();
            }
        }

        public void Dispose()
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
            }
            catch
            {
                // best effort
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    private static E2ESettings LoadSettingsForBaseUrl(string baseUrl)
    {
        var prev = Environment.GetEnvironmentVariable("E2E_BASE_URL");
        try
        {
            Environment.SetEnvironmentVariable("E2E_BASE_URL", baseUrl);
            return E2ESettings.Load();
        }
        finally
        {
            Environment.SetEnvironmentVariable("E2E_BASE_URL", prev);
        }
    }
}

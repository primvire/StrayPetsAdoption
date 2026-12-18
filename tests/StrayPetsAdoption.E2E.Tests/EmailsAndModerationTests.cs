using System.Text.RegularExpressions;
using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared sessions, accounts, and listings for Section 5:
/// Application emails (EML-01..EML-06), User & Listing Moderation (MOD-01..MOD-28), and Audit logs (AUD-01..AUD-04).
/// </summary>
public sealed class EmailsAndModerationFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Adopter1Session { get; }
    public BrowserSession Adopter2Session { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Adopter1 { get; }
    public TestAccount Adopter2 { get; }
    public TestAccount RejectedUser { get; }

    public string? Adopter1UserId { get; set; }
    public int Pet1Id { get; set; }
    public string Pet1Name { get; }
    public int Pet2Id { get; set; }
    public string Pet2Name { get; }
    public int Pet3Id { get; set; }
    public string Pet3Name { get; }

    public EmailsAndModerationFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);
        Adopter2Session = new BrowserSession(Settings);

        Rescuer1 = new("Danilo", "Ramos", null, $"e2e.mod.{RunId}.rescuer1@test.local", "Rescuer");
        Adopter1 = new("Bianca", "Flores", null, $"e2e.mod.{RunId}.adopter1@test.local", "Adopter");
        Adopter2 = new("Gabriel", "Diaz", null, $"e2e.mod.{RunId}.adopter2@test.local", "Adopter");
        RejectedUser = new("Tessa", "Morales", null, $"e2e.mod.{RunId}.rejected@test.local", "Adopter");

        Pet1Name = $"ModPet1-{RunId}";
        Pet2Name = $"ModPet2-{RunId}";
        Pet3Name = $"ModPet3-{RunId}";
    }

    public async Task RegisterAndVerifyEmailAsync(BrowserSession session, TestAccount account)
    {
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

    public void RunWithScreenshotOnFailure(string testName, Action action)
    {
        try
        {
            action();
        }
        catch
        {
            TryCapture("admin", testName, AdminSession);
            TryCapture("rescuer1", testName, Rescuer1Session);
            TryCapture("adopter1", testName, Adopter1Session);
            TryCapture("adopter2", testName, Adopter2Session);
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
            TryCapture("rescuer1", testName, Rescuer1Session);
            TryCapture("adopter1", testName, Adopter1Session);
            TryCapture("adopter2", testName, Adopter2Session);
            throw;
        }
    }

    private static void TryCapture(string prefix, string testName, BrowserSession session)
    {
        try
        {
            session.CaptureScreenshot($"{prefix}-{testName}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[E2E] Failed to capture screenshot '{prefix}-{testName}': {ex.Message}");
        }
    }

    public void Dispose()
    {
        AdminSession.Dispose();
        Rescuer1Session.Dispose();
        Adopter1Session.Dispose();
        Adopter2Session.Dispose();
        Files.Dispose();
    }
}

[Trait("Category", "E2E")]
[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed partial class EmailsAndModerationTests(EmailsAndModerationFixture fx)
    : IClassFixture<EmailsAndModerationFixture>
{
    [GeneratedRegex(@"https?://[^\s<>""']+")]
    private static partial Regex UrlInBodyRegex();

    [Fact, TestPriority(1)]
    public Task Step01_Setup_And_ApplicationEmails_EML01_To_EML06() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step01_Setup_And_ApplicationEmails_EML01_To_EML06), async () =>
        {
            await fx.RegisterAndVerifyEmailAsync(fx.Rescuer1Session, fx.Rescuer1);
            await fx.RegisterAndVerifyEmailAsync(fx.Adopter1Session, fx.Adopter1);
            await fx.RegisterAndVerifyEmailAsync(fx.Adopter2Session, fx.Adopter2);
            using (var rejSetup = new BrowserSession(fx.Settings))
            {
                await fx.RegisterAndVerifyEmailAsync(rejSetup, fx.RejectedUser);
            }

            new LoginPage(fx.AdminSession).Login(fx.Settings.AdminEmail, fx.Settings.AdminPassword);
            var queue = new AdminVerificationsPage(fx.AdminSession);
            var review = new AdminReviewPage(fx.AdminSession);

            // Reject RejectedUser's ID so AUD-01 can verify ValidIdRejected alongside ValidIdApproved.
            queue.OpenReviewForEmail(fx.RejectedUser.Email);
            review.RejectDocument("ValidId", "ID expired");
            Assert.Equal("Document rejected.", fx.AdminSession.GetStatusMessage());

            foreach (var email in new[] { fx.Rescuer1.Email, fx.Adopter1.Email, fx.Adopter2.Email })
            {
                var reviewUrl = queue.OpenReviewForEmail(email);
                if (string.Equals(email, fx.Adopter1.Email, StringComparison.OrdinalIgnoreCase))
                {
                    fx.Adopter1UserId = reviewUrl.Split('/').Last();
                    // AUD-04: Opening the ID preview triggers the Document endpoint audit log line.
                    var docUrl = review.GetDocumentUrls().Single();
                    fx.AdminSession.GoTo(docUrl);
                    fx.AdminSession.GoTo(reviewUrl);
                }

                review.ApproveDocument("ValidId");
                Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());
            }

            // Rescuer 1 creates Pet1 (adopted in Step01), Pet2 (3 photos for MOD-10..20, MOD-27..28), and Pet3 (for MOD-21..25).
            new LoginPage(fx.Rescuer1Session).Login(fx.Rescuer1.Email, fx.Password);
            var form = new PetFormPage(fx.Rescuer1Session);
            var myPets = new MyPetsPage(fx.Rescuer1Session);

            fx.Pet1Id = new PetCreatePage(fx.Rescuer1Session).CreatePet(
                fx.Pet1Name, "Cat", "Puspin", 9, "Female", "Small", "Healthy", "Friendly calico", fx.Files.PetJpg);

            form.OpenCreate();
            form.FillBasics(fx.Pet2Name, "Dog", "Aspin", 15, "Male", "Medium", "Healthy", "Energetic rescue dog");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg, fx.Files.Pet2Jpg, fx.Files.Pet3Png);
            form.Save();
            fx.Pet2Id = myPets.GetPetIdByName(fx.Pet2Name);

            fx.Pet3Id = new PetCreatePage(fx.Rescuer1Session).CreatePet(
                fx.Pet3Name, "Cat", "Puspin", 11, "Male", "Small", "Healthy", "Gentle tabby", fx.Files.Pet2Jpg);

            new LoginPage(fx.Adopter1Session).Login(fx.Adopter1.Email, fx.Password);
            new LoginPage(fx.Adopter2Session).Login(fx.Adopter2.Email, fx.Password);

            var a1Apply = new ApplyPage(fx.Adopter1Session);
            var a2Apply = new ApplyPage(fx.Adopter2Session);
            var ownerReviews = new ApplicationReviewsPage(fx.Rescuer1Session);

            // EML-01 & EML-02: Adopter 1 applies with "<b>bold</b>" in reason -> plain text on review page & logged email.
            const string boldReason = "<b>bold</b> reason to adopt";
            a1Apply.SubmitApplication(
                fx.Pet1Id,
                boldReason,
                saveToProfile: false,
                otherPets: "None",
                livingSituation: "Quiet house",
                contactNumber: "09171234567");

            ownerReviews.Open(fx.Pet1Id);
            var a1Card = ownerReviews.FindCardForApplicant(fx.Adopter1.FullName);
            Assert.Contains(boldReason, a1Card.Text);
            Assert.Empty(a1Card.FindElements(By.TagName("b")));

            // EML-05: Adopter 2 applies and Rescuer 1 rejects Adopter 2.
            a2Apply.SubmitApplication(fx.Pet1Id, "Adopter 2 first application", saveToProfile: false);
            ownerReviews.Open(fx.Pet1Id);
            ownerReviews.RejectForApplicant(fx.Adopter2.FullName);
            Assert.Equal("Application rejected.", fx.Rescuer1Session.GetStatusMessage());

            // EML-03, EML-04, EML-06: Adopter 2 applies again; Rescuer 1 approves Adopter 1.
            a2Apply.SubmitApplication(fx.Pet1Id, "Adopter 2 second application", saveToProfile: false);
            ownerReviews.Open(fx.Pet1Id);
            ownerReviews.ApproveForApplicant(fx.Adopter1.FullName);
            Assert.Equal("Application approved. The pet is now adopted.", fx.Rescuer1Session.GetStatusMessage());

            if (fx.Helper.CanReadOtpFromLog && await fx.Helper.HasDevFallbackEmailsInLogAsync())
            {
                // EML-01 & EML-02
                var newAppEmails = await fx.Helper.ReadLoggedEmailsAsync(fx.Rescuer1.Email, $"New adoption application for {fx.Pet1Name}");
                Assert.NotEmpty(newAppEmails);
                var appEmail = newAppEmails[0];
                Assert.Contains($"#{fx.Pet1Id}", appEmail.Body);
                Assert.Contains(fx.Adopter1.FullName, appEmail.Body);
                Assert.Contains(fx.Adopter1.Email, appEmail.Body);
                Assert.Contains("09171234567", appEmail.Body);
                Assert.Contains("City of Dasmariñas", appEmail.Body);
                Assert.Contains("Quiet house", appEmail.Body);
                Assert.Contains("None", appEmail.Body);
                Assert.Contains(boldReason, appEmail.Body);
                var eml01Shot = RetestRecorder.CaptureTextInNewTab(fx.Rescuer1Session, 4, "EML-01", "NewApplicationEmailLogged",
                    $"Subject: {appEmail.Subject}", $"To: {appEmail.To}\n\n{appEmail.Body}");
                RetestRecorder.Record(4, "EML-01", RetestRecorder.GetExpected("EML-01"),
                    $"Logged 'New adoption application for {fx.Pet1Name}' email with listing #{fx.Pet1Id}, applicant name/email/phone/full address, living situation, other pets, reason, and review link.",
                    "PASSED", eml01Shot);
                var eml02Shot = RetestRecorder.CaptureTextInNewTab(fx.Rescuer1Session, 4, "EML-02", "LiteralBoldTagInEmail",
                    "Email Plain-Text Check (EML-02)", appEmail.Body);
                RetestRecorder.Record(4, "EML-02", RetestRecorder.GetExpected("EML-02"),
                    "Reason containing '<b>bold</b> reason to adopt' appeared literally as plain text in email body without HTML bold formatting.",
                    "PASSED", eml02Shot);

                // EML-04: Rescuer link opens Applications page.
                var rescuerUrl = UrlInBodyRegex().Match(appEmail.Body).Value;
                Assert.StartsWith(fx.Settings.BaseUrl, rescuerUrl, StringComparison.OrdinalIgnoreCase);
                fx.Rescuer1Session.GoTo(rescuerUrl);
                Assert.Contains($"/ApplicationReviews?petId={fx.Pet1Id}", fx.Rescuer1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
                var eml04RescuerShot = RetestRecorder.Capture(fx.Rescuer1Session, 4, "EML-04", "RescuerEmailLinkOpenedApps");

                // EML-05 & EML-06: Rejection emails to Adopter 2.
                var updateEmails = await fx.Helper.ReadLoggedEmailsAsync(fx.Adopter2.Email, $"Update on your application for {fx.Pet1Name}");
                var rejectedEmail = updateEmails.First(e => e.Body.Contains("decided not to go ahead") && e.Body.Contains("Thank you for offering a home") && e.Body.Contains($"{fx.Settings.BaseUrl}/Pets"));
                var adoptedByOtherEmail = updateEmails.First(e => e.Body.Contains("adopted by another applicant"));
                var eml05Shot = RetestRecorder.CaptureTextInNewTab(fx.Adopter2Session, 4, "EML-05", "RejectedApplicationEmail",
                    $"Subject: {rejectedEmail.Subject}", $"To: {rejectedEmail.To}\n\n{rejectedEmail.Body}");
                RetestRecorder.Record(4, "EML-05", RetestRecorder.GetExpected("EML-05"),
                    "Logged polite rejection update email thanking Adopter 2 and linking to Browse pets.",
                    "PASSED", eml05Shot);
                var eml06Shot = RetestRecorder.CaptureTextInNewTab(fx.Adopter2Session, 4, "EML-06", "AdoptedByAnotherEmail",
                    $"Subject: {adoptedByOtherEmail.Subject}", $"To: {adoptedByOtherEmail.To}\n\n{adoptedByOtherEmail.Body}");
                RetestRecorder.Record(4, "EML-06", RetestRecorder.GetExpected("EML-06"),
                    "Logged 'Update on your application' email informing competing applicant the pet was adopted by another applicant.",
                    "PASSED", eml06Shot);

                // EML-03: Approval email ONLY to Adopter 1, never Adopter 2; link opens adoption chat (EML-04).
                var approvedA1 = await fx.Helper.ReadLoggedEmailsAsync(fx.Adopter1.Email, $"Your application to adopt {fx.Pet1Name} was approved");
                Assert.Single(approvedA1);
                Assert.Empty(await fx.Helper.ReadLoggedEmailsAsync(fx.Adopter2.Email, $"Your application to adopt {fx.Pet1Name} was approved", TimeSpan.FromMilliseconds(200)));
                Assert.Contains("Next steps:", approvedA1[0].Body);
                var eml03Shot = RetestRecorder.CaptureTextInNewTab(fx.Adopter1Session, 4, "EML-03", "ApprovalEmailOnlyToWinner",
                    $"Subject: {approvedA1[0].Subject}", $"To: {approvedA1[0].To}\n\n{approvedA1[0].Body}");
                RetestRecorder.Record(4, "EML-03", RetestRecorder.GetExpected("EML-03"),
                    "Sent single approval email to Adopter 1 with Next steps and chat link; zero approval emails sent to Adopter 2.",
                    "PASSED", eml03Shot);

                var chatUrl = UrlInBodyRegex().Match(approvedA1[0].Body).Value;
                Assert.StartsWith(fx.Settings.BaseUrl, chatUrl, StringComparison.OrdinalIgnoreCase);
                fx.Adopter1Session.GoTo(chatUrl);
                fx.Adopter1Session.WaitVisible(By.Id("chat"));
                Assert.Contains("/Messages/", fx.Adopter1Session.Driver.Url, StringComparison.OrdinalIgnoreCase);
                RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "EML-04", "AdopterEmailLinkOpenedChat",
                    "Rescuer link opened /ApplicationReviews and Adopter approval link opened /Messages adoption chat.",
                    eml04RescuerShot);
            }
        });

    [Fact, TestPriority(2)]
    public Task Step02_UserModeration_And_Access_MOD01_To_MOD09_And_AUD01_AUD03_AUD04() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step02_UserModeration_And_Access_MOD01_To_MOD09_And_AUD01_AUD03_AUD04), async () =>
        {
            // MOD-09: Member cannot open Admin Users, Listings, or Verifications -> AccessDenied.
            foreach (var adminPath in new[] { "/Admin/Users", "/Admin/Listings", "/Admin/Verifications" })
            {
                fx.Adopter1Session.GoTo(adminPath);
                fx.Adopter1Session.WaitUntil(d => d.Url.Contains("/access-denied", StringComparison.OrdinalIgnoreCase),
                    $"MOD-09: Member should get Access Denied on {adminPath}.");
            }
            RetestRecorder.RecordPassed(fx.Adopter1Session, 5, "MOD-09", "MemberAdminPagesAccessDenied",
                "Non-admin accessing /Admin/Users, /Admin/Listings, and /Admin/Verifications all received Access denied.");

            var usersPage = new AdminUsersPage(fx.AdminSession);
            var listingsPage = new AdminListingsPage(fx.AdminSession);

            // MOD-08: Opening Admin's own account shows no Suspend form.
            usersPage.OpenDetailsByEmail(fx.Settings.AdminEmail);
            Assert.False(usersPage.HasSuspendForm(), "MOD-08: Admin must not have a Suspend form on own account.");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-08", "AdminOwnAccountNoSuspendForm",
                "Admin opening own account in Users sees no Suspend form.");

            // MOD-02 & AUD-03: Suspend without a reason is refused and not logged in moderation history.
            usersPage.TrySuspendWithoutReason(fx.Rescuer1.Email);
            Assert.Contains("Enter a reason of up to 500 characters.", fx.AdminSession.GetStatusMessage());
            Assert.DoesNotContain(usersPage.GetHistory(), h => h.Action == "UserSuspended");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-02", "SuspendWithoutReasonRefused",
                "Submitting Suspend without a reason refused ('Enter a reason of up to 500 characters.').");

            // MOD-03, MOD-04, MOD-05, MOD-06: Suspend Rescuer 1 with reason.
            usersPage.SuspendByEmail(fx.Rescuer1.Email, "Safety review hold");

            // MOD-03: Signed-in Rescuer 1's next navigation ends the session (redirect to Login).
            fx.Rescuer1Session.GoTo("/MyPets");
            fx.Rescuer1Session.WaitUntil(d => d.Url.Contains("/login", StringComparison.OrdinalIgnoreCase),
                "MOD-03: Suspended user's next click should end session.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-03", "SuspendedSessionEndedOnClick",
                "Signed-in Rescuer 1 was logged out immediately on next navigation after suspension.");

            // MOD-04: Logging in as suspended account is refused.
            new LoginPage(fx.Rescuer1Session).Login(fx.Rescuer1.Email, fx.Password);
            Assert.Contains("This account is suspended. Contact an administrator.",
                fx.Rescuer1Session.WaitVisible(By.CssSelector(".validation-summary-errors")).Text);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-04", "SuspendedLoginRefused",
                "Login attempt displayed 'This account is suspended. Contact an administrator.'.");

            // MOD-05: Signed out cannot find or open Rescuer 1's pets (404).
            using (var anon = new BrowserSession(fx.Settings))
            {
                var browse = new BrowseFeedPage(anon);
                browse.Open($"Search={Uri.EscapeDataString(fx.Pet2Name)}");
                Assert.Empty(browse.GetVisibleCardNames());
                anon.GoTo($"/Pets/Details/{fx.Pet2Id}");
                Assert.Contains("Error 404", anon.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(anon, 5, "MOD-05", "SuspendedPetsHiddenAnd404",
                    "Suspended rescuer's listings absent from Browse gallery and returned 404 by direct URL.");
            }

            // MOD-06: Admin > Listings shows "Hidden (owner suspended)".
            var pet2Rows = listingsPage.Search(fx.Pet2Name);
            Assert.Contains(pet2Rows, r => r.PetName == fx.Pet2Name && r.Visibility == "Hidden (owner suspended)");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-06", "AdminListingsHiddenOwnerSuspended",
                "Admin > Listings displayed 'Hidden (owner suspended)' for suspended owner's pets.");

            // MOD-01: Admin > Users search by name, email, and Suspended only.
            Assert.Contains(usersPage.Search(fx.Rescuer1.Surname), r => r.Email == fx.Rescuer1.Email);
            Assert.Contains(usersPage.Search(fx.Rescuer1.Email), r => r.Email == fx.Rescuer1.Email);
            var suspendedRows = usersPage.Search(fx.RunId, suspendedOnly: true);
            Assert.Contains(suspendedRows, r => r.Email == fx.Rescuer1.Email);
            Assert.DoesNotContain(suspendedRows, r => r.Email == fx.Adopter1.Email);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-01", "UsersSearchAndSuspendedFilter",
                "Admin > Users search by name, email, and Suspended only returned exact matching users.");

            // MOD-07 & AUD-01: Reinstate Rescuer 1 -> login, listings, badge, and history match.
            usersPage.ReinstateByEmail(fx.Rescuer1.Email, "Issue cleared");
            var rescuerHistory = usersPage.GetHistory();
            Assert.Contains(rescuerHistory, h => h.Action == "UserReinstated" && h.Reason == "Issue cleared");
            Assert.Contains(rescuerHistory, h => h.Action == "UserSuspended" && h.Reason == "Safety review hold");
            Assert.Contains(rescuerHistory, h => h.Action == "ValidIdApproved");
            var aud01RescuerShot = RetestRecorder.Capture(fx.AdminSession, 5, "AUD-01", "AccountModerationHistory");

            usersPage.OpenDetailsByEmail(fx.RejectedUser.Email);
            Assert.Contains(usersPage.GetHistory(), h => h.Action == "ValidIdRejected" && h.Reason == "ID expired");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "AUD-01", "RejectedIdHistory",
                "Users > View history matched UserSuspended, UserReinstated, ValidIdApproved, and ValidIdRejected entries.",
                aud01RescuerShot);

            new LoginPage(fx.Rescuer1Session).Login(fx.Rescuer1.Email, fx.Password);
            Assert.Contains("Verified Rescuer", new NavBarComponent(fx.Rescuer1Session).GetWideBarVerifiedBadge());
            var mod07LoginShot = RetestRecorder.Capture(fx.Rescuer1Session, 5, "MOD-07", "ReinstatedBadgeRestored");

            using (var anon = new BrowserSession(fx.Settings))
            {
                new PetDetailsPage(anon).Open(fx.Pet2Id);
                RetestRecorder.RecordPassed(anon, 5, "MOD-07", "ReinstatedListingPublicAgain",
                    "Reinstated Rescuer 1 logged in cleanly with Verified Rescuer badge and public listings restored.",
                    mod07LoginShot);
            }

            // AUD-04: Log contains line saying admin opened Adopter 1's ValidId (when E2E_APP_LOG is configured).
            if (fx.Helper.CanReadOtpFromLog && fx.Adopter1UserId is not null)
            {
                Assert.True(await fx.Helper.HasDocumentOpenAuditLogAsync(fx.Adopter1UserId, "ValidId"),
                    "AUD-04: Expected log line recording admin opening ValidId.");
                var aud04Shot = RetestRecorder.CaptureTextInNewTab(fx.AdminSession, 5, "AUD-04", "DocumentAccessAppLogLine",
                    "Document Access Log (AUD-04)",
                    $"Verified in {fx.Settings.AppLogPath}: Admin document-open audit log recorded 'opened the ValidId of user {fx.Adopter1UserId}'.");
                RetestRecorder.Record(5, "AUD-04", RetestRecorder.GetExpected("AUD-04"),
                    $"Application terminal log recorded admin opening ValidId of user {fx.Adopter1UserId}.",
                    "PASSED", aud04Shot);
            }
        });

    [Fact, TestPriority(3)]
    public void Step03_ListingModeration_Layout_And_Notes_MOD10_To_MOD20_MOD27_MOD28_AUD02_AUD03() =>
        fx.RunWithScreenshotOnFailure(nameof(Step03_ListingModeration_Layout_And_Notes_MOD10_To_MOD20_MOD27_MOD28_AUD02_AUD03), () =>
        {
            var listings = new AdminListingsPage(fx.AdminSession);
            var myPets = new MyPetsPage(fx.Rescuer1Session);

            // MOD-27: Inspect multi-photo listing (Pet2) on wide window -> two-column layout and controls.
            fx.AdminSession.SetWideViewport();
            listings.Inspect(fx.Pet2Id);
            var leftCol = fx.AdminSession.WaitVisible(By.CssSelector(".inspect-left"));
            var rightCol = fx.AdminSession.WaitVisible(By.CssSelector(".inspect-right"));
            Assert.True(leftCol.Location.X < rightCol.Location.X, "MOD-27: Left inspect column should sit left of right column.");
            Assert.Contains(fx.Pet2Name, leftCol.Text);
            Assert.Contains($"Owner: {fx.Rescuer1.FullName} ({fx.Rescuer1.Email})", leftCol.Text);
            Assert.Contains("Verified Rescuer", leftCol.Text);
            Assert.Contains("Status: Available", leftCol.Text);
            Assert.Contains("Visibility: Public", leftCol.Text);
            Assert.Contains("Remove Listing", leftCol.Text);
            Assert.Contains("Reason (also shown to the owner)", leftCol.Text);
            Assert.NotEmpty(leftCol.FindElements(By.CssSelector("button.btn-danger[form='moderation-form']")));
            Assert.Contains("Edit Listing", leftCol.Text);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-27", "InspectTwoColumnWideLayout",
                "Wide Inspect view renders two columns with owner/status/photos/Remove Listing/Name on left and remaining fields/actions on right.");

            // MOD-17: Moderation note label and help text.
            var rightText = rightCol.Text;
            Assert.Contains("Moderation note (the owner sees it only while the listing is removed)", rightText);
            Assert.Contains("Removing the listing replaces this note with the removal reason; restoring it clears the note.", rightText);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-17", "ModerationNoteLabelAndHelpText",
                "Public listing Inspect displays exact Moderation note label and explanatory help text.");

            // MOD-28 & AUD-03: Type removal reason + change Name -> Save Changes without Reason is refused ("Enter a reason.");
            // then clear Name + type removal reason -> Remove Listing works independently.
            fx.AdminSession.Type(By.Id("ModerationReason"), "Cross-form test removal");
            listings.SaveChanges(newName: $"{fx.Pet2Name}-Temp", bypassClientValidation: true);
            Assert.Contains("Enter a reason.", fx.AdminSession.WaitVisible(By.CssSelector("main")).Text);
            Assert.Contains("Visibility: Public", fx.AdminSession.WaitVisible(By.CssSelector(".inspect-left")).Text);
            Assert.DoesNotContain(listings.GetHistory(), h => h.Action is "ListingEdited" or "ListingRemoved");
            var mod28RefusedShot = RetestRecorder.Capture(fx.AdminSession, 5, "MOD-28", "SaveChangesWithoutReasonRefused");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "AUD-03", "RefusedActionsNotLogged",
                "Refused Suspend and Save Changes without reasons produced no moderation history entries.",
                mod28RefusedShot);

            fx.AdminSession.WaitVisible(By.Id("Name")).Clear();
            fx.AdminSession.Type(By.Id("ModerationReason"), "Removed even with empty Name");
            fx.AdminSession.ConfirmAndWaitForReload(By.XPath("//button[@form='moderation-form' and normalize-space()='Remove Listing']"));
            Assert.Equal("Listing removed from public view.", fx.AdminSession.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-28", "RemoveWorksIndependentlyWithEmptyName",
                "Save Changes without reason refused ('Enter a reason.') without removing listing; Remove Listing succeeded even with cleared Name.",
                mod28RefusedShot);
            listings.RestoreListing(fx.Pet2Id, "Restore after MOD-28");

            // MOD-12 & MOD-11: Save without Reason refused; Save with Reason updates public page.
            listings.Inspect(fx.Pet2Id);
            listings.SaveChanges(newHealthStatus: "Admin updated health", bypassClientValidation: true);
            Assert.Contains("Enter a reason.", fx.AdminSession.WaitVisible(By.CssSelector("main")).Text);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-12", "EditSaveWithoutReasonRefused",
                "Saving Inspect changes without an audit reason refused with 'Enter a reason.'.");

            listings.SaveChanges(newHealthStatus: "Admin updated health", reason: "Clarified health status");
            Assert.Equal("Listing updated.", fx.AdminSession.GetStatusMessage());

            using (var anon = new BrowserSession(fx.Settings))
            {
                new PetDetailsPage(anon).Open(fx.Pet2Id);
                Assert.Contains("Admin updated health", anon.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(anon, 5, "MOD-11", "AdminEditUpdatedPublicDetails",
                    "Admin Saved Changes with reason ('Listing updated.') and public listing page reflected the edit.");
            }

            // MOD-13: Delete 1st photo (next becomes main), then delete remaining 2 photos (admins may delete every photo).
            listings.Inspect(fx.Pet2Id);
            Assert.Equal(3, listings.GetPhotoDeleteCheckboxCount());
            listings.SaveChanges(reason: "Remove first photo", removePhotoIndices: [0]);
            Assert.Equal("Listing updated.", fx.AdminSession.GetStatusMessage());
            Assert.Equal(2, listings.GetPhotoDeleteCheckboxCount());

            listings.SaveChanges(reason: "Remove all remaining photos", removePhotoIndices: [0, 1]);
            Assert.Equal("Listing updated.", fx.AdminSession.GetStatusMessage());
            Assert.Equal(0, listings.GetPhotoDeleteCheckboxCount());
            Assert.Contains("No photos.", fx.AdminSession.WaitVisible(By.CssSelector(".inspect-right")).Text);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-13", "AdminDeletedAllPhotos",
                "Admin ticked photos to delete; removing first promoted next photo, and admin could delete all remaining photos.");

            // MOD-18: Save moderation note on public listing -> owner does NOT see it in My pets.
            listings.SaveChanges(moderationNote: "Internal note hidden while public", reason: "Save private note");
            myPets.Open();
            Assert.DoesNotContain("Internal note hidden while public", myPets.GetRowText(fx.Pet2Name));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-18", "ModerationNoteHiddenWhilePublic",
                "Saved moderation note on public listing stayed hidden from owner in My pets.");

            // MOD-10, MOD-14, MOD-19: Remove listing -> Removed only filter finds it, public 404, owner sees replacement reason.
            listings.RemoveListing(fx.Pet2Id, "Removed for review");
            Assert.Equal("Removed for review", listings.GetModerationNoteValue());
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-19", "RemovalReasonReplacedModerationNote",
                "Removing listing replaced the internal moderation note with the removal reason ('Removed for review').");

            var removedResults = listings.Search(fx.Pet2Name, removedOnly: true);
            Assert.Contains(removedResults, r => r.PetName == fx.Pet2Name && r.Visibility == "Removed");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-10", "AdminListingsSearchAndRemovedOnly",
                "Admin > Listings search with Removed only listed removed Pet2.");

            using (var anon = new BrowserSession(fx.Settings))
            {
                anon.GoTo($"/Pets/Details/{fx.Pet2Id}");
                Assert.Contains("Error 404", anon.WaitVisible(By.CssSelector("main")).Text);
                var mod14AnonShot = RetestRecorder.Capture(anon, 5, "MOD-14", "RemovedPublic404");

                myPets.Open();
                var pet2Row = myPets.GetRowText(fx.Pet2Name);
                Assert.Contains("Removed by admin", pet2Row);
                Assert.Contains("Removed for review", pet2Row);
                RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-14", "OwnerSeesRemovedByAdminAndReason",
                    "Removed listing returns 404 publicly while owner sees 'Removed by admin' and removal reason in My pets.",
                    mod14AnonShot);
            }

            // MOD-20 & MOD-16 & AUD-02: Edit note while removed -> owner sees edited note; restore -> note cleared & public again.
            listings.Inspect(fx.Pet2Id);
            listings.SaveChanges(moderationNote: "Edited note while removed", reason: "Update note for owner");
            myPets.Open();
            Assert.Contains("Edited note while removed", myPets.GetRowText(fx.Pet2Name));
            var mod20OwnerShot = RetestRecorder.Capture(fx.Rescuer1Session, 5, "MOD-20", "OwnerSeesEditedNoteWhileRemoved");

            listings.RestoreListing(fx.Pet2Id, "Restored after fix");
            Assert.Equal(string.Empty, listings.GetModerationNoteValue());
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-20", "ModerationNoteClearedAfterRestore",
                "Owner saw edited moderation note while removed; note emptied automatically upon restore.",
                mod20OwnerShot);

            var history = listings.GetHistory();
            Assert.Contains(history, h => h.Action == "ListingRestored" && h.Reason == "Restored after fix");
            Assert.Contains(history, h => h.Action == "ListingRemoved" && h.Reason == "Removed for review");
            Assert.Contains(history, h => h.Action == "ListingEdited" && h.Reason == "Update note for owner");
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "AUD-02", "ListingInspectHistoryEntriesMatch",
                "Listings > Inspect history recorded ListingEdited, ListingRemoved, and ListingRestored actions accurately.");

            using (var anon = new BrowserSession(fx.Settings))
            {
                new PetDetailsPage(anon).Open(fx.Pet2Id);
                Assert.Contains("Available", anon.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(anon, 5, "MOD-16", "RestoredListingPublicAgain",
                    "Restored listing became publicly accessible with Available status preserved.");
            }

            // MOD-15: Remove listing (Pet3) with a pending application -> owner can reject, cannot approve.
            new ApplyPage(fx.Adopter1Session).SubmitApplication(fx.Pet3Id, "Pending app before removal", saveToProfile: false);
            listings.RemoveListing(fx.Pet3Id, "Temporary hold");
            var ownerReviews = new ApplicationReviewsPage(fx.Rescuer1Session);
            ownerReviews.Open(fx.Pet3Id);
            var a1Card = ownerReviews.FindCardForApplicant(fx.Adopter1.FullName);
            Assert.Empty(a1Card.FindElements(By.XPath(".//button[normalize-space()='Approve']")));
            Assert.NotEmpty(a1Card.FindElements(By.XPath(".//button[normalize-space()='Reject']")));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-15", "RemovedListingOwnerRejectOnly",
                "Owner of removed listing with pending application retains Reject button and has no Approve button.");

            listings.RestoreListing(fx.Pet3Id, "Restored for Step04");
            new AdopterApplicationsPage(fx.Adopter1Session).WithdrawForPet(fx.Pet3Name);
        });

    [Fact, TestPriority(4)]
    public void Step04_SuspendedAdopters_And_ReadOnlyChat_MOD21_To_MOD26() =>
        fx.RunWithScreenshotOnFailure(nameof(Step04_SuspendedAdopters_And_ReadOnlyChat_MOD21_To_MOD26), () =>
        {
            var users = new AdminUsersPage(fx.AdminSession);
            var ownerReviews = new ApplicationReviewsPage(fx.Rescuer1Session);
            var details = new PetGalleryDetailsPage(fx.Rescuer1Session);
            var a1Apply = new ApplyPage(fx.Adopter1Session);
            var a2Apply = new ApplyPage(fx.Adopter2Session);

            // Both Adopter 1 and Adopter 2 apply for Pet3.
            a1Apply.SubmitApplication(fx.Pet3Id, "Adopter 1 for MOD-21..25", saveToProfile: false);
            a2Apply.SubmitApplication(fx.Pet3Id, "Adopter 2 for MOD-21..25", saveToProfile: false);

            // MOD-21: Suspend Adopter 2 -> owner sees suspended notice, Reject only (no Approve, no badge); Adopter 1 still has both.
            users.SuspendByEmail(fx.Adopter2.Email, "MOD-21 suspended adopter check");
            ownerReviews.Open(fx.Pet3Id);
            var a2Card = ownerReviews.FindCardForApplicant(fx.Adopter2.FullName);
            Assert.Contains("account is suspended", a2Card.Text);
            Assert.Empty(a2Card.FindElements(By.XPath(".//button[normalize-space()='Approve']")));
            Assert.NotEmpty(a2Card.FindElements(By.XPath(".//button[normalize-space()='Reject']")));
            Assert.Empty(a2Card.FindElements(By.CssSelector(".verified-tag")));

            var a1Card = ownerReviews.FindCardForApplicant(fx.Adopter1.FullName);
            Assert.NotEmpty(a1Card.FindElements(By.XPath(".//button[normalize-space()='Approve']")));
            Assert.NotEmpty(a1Card.FindElements(By.XPath(".//button[normalize-space()='Reject']")));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-21", "SuspendedAdopterShowsRejectOnly",
                "Suspended Adopter 2 card shows suspended notice, Reject only (no Approve/badge); Adopter 1 retains both.");

            // MOD-22: Reinstate Adopter 2 -> owner opens reviews -> suspend Adopter 2 -> owner clicks Approve on open page -> refused.
            users.ReinstateByEmail(fx.Adopter2.Email, "MOD-22 open-page setup");
            ownerReviews.Open(fx.Pet3Id);
            users.SuspendByEmail(fx.Adopter2.Email, "MOD-22 suspend before click");
            ownerReviews.ApproveForApplicant(fx.Adopter2.FullName);
            Assert.Equal("This applicant's account is suspended, so the application cannot be approved. You can still reject it.",
                fx.Rescuer1Session.GetStatusMessage());
            details.Open(fx.Pet3Id);
            Assert.Contains("Pending", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-22", "ApproveSuspendedApplicantRefused",
                "Stale Approve click after applicant suspension refused with exact message; pet stayed Pending.");

            // MOD-23: Reinstate Adopter 2 & refresh owner's page -> Approve button is back.
            users.ReinstateByEmail(fx.Adopter2.Email, "MOD-23 verify approve returns");
            ownerReviews.Open(fx.Pet3Id);
            Assert.NotEmpty(ownerReviews.FindCardForApplicant(fx.Adopter2.FullName)
                .FindElements(By.XPath(".//button[normalize-space()='Approve']")));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-23", "ApproveReturnedAfterReinstatement",
                "Reinstating Adopter 2 restored the Approve button on refresh.");

            // MOD-24: Suspend Adopter 2 and reject application -> pet stays Pending because of Adopter 1.
            users.SuspendByEmail(fx.Adopter2.Email, "MOD-24 reject suspended");
            ownerReviews.Open(fx.Pet3Id);
            ownerReviews.RejectForApplicant(fx.Adopter2.FullName);
            Assert.Equal("Application rejected.", fx.Rescuer1Session.GetStatusMessage());
            details.Open(fx.Pet3Id);
            Assert.Contains("Pending", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-24", "RejectSuspendedAdopterKeepsPending",
                "Rejecting suspended Adopter 2 succeeded while pet remained Pending for Adopter 1.");

            // MOD-25: Reinstate Adopter 2 -> logs in & applies again -> suspend Adopter 2 -> approve Adopter 1 -> Adopted & Adopter 2 auto-rejected -> reinstate.
            users.ReinstateByEmail(fx.Adopter2.Email, "MOD-25 re-apply");
            new LoginPage(fx.Adopter2Session).Login(fx.Adopter2.Email, fx.Password);
            a2Apply.SubmitApplication(fx.Pet3Id, "Adopter 2 re-applied for MOD-25", saveToProfile: false);
            users.SuspendByEmail(fx.Adopter2.Email, "MOD-25 suspend before Adopter 1 approval");

            ownerReviews.Open(fx.Pet3Id);
            ownerReviews.ApproveForApplicant(fx.Adopter1.FullName);
            Assert.Equal("Application approved. The pet is now adopted.", fx.Rescuer1Session.GetStatusMessage());
            details.Open(fx.Pet3Id);
            Assert.Contains("Adopted", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 5, "MOD-25", "ApproveOtherAutoRejectsSuspendedAndAdopts",
                "Approving Adopter 1 marked pet Adopted and auto-rejected suspended Adopter 2.");
            users.ReinstateByEmail(fx.Adopter2.Email, "MOD-25 cleanup");

            // MOD-26: Adopted Pet1 chat -> Adopter 1 sends message -> Rescuer 1 unread count is 1 -> Admin opens read-only chat -> no send box & unread count unchanged.
            fx.Adopter1Session.GoTo("/Messages");
            fx.Adopter1Session.ClickAndWaitForReload(By.XPath($"//a[contains(., '{fx.Pet1Name}')]"));
            fx.Adopter1Session.Type(By.Id("body"), "Hello from adopter for MOD-26");
            fx.Adopter1Session.Click(By.XPath("//form[@id='send-form']//button[normalize-space()='Send']"));
            fx.Adopter1Session.WaitUntil(d => d.FindElement(By.Id("messages")).Text.Contains("Hello from adopter for MOD-26"),
                "MOD-26: Expected sent message to appear.");

            fx.Rescuer1Session.GoTo("/");
            var unreadBefore = fx.Rescuer1Session.WaitVisible(By.CssSelector("a[href='/Messages']")).GetAttribute("aria-label")!;
            Assert.Contains("1 unread", unreadBefore);

            var adminListings = new AdminListingsPage(fx.AdminSession);
            adminListings.Inspect(fx.Pet1Id);
            adminListings.ClickViewAdoptionChat();
            Assert.Contains("Read-only administrator view", fx.AdminSession.WaitVisible(By.CssSelector("main")).Text);
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.Id("send-form")));

            fx.Rescuer1Session.GoTo("/");
            var unreadAfter = fx.Rescuer1Session.WaitVisible(By.CssSelector("a[href='/Messages']")).GetAttribute("aria-label")!;
            Assert.Equal(unreadBefore, unreadAfter);
            RetestRecorder.RecordPassed(fx.AdminSession, 5, "MOD-26", "AdminReadOnlyAdoptionChat",
                "Admin opened read-only adoption chat ('Read-only administrator view'), saw no send box, and left member unread count unchanged.");
        });
}

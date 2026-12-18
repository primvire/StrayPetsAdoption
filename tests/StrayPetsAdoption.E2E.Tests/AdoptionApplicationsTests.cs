using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared sessions, accounts, and listings for Section 4:
/// Adoption applications and pet status (APP-01..APP-23).
/// </summary>
public sealed class AdoptionApplicationsFixture : IDisposable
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
    public TestAccount Rescuer2 { get; }
    public TestAccount Adopter1 { get; }
    public TestAccount Adopter2 { get; }

    public int Pet1Id { get; set; }
    public string Pet1Name { get; }
    public int Pet2Id { get; set; }
    public string Pet2Name { get; }
    public int Pet3Id { get; set; }
    public string Pet3Name { get; }
    public int OtherRescuerPetId { get; set; }
    public string OtherRescuerPetName { get; }

    public AdoptionApplicationsFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);
        Adopter2Session = new BrowserSession(Settings);

        Rescuer1 = new("Elena", "Cruz", null, $"e2e.app.{RunId}.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Mateo", "Lim", null, $"e2e.app.{RunId}.rescuer2@test.local", "Rescuer");
        Adopter1 = new("Sofia", "Mendoza", null, $"e2e.app.{RunId}.adopter1@test.local", "Adopter");
        Adopter2 = new("Rafael", "Torres", null, $"e2e.app.{RunId}.adopter2@test.local", "Adopter");

        Pet1Name = $"AppPet1-{RunId}";
        Pet2Name = $"AppPet2-{RunId}";
        Pet3Name = $"AppPet3-{RunId}";
        OtherRescuerPetName = $"AppOther-{RunId}";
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
public sealed class AdoptionApplicationsTests(AdoptionApplicationsFixture fx)
    : IClassFixture<AdoptionApplicationsFixture>
{
    [Fact, TestPriority(1)]
    public Task Step01_Eligibility_Approval_And_FormValidation_APP01_To_APP04() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step01_Eligibility_Approval_And_FormValidation_APP01_To_APP04), async () =>
        {
            await fx.RegisterAndVerifyEmailAsync(fx.Rescuer1Session, fx.Rescuer1);
            await fx.RegisterAndVerifyEmailAsync(fx.Adopter1Session, fx.Adopter1);
            await fx.RegisterAndVerifyEmailAsync(fx.Adopter2Session, fx.Adopter2);

            using (var r2Setup = new BrowserSession(fx.Settings))
            {
                await fx.RegisterAndVerifyEmailAsync(r2Setup, fx.Rescuer2);
            }

            // Admin approves Rescuer 1, Rescuer 2, and Adopter 2 first (leaving Adopter 1 pending for APP-03).
            new LoginPage(fx.AdminSession).Login(fx.Settings.AdminEmail, fx.Settings.AdminPassword);
            var queue = new AdminVerificationsPage(fx.AdminSession);
            var review = new AdminReviewPage(fx.AdminSession);
            foreach (var email in new[] { fx.Rescuer1.Email, fx.Rescuer2.Email, fx.Adopter2.Email })
            {
                queue.OpenReviewForEmail(email);
                review.ApproveDocument("ValidId");
                Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());
            }

            // Rescuer 1 lists Pet1, Pet2, Pet3.
            new LoginPage(fx.Rescuer1Session).Login(fx.Rescuer1.Email, fx.Password);
            var petCreator = new PetCreatePage(fx.Rescuer1Session);
            fx.Pet1Id = petCreator.CreatePet(fx.Pet1Name, "Cat", "Puspin", 8, "Female", "Small", "Healthy", "Playful tabby", fx.Files.PetJpg);
            fx.Pet2Id = petCreator.CreatePet(fx.Pet2Name, "Dog", "Aspin", 14, "Male", "Medium", "Healthy", "Gentle dog", fx.Files.Pet2Jpg);
            fx.Pet3Id = petCreator.CreatePet(fx.Pet3Name, "Cat", "Puspin", 11, "Male", "Small", "Healthy", "Sweet lap cat", fx.Files.Pet3Png);

            // Rescuer 2 lists OtherRescuerPet so APP-02 can check Rescuer 1 sees no Apply button on another owner's pet.
            using (var r2Session = new BrowserSession(fx.Settings))
            {
                new LoginPage(r2Session).Login(fx.Rescuer2.Email, fx.Password);
                fx.OtherRescuerPetId = new PetCreatePage(r2Session).CreatePet(
                    fx.OtherRescuerPetName, "Dog", "Aspin", 10, "Female", "Medium", "Healthy", "Calm rescue", fx.Files.PetJpg);
            }

            // APP-01: Signed out -> choose Apply to adopt -> Login page.
            using (var anon = new BrowserSession(fx.Settings))
            {
                var anonDetails = new PetDetailsPage(anon);
                anonDetails.Open(fx.Pet1Id);
                anonDetails.ClickApplyToAdopt();
                anon.WaitUntil(d => d.Url.Contains("/login", StringComparison.OrdinalIgnoreCase),
                    "APP-01: Signed-out Apply to adopt should redirect to Login.");
                RetestRecorder.RecordPassed(anon, 4, "APP-01", "SignedOutApplyRedirectsLogin",
                    "Signed-out Apply to adopt redirected to /login.");
            }

            // APP-02: Rescuer 1 opens another owner's pet -> no Apply to adopt button.
            new PetDetailsPage(fx.Rescuer1Session).Open(fx.OtherRescuerPetId);
            Assert.Empty(fx.Rescuer1Session.Driver.FindElements(By.XPath("//a[normalize-space()='Apply to adopt']")));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-02", "RescuerNoApplyButton",
                "Verified Rescuer opening another owner's pet sees no Apply button.");

            // APP-03: Unapproved Adopter 1 clicks Apply to adopt -> redirected to /Profile; then Admin approves Adopter 1.
            new LoginPage(fx.Adopter1Session).Login(fx.Adopter1.Email, fx.Password);
            var adopter1Details = new PetDetailsPage(fx.Adopter1Session);
            adopter1Details.Open(fx.Pet1Id);
            adopter1Details.ClickApplyToAdopt();
            fx.Adopter1Session.WaitUntil(d => d.Url.EndsWith("/Profile", StringComparison.OrdinalIgnoreCase),
                "APP-03: Unapproved Adopter 1 should be sent to /Profile.");
            Assert.Equal("Your ID must be approved before you can apply to adopt.", fx.Adopter1Session.GetStatusMessage());
            var app03BlockedShot = RetestRecorder.Capture(fx.Adopter1Session, 4, "APP-03", "UnapprovedSentToProfile");

            queue.OpenReviewForEmail(fx.Adopter1.Email);
            review.ApproveDocument("ValidId");
            Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.AdminSession, 4, "APP-03", "AdminApprovedAdopter1",
                "Unapproved Adopter 1 clicking Apply was redirected to /Profile with ID approval message; Admin approved Adopter 1.",
                app03BlockedShot);

            // APP-04: Empty submit, invalid contact number "abc", and invalid postal code "41" are refused with messages.
            var applyPage = new ApplyPage(fx.Adopter1Session);
            applyPage.Open(fx.Pet1Id);
            applyPage.SubmitExpectingErrors();
            fx.Adopter1Session.WaitUntil(d => d.FindElements(By.CssSelector(".field-validation-error")).Any(e => e.Displayed),
                "APP-04: Expected validation messages on empty submit.");
            var emptyText = fx.Adopter1Session.WaitVisible(By.CssSelector("main")).Text;
            Assert.Contains("Choose your region.", emptyText);
            var app04EmptyShot = RetestRecorder.Capture(fx.Adopter1Session, 4, "APP-04", "EmptySubmitValidationErrors");

            // Check server-side messages for all address fields when JS is off too.
            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                new LoginPage(noJs).Login(fx.Adopter1.Email, fx.Password);
                var noJsApply = new ApplyPage(noJs);
                noJsApply.Open(fx.Pet1Id);
                noJsApply.SubmitExpectingErrors();
                var noJsErrors = noJs.WaitVisible(By.CssSelector("main")).Text;
                Assert.Contains("Choose your region.", noJsErrors);
                Assert.Contains("Choose your province (or NCR district).", noJsErrors);
                Assert.Contains("Choose your city or municipality.", noJsErrors);
                Assert.Contains("Choose your barangay.", noJsErrors);
            }

            // Invalid contact number "abc" and postal code "41".
            fx.Adopter1Session.Type(By.Id("Reason"), "I want to give a loving home.");
            fx.Adopter1Session.Type(By.Id("LivingSituation"), "House with yard");
            fx.Adopter1Session.Type(By.Id("ContactNumber"), "abc");
            AddressCascadeHelper.SelectCascade(fx.Adopter1Session, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I");
            fx.Adopter1Session.Type(By.Id("StreetAddress"), "123 Sample St.");
            fx.Adopter1Session.Type(By.Id("PostalCode"), "4114");
            applyPage.SubmitExpectingErrors();
            fx.Adopter1Session.WaitUntil(d => d.PageSource.Contains("Enter a valid contact number."),
                "APP-04: Expected invalid contact number message.");

            fx.Adopter1Session.Type(By.Id("ContactNumber"), "09171234567");
            fx.Adopter1Session.Type(By.Id("PostalCode"), "41");
            applyPage.SubmitExpectingErrors();
            fx.Adopter1Session.WaitUntil(d => d.PageSource.Contains("Enter the 4-digit postal code."),
                "APP-04: Expected invalid postal code message.");
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-04", "InvalidContactAndPostalRefused",
                "Empty form, missing address fields, contact 'abc', and postal code '41' all refused with validation messages.",
                app04EmptyShot);
        });

    [Fact, TestPriority(2)]
    public void Step02_ApplicationLifecycle_And_Concurrency_APP05_To_APP15() =>
        fx.RunWithScreenshotOnFailure(nameof(Step02_ApplicationLifecycle_And_Concurrency_APP05_To_APP15), () =>
        {
            new LoginPage(fx.Adopter2Session).Login(fx.Adopter2.Email, fx.Password);

            var a1Apply = new ApplyPage(fx.Adopter1Session);
            var a2Apply = new ApplyPage(fx.Adopter2Session);
            var a1Apps = new AdopterApplicationsPage(fx.Adopter1Session);
            var a2Apps = new AdopterApplicationsPage(fx.Adopter2Session);
            var ownerReviews = new ApplicationReviewsPage(fx.Rescuer1Session);
            var details = new PetGalleryDetailsPage(fx.Rescuer1Session);

            // APP-05: Adopter 1 submits valid application (keep SaveToProfile unticked so profile stays empty for APP-19).
            a1Apply.SubmitApplication(fx.Pet1Id, "Adopter 1 initial reason", saveToProfile: false);
            Assert.Equal("Your application was submitted.", fx.Adopter1Session.GetStatusMessage());
            var app05SubmittedShot = RetestRecorder.Capture(fx.Adopter1Session, 4, "APP-05", "ApplicationSubmitted");
            details.Open(fx.Pet1Id);
            Assert.Contains("Pending", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-05", "PetStatusChangedToPending",
                "'Your application was submitted.' shown and pet status updated from Available to Pending.",
                app05SubmittedShot);

            // APP-06: Applying again for the same pet shows already-pending message.
            fx.Adopter1Session.GoTo($"/AdoptionApplications/Create?petId={fx.Pet1Id}");
            Assert.Equal("You already have a pending application for this pet.", fx.Adopter1Session.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-06", "DuplicatePendingApplicationRefused",
                "Duplicate apply attempt displayed 'You already have a pending application for this pet.'.");

            // APP-07: Adopter 2 applies for the same pet -> accepted; two applications pending.
            a2Apply.SubmitApplication(
                fx.Pet1Id,
                "Adopter 2 caring home",
                saveToProfile: false,
                contactNumber: "09189876543",
                street: "99 Second St.");
            Assert.Equal("Your application was submitted.", fx.Adopter2Session.GetStatusMessage());
            ownerReviews.Open(fx.Pet1Id);
            Assert.Equal(2, fx.Rescuer1Session.Driver.FindElements(By.CssSelector("main .card")).Count);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-07", "TwoPendingApplicationsListed",
                "Adopter 2's application succeeded; owner sees two pending application cards.");

            // APP-08: Adopter 1 cancels application -> withdrawn; Pet1 stays Pending because of Adopter 2.
            a1Apps.WithdrawForPet(fx.Pet1Name);
            Assert.Equal("Your application was withdrawn.", fx.Adopter1Session.GetStatusMessage());
            details.Open(fx.Pet1Id);
            Assert.Contains("Pending", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-08", "WithdrawnKeepsPendingForOther",
                "Adopter 1 withdrew application while pet stayed Pending for Adopter 2.");

            // APP-09: Owner rejects Adopter 2 -> rejected; Pet1 returns to Available.
            ownerReviews.Open(fx.Pet1Id);
            ownerReviews.RejectForApplicant(fx.Adopter2.FullName);
            Assert.Equal("Application rejected.", fx.Rescuer1Session.GetStatusMessage());
            details.Open(fx.Pet1Id);
            Assert.Contains("Available", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-09", "RejectedReturnsToAvailable",
                "Owner rejected Adopter 2 and pet returned to Available.");

            // APP-10: Adopter 1 applies again (Pending), then cancels (Available).
            a1Apply.SubmitApplication(fx.Pet1Id, "Adopter 1 second try", saveToProfile: false);
            details.Open(fx.Pet1Id);
            Assert.Contains("Pending", details.GetMainText());
            a1Apps.WithdrawForPet(fx.Pet1Name);
            details.Open(fx.Pet1Id);
            Assert.Contains("Available", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-10", "ReapplyPendingThenWithdrawAvailable",
                "Re-applying marked pet Pending; cancelling returned pet to Available.");

            // APP-11: Both adopters apply again; Owner approves Adopter 1 -> Adopted; Adopter 2 rejected automatically.
            a1Apply.SubmitApplication(fx.Pet1Id, "Adopter 1 final application", saveToProfile: false, otherPets: "1 neutered cat");
            a2Apply.SubmitApplication(fx.Pet1Id, "Adopter 2 final application", saveToProfile: false, contactNumber: "09189876543");
            ownerReviews.Open(fx.Pet1Id);
            ownerReviews.ApproveForApplicant(fx.Adopter1.FullName);
            Assert.Equal("Application approved. The pet is now adopted.", fx.Rescuer1Session.GetStatusMessage());
            details.Open(fx.Pet1Id);
            Assert.Contains("Adopted", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-11", "ApprovedAdoptedAndOtherAutoRejected",
                "Approving Adopter 1 marked pet Adopted and automatically rejected Adopter 2.");

            // APP-12: Adopted pet shows no Apply button; opening application form says it was adopted.
            var a2Details = new PetDetailsPage(fx.Adopter2Session);
            a2Details.Open(fx.Pet1Id);
            Assert.Empty(fx.Adopter2Session.Driver.FindElements(By.XPath("//a[normalize-space()='Apply to adopt']")));
            fx.Adopter2Session.GoTo($"/AdoptionApplications/Create?petId={fx.Pet1Id}");
            Assert.Equal("This pet has already been adopted.", fx.Adopter2Session.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.Adopter2Session, 4, "APP-12", "AdoptedPetBlocksNewApply",
                "Adopted pet has no Apply button and /AdoptionApplications/Create shows 'This pet has already been adopted.'.");

            // APP-13 & APP-20: Owner's Applications page has no decision buttons and shows reason, living situation, other pets, contact, and full address.
            ownerReviews.Open(fx.Pet1Id);
            Assert.Equal(0, ownerReviews.CountDecisionButtons());
            var a1CardText = ownerReviews.FindCardForApplicant(fx.Adopter1.FullName).Text;
            Assert.Contains("Adopter 1 final application", a1CardText);
            Assert.Contains("Fenced house with indoor space", a1CardText);
            Assert.Contains("1 neutered cat", a1CardText);
            Assert.Contains("09171234567", a1CardText);
            Assert.Contains("123 Sample St.", a1CardText);
            Assert.Contains("Burol I", a1CardText);
            Assert.Contains("City of Dasmariñas", a1CardText);
            Assert.Contains("4114", a1CardText);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-13", "OwnerApplicationsAfterApproval",
                "No Approve/Reject buttons remain; reason, living situation, other pets, and contact number displayed.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-20", "OwnerSeesFullApplicantAddress",
                "Owner's Applications card shows complete applicant address (street, barangay, city, postal code).");

            // APP-14: Adopter 1 and Adopter 2 each see only their own applications with the right status.
            a1Apps.Open();
            var a1Rows = a1Apps.GetRowsForPet(fx.Pet1Name);
            Assert.Contains(a1Rows, r => r.Contains("Approved") && r.Contains("Open chat"));
            Assert.Contains(a1Rows, r => r.Contains("Withdrawn"));
            var app14A1Shot = RetestRecorder.Capture(fx.Adopter1Session, 4, "APP-14", "Adopter1MyApplications");

            a2Apps.Open();
            var a2Rows = a2Apps.GetRowsForPet(fx.Pet1Name);
            Assert.Equal(2, a2Rows.Count);
            Assert.All(a2Rows, r => Assert.Contains("Rejected", r));
            RetestRecorder.RecordPassed(fx.Adopter2Session, 4, "APP-14", "Adopter2MyApplications",
                "Adopter 1 sees Approved + Withdrawn; Adopter 2 sees only their two Rejected applications.",
                app14A1Shot);

            // APP-15: Open owner's page for one pending application (Pet2) in two tabs; reject in one, approve in other -> second says no longer pending.
            a2Apply.SubmitApplication(fx.Pet2Id, "Concurrent test application", saveToProfile: false);
            ownerReviews.Open(fx.Pet2Id);
            var tab1 = fx.Rescuer1Session.Driver.CurrentWindowHandle;
            var reviewUrl = fx.Rescuer1Session.Driver.Url;
            ((IJavaScriptExecutor)fx.Rescuer1Session.Driver).ExecuteScript("window.open(arguments[0], '_blank');", reviewUrl);
            fx.Rescuer1Session.WaitUntil(d => d.WindowHandles.Count == 2, "APP-15: Expected second review tab.");
            var tab2 = fx.Rescuer1Session.Driver.WindowHandles.First(h => h != tab1);

            fx.Rescuer1Session.Driver.SwitchTo().Window(tab1);
            ownerReviews.RejectForApplicant(fx.Adopter2.FullName);
            Assert.Equal("Application rejected.", fx.Rescuer1Session.GetStatusMessage());

            fx.Rescuer1Session.Driver.SwitchTo().Window(tab2);
            ownerReviews.ApproveForApplicant(fx.Adopter2.FullName);
            Assert.Equal("This application is no longer pending.", fx.Rescuer1Session.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 4, "APP-15", "ConcurrentReviewSecondTabRefused",
                "After rejecting in Tab 1, approving in Tab 2 refused with 'This application is no longer pending.'.");
            fx.Rescuer1Session.Driver.Close();
            fx.Rescuer1Session.Driver.SwitchTo().Window(tab1);
        });

    [Fact, TestPriority(3)]
    public void Step03_AddressCascade_And_ProfilePrefill_APP16_To_APP23() =>
        fx.RunWithScreenshotOnFailure(nameof(Step03_AddressCascade_And_ProfilePrefill_APP16_To_APP23), () =>
        {
            var a1Apply = new ApplyPage(fx.Adopter1Session);
            var profileEdit = new ProfileEditPage(fx.Adopter1Session);
            var ownerReviews = new ApplicationReviewsPage(fx.Rescuer1Session);

            // APP-16 & APP-17: Cascading dropdowns (CALABARZON -> reset on region change -> NCR Districts & City of Manila barangays).
            a1Apply.Open(fx.Pet2Id);
            AddressCascadeHelper.SelectCascade(fx.Adopter1Session, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I");
            var app16CascadeShot = RetestRecorder.Capture(fx.Adopter1Session, 4, "APP-16", "CascadeCalabarzonDasmarinasBurolI");

            // Changing region empties lists below it.
            AddressCascadeHelper.SelectOption(fx.Adopter1Session, "region", "Region I (Ilocos Region)");
            fx.Adopter1Session.WaitUntil(_ =>
                AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "city") == string.Empty
                && AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "barangay") == string.Empty,
                "APP-16: Changing region should empty lower address lists.");
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-16", "RegionChangeClearedSubDropdowns",
                "Cascade populated CALABARZON > Cavite > City of Dasmariñas > Burol I and cleared lower dropdowns on region change.",
                app16CascadeShot);

            // APP-17: NCR shows First to Fourth District; City of Manila shows "Barangay 1 (Tondo I/ii)".
            AddressCascadeHelper.SelectOption(fx.Adopter1Session, "region", "NCR (National Capital Region)");
            fx.Adopter1Session.WaitUntil(_ =>
                AddressCascadeHelper.GetOptionValues(fx.Adopter1Session, "province").Contains("First District"),
                "APP-17: NCR should populate First District.");
            var districts = AddressCascadeHelper.GetOptionValues(fx.Adopter1Session, "province");
            Assert.Contains("First District", districts);
            Assert.Contains("Second District", districts);
            Assert.Contains("Third District", districts);
            Assert.Contains("Fourth District", districts);

            AddressCascadeHelper.SelectOption(fx.Adopter1Session, "province", "First District");
            AddressCascadeHelper.SelectOption(fx.Adopter1Session, "city", "City of Manila");
            fx.Adopter1Session.WaitUntil(_ =>
                AddressCascadeHelper.GetOptionValues(fx.Adopter1Session, "barangay").Contains("Barangay 1 (Tondo I/ii)"),
                "APP-17: City of Manila should list Barangay 1 (Tondo I/ii).");
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-17", "NcrDistrictsAndManilaBarangay",
                "NCR listed First–Fourth District; City of Manila listed 'Barangay 1 (Tondo I/ii)'.");

            // APP-18: JavaScript off -> 4 text boxes; mismatched Laguna refused ("do not belong together"); valid Cavite accepted.
            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                new LoginPage(noJs).Login(fx.Adopter1.Email, fx.Password);
                var noJsApply = new ApplyPage(noJs);
                noJsApply.Open(fx.Pet2Id);
                Assert.Equal(4, noJs.Driver.FindElements(By.CssSelector("input[data-address-level]")).Count);

                noJs.Type(By.Id("Reason"), "JS off validation check");
                noJs.Type(By.Id("LivingSituation"), "Apartment");
                noJs.Type(By.Id("ContactNumber"), "09171234567");
                noJs.Type(By.Id("Region"), "CALABARZON");
                noJs.Type(By.Id("Province"), "Laguna");
                noJs.Type(By.Id("CityOrMunicipality"), "Dasmarinas");
                noJs.Type(By.Id("Barangay"), "Burol I");
                noJs.Type(By.Id("StreetAddress"), "123 Sample St.");
                noJs.Type(By.Id("PostalCode"), "4114");
                noJsApply.SetSaveToProfile(false);
                noJs.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Submit application']"));
                Assert.Contains("do not belong together", noJs.WaitVisible(By.CssSelector("main")).Text);
                var app18ErrShot = RetestRecorder.Capture(noJs, 4, "APP-18", "NoJsMismatchedLagunaRefused");

                noJs.Type(By.Id("Province"), "Cavite");
                noJsApply.SetSaveToProfile(false);
                noJs.Click(By.XPath("//button[normalize-space()='Submit application']"));
                noJs.WaitUntil(d => d.Url.Contains("/AdoptionApplications", StringComparison.OrdinalIgnoreCase)
                    && !d.Url.Contains("/Create", StringComparison.OrdinalIgnoreCase),
                    "APP-18: Valid JS-off application should submit.");
                Assert.Equal("Your application was submitted.", noJs.GetStatusMessage());
                RetestRecorder.RecordPassed(noJs, 4, "APP-18", "NoJsValidCaviteAccepted",
                    "Without JS: 4 text inputs rendered; mismatched Laguna refused ('do not belong together') and valid Cavite submitted.",
                    app18ErrShot);
            }

            // Withdraw Pet2's application so Adopter 1 can test APP-19 / APP-21 cleanly on Pet2.
            new AdopterApplicationsPage(fx.Adopter1Session).WithdrawForPet(fx.Pet2Name);

            // APP-19: With empty profile address, opening form for Pet2 prefills contact + address from last application and ticks SaveToProfile.
            a1Apply.Open(fx.Pet2Id);
            fx.Adopter1Session.WaitUntil(_ =>
                AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "city") == "City of Dasmariñas"
                && AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "barangay") == "Burol I",
                "APP-19: Expected full address prefilled from last application.");
            Assert.Equal("09171234567", fx.Adopter1Session.WaitExists(By.Id("ContactNumber")).GetAttribute("value"));
            Assert.Equal("123 Sample St.", fx.Adopter1Session.WaitExists(By.Id("StreetAddress")).GetAttribute("value"));
            Assert.Equal("4114", fx.Adopter1Session.WaitExists(By.Id("PostalCode")).GetAttribute("value"));
            Assert.True(a1Apply.IsSaveToProfileChecked(), "APP-19: Save this address to my profile should be ticked.");
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-19", "PrefilledFromLastAppAndTicked",
                "Contact number and full address prefilled from last application with 'Save this address to my profile' ticked.");

            // APP-21: Submit with SaveToProfile ticked -> Edit profile now shows that address and contact number.
            a1Apply.FillAndSubmit("Prefilled Pet2 application", saveToProfile: true);
            profileEdit.Open();
            profileEdit.WaitForAddressPrefill("City of Dasmariñas", "Burol I");
            Assert.Equal("123 Sample St.", profileEdit.GetStreetAddress());
            Assert.Equal("4114", profileEdit.GetPostalCode());
            Assert.Equal("09171234567", profileEdit.GetContactNumber());
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-21", "SavedAddressToProfileVerified",
                "Edit public profile reflects saved full address and contact number from ticked application.");

            // APP-22: Change profile address to Imus, then open new application form (Pet3) -> shows Imus and SaveToProfile is unticked.
            profileEdit.SaveFullAddress(
                "Region IV-A (CALABARZON)",
                "Cavite",
                "City of Imus",
                "Alapan I-A",
                "456 Imus Rd",
                "4103");
            a1Apply.Open(fx.Pet3Id);
            fx.Adopter1Session.WaitUntil(_ =>
                AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "city") == "City of Imus"
                && AddressCascadeHelper.GetSelectedValue(fx.Adopter1Session, "barangay") == "Alapan I-A",
                "APP-22: Expected profile address prefilled on new application form.");
            Assert.Equal("456 Imus Rd", fx.Adopter1Session.WaitExists(By.Id("StreetAddress")).GetAttribute("value"));
            Assert.Equal("4103", fx.Adopter1Session.WaitExists(By.Id("PostalCode")).GetAttribute("value"));
            Assert.False(a1Apply.IsSaveToProfileChecked(), "APP-22: Save this address to my profile should be unticked when profile has address.");
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-22", "PrefilledFromProfileSaveBoxUnticked",
                "Application form prefilled City of Imus profile address and kept 'Save this address to my profile' unticked.");

            // APP-23: Apply for Pet3 with different address (City of Bacoor, Alima) and box unticked -> application keeps Bacoor, profile keeps Imus.
            a1Apply.FillAndSubmit(
                "Pet3 Bacoor application",
                saveToProfile: false,
                region: "Region IV-A (CALABARZON)",
                province: "Cavite",
                city: "City of Bacoor",
                barangay: "Alima",
                street: "789 Bacoor Blvd",
                postalCode: "4102");

            ownerReviews.Open(fx.Pet3Id);
            var pet3CardText = ownerReviews.FindCardForApplicant(fx.Adopter1.FullName).Text;
            Assert.Contains("789 Bacoor Blvd", pet3CardText);
            Assert.Contains("Alima", pet3CardText);
            Assert.Contains("City of Bacoor", pet3CardText);
            Assert.Contains("4102", pet3CardText);
            var app23OwnerShot = RetestRecorder.Capture(fx.Rescuer1Session, 4, "APP-23", "OwnerSeesDifferentAppAddress");

            profileEdit.Open();
            profileEdit.WaitForAddressPrefill("City of Imus", "Alapan I-A");
            Assert.Equal("456 Imus Rd", profileEdit.GetStreetAddress());
            Assert.Equal("4103", profileEdit.GetPostalCode());
            RetestRecorder.RecordPassed(fx.Adopter1Session, 4, "APP-23", "ProfileAddressRemainedImus",
                "Application retained Bacoor address while member's profile retained City of Imus address.",
                app23OwnerShot);
        });
}

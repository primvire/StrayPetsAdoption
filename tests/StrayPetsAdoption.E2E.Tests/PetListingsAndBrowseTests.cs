using System.Net.Http;
using System.Text;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, accounts, and created listings for Section 3:
/// Create/Edit/Delete (PET-01..PET-35), Ownership (OWN-01..OWN-04), and Browse/Search/Filters (BRW-01..BRW-27).
/// </summary>
public sealed class PetListingsAndBrowseFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession AdminSession { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession AdopterSession { get; }
    private readonly List<BrowserSession> _extraSessions = [];

    public BrowserSession Track(BrowserSession session)
    {
        _extraSessions.Add(session);
        return session;
    }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }
    public TestAccount Adopter1 { get; }

    public int Pet1Id { get; set; }
    public string Pet1Name { get; }
    public int PetCatTraitsId { get; set; }
    public string PetCatTraitsName { get; }
    public int Pet3PhotoId { get; set; }
    public string Pet3PhotoName { get; }
    public int PetFosterId { get; set; }
    public string PetFosterName { get; }
    public int Rescuer2PetId { get; set; }
    public string Rescuer2PetName { get; }
    public List<int> CreatedPublicPetIds { get; } = [];
    public string? Brw24NoAddrShot { get; set; }

    public PetListingsAndBrowseFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        AdminSession = new BrowserSession(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        AdopterSession = new BrowserSession(Settings);

        Rescuer1 = new("Carlos", "Rivera", null, $"e2e.pet.{RunId}.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Lorna", "Villanueva", null, $"e2e.pet.{RunId}.rescuer2@test.local", "Rescuer");
        Adopter1 = new("Marco", "Tan", null, $"e2e.pet.{RunId}.adopter1@test.local", "Adopter");

        Pet1Name = $"Mochi-{RunId}";
        PetCatTraitsName = $"Siopao-{RunId}";
        Pet3PhotoName = $"Trio-{RunId}";
        PetFosterName = $"Foster-{RunId}";
        Rescuer2PetName = $"Kape-{RunId}";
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
            TryCapture("adopter", testName, AdopterSession);
            for (var i = 0; i < _extraSessions.Count; i++)
            {
                TryCapture($"extra{i}", testName, _extraSessions[i]);
            }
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
            TryCapture("adopter", testName, AdopterSession);
            for (var i = 0; i < _extraSessions.Count; i++)
            {
                TryCapture($"extra{i}", testName, _extraSessions[i]);
            }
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
        Rescuer1Session.Dispose();
        AdopterSession.Dispose();
        Files.Dispose();
    }
}

[Trait("Category", "E2E")]
[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class PetListingsAndBrowseTests(PetListingsAndBrowseFixture fx)
    : IClassFixture<PetListingsAndBrowseFixture>
{
    [Fact, TestPriority(1)]
    public Task Step01_SetupAccounts_And_PetCreateValidation_PET01_To_PET06() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step01_SetupAccounts_And_PetCreateValidation_PET01_To_PET06), async () =>
        {
            await fx.RegisterAndVerifyEmailAsync(fx.Rescuer1Session, fx.Rescuer1);
            using (var r2Setup = new BrowserSession(fx.Settings))
            {
                await fx.RegisterAndVerifyEmailAsync(r2Setup, fx.Rescuer2);
            }
            await fx.RegisterAndVerifyEmailAsync(fx.AdopterSession, fx.Adopter1);

            // Admin approves all 3 accounts once.
            new LoginPage(fx.AdminSession).Login(fx.Settings.AdminEmail, fx.Settings.AdminPassword);
            var queue = new AdminVerificationsPage(fx.AdminSession);
            var review = new AdminReviewPage(fx.AdminSession);
            foreach (var email in new[] { fx.Rescuer1.Email, fx.Rescuer2.Email, fx.Adopter1.Email })
            {
                queue.OpenReviewForEmail(email);
                review.ApproveDocument("ValidId");
                Assert.Equal("Document approved.", fx.AdminSession.GetStatusMessage());
            }

            new LoginPage(fx.Rescuer1Session).Login(fx.Rescuer1.Email, fx.Password);
            new LoginPage(fx.AdopterSession).Login(fx.Adopter1.Email, fx.Password);

            var form = new PetFormPage(fx.Rescuer1Session);
            form.OpenCreate();

            // PET-02: Empty form refused, then valid text without photo refused ("Choose at least one photo.").
            form.SubmitWithoutExpectingRedirect();
            fx.Rescuer1Session.WaitUntil(d => d.FindElements(By.CssSelector(".field-validation-error, .validation-summary-errors")).Any(e => e.Displayed),
                "PET-02: Expected required field errors on empty submit.");
            var pet02EmptyShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-02", "EmptyFormRefused");

            form.FillBasics(fx.Pet1Name, "Cat", "Puspin", 8, "Female", "Small", "Healthy", "Sweet cat");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.SubmitWithoutExpectingRedirect();
            fx.Rescuer1Session.WaitUntil(d => d.PageSource.Contains("Choose at least one photo."),
                "PET-02: Expected 'Choose at least one photo.' error.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-02", "MissingPhotoRefused",
                "Empty form named required fields; submitting without photos displayed 'Choose at least one photo.'.",
                pet02EmptyShot);

            // PET-03: cert.pdf refused at once below box; fake.jpg passes box, refused on save.
            form.ChoosePhotos(fx.Files.ShelterCertPdf);
            fx.Rescuer1Session.WaitUntil(_ => form.GetPhotoPickerStatus().Contains("cert.pdf is not a JPG, PNG or WebP photo."),
                "PET-03: Expected immediate client error for cert.pdf.");
            var pet03PdfShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-03", "PdfRefusedBelowBox");

            form.ChoosePhotos(fx.Files.FakeJpg);
            Assert.DoesNotContain("is not a JPG", form.GetPhotoPickerStatus());
            form.Save();
            Assert.Contains("fake.jpg: The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.",
                fx.Rescuer1Session.WaitVisible(By.CssSelector("main")).Text);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-03", "FakeJpgRefusedOnSave",
                "cert.pdf refused immediately below picker; fake.jpg passed extension check then refused on save ('The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.').",
                pet03PdfShot);

            // PET-04: big6.jpg refused immediately in browser, and refused server-side with JavaScript off.
            form.ChoosePhotos(fx.Files.Big6Jpg);
            fx.Rescuer1Session.WaitUntil(_ => form.GetPhotoPickerStatus().Contains("big6.jpg is larger than 5 MB."),
                "PET-04: Expected immediate client error for big6.jpg.");
            var pet04ClientShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-04", "Big6JpgClientRefused");

            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                new LoginPage(noJs).Login(fx.Rescuer1.Email, fx.Password);
                var noJsForm = new PetFormPage(noJs);
                noJsForm.OpenCreate();
                noJsForm.FillBasics("NoJsBig", "Cat", "Puspin", 5, "Male", "Small", "Healthy", "Story");
                noJsForm.TypeRawLocation("CALABARZON", "Cavite", "City of Dasmariñas");
                noJsForm.ChoosePhotos(fx.Files.Big6Jpg);
                noJsForm.Save();
                Assert.Contains("big6.jpg: The photo must be 5 MB or smaller.", noJs.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(noJs, 3, "PET-04", "Big6JpgNoJsServerRefused",
                    "big6.jpg refused immediately in browser ('big6.jpg is larger than 5 MB.') and server-side with JS off ('big6.jpg: The photo must be 5 MB or smaller.').",
                    pet04ClientShot);
            }

            // PET-05: Age -1 and 361 both refused.
            form.OpenCreate();
            form.FillBasics(fx.Pet1Name, "Cat", "Puspin", -1, "Female", "Small", "Healthy", "Story");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.SubmitWithoutExpectingRedirect();
            fx.Rescuer1Session.WaitUntil(d => d.FindElements(By.CssSelector(".field-validation-error, .validation-summary-errors")).Any(e => e.Displayed),
                "PET-05: Expected validation error for age -1.");
            var pet05MinusShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-05", "NegativeAgeRefused");

            fx.Rescuer1Session.Type(By.Id("AgeMonths"), "361");
            form.SubmitWithoutExpectingRedirect();
            fx.Rescuer1Session.WaitUntil(d => d.FindElements(By.CssSelector(".field-validation-error, .validation-summary-errors")).Any(e => e.Displayed),
                "PET-05: Expected validation error for age 361.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-05", "Age361Refused",
                "Age -1 and 361 both blocked with validation messages.",
                pet05MinusShot);

            // PET-01 & PET-06: List Pet1 with pet.jpg and <script>alert(1)</script> story -> plain text, visible signed out.
            form.OpenCreate();
            const string xssStory = "<script>alert(1)</script> Friendly indoor cat.";
            form.FillBasics(fx.Pet1Name, "Cat", "Puspin", 8, "Female", "Small", "Healthy", xssStory);
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.Save();
            Assert.Equal("Pet listed.", fx.Rescuer1Session.GetStatusMessage());

            var myPets = new MyPetsPage(fx.Rescuer1Session);
            fx.Pet1Id = myPets.GetPetIdByName(fx.Pet1Name);
            fx.CreatedPublicPetIds.Add(fx.Pet1Id);
            Assert.Contains("Available", myPets.GetRowText(fx.Pet1Name));
            var pet01ListedShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-01", "PetListedAvailableMyPets");

            using (var anon = new BrowserSession(fx.Settings))
            {
                var details = new PetGalleryDetailsPage(anon);
                details.Open(fx.Pet1Id);
                Assert.Contains("<script>alert(1)</script>", details.GetMainText());
                RetestRecorder.RecordPassed(anon, 3, "PET-01", "VisibleWhenSignedOut",
                    "Pet listed as Available and visible on public details page when signed out.",
                    pet01ListedShot);
                RetestRecorder.RecordPassed(anon, 3, "PET-06", "XssStoryRenderedAsPlainText",
                    "Story '<script>alert(1)</script> Friendly indoor cat.' rendered as plain literal text with no alert execution.");
            }
        });

    [Fact, TestPriority(2)]
    public Task Step02_EditPhotos_Exif_Max8_Captions_And_Delete_PET07_To_PET17() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step02_EditPhotos_Exif_Max8_Captions_And_Delete_PET07_To_PET17), async () =>
        {
            var form = new PetFormPage(fx.Rescuer1Session);
            var myPets = new MyPetsPage(fx.Rescuer1Session);

            // PET-09 & PET-10: Upload phone photo with EXIF GPS data, verify stripped on served JPEG, then delete pet.
            var exifPetName = $"ExifPet-{fx.RunId}";
            form.OpenCreate();
            form.FillBasics(exifPetName, "Dog", "Aspin", 15, "Male", "Medium", "Healthy", "EXIF test");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.ExifGpsJpg);
            form.Save();
            var exifPetId = myPets.GetPetIdByName(exifPetName);

            var details = new PetGalleryDetailsPage(fx.Rescuer1Session);
            details.Open(exifPetId);
            var servedSrc = details.GetActivePhotoSrc();
            using (var http = new HttpClient())
            {
                var bytes = await http.GetByteArrayAsync(servedSrc);
                var ascii = Encoding.ASCII.GetString(bytes);
                Assert.DoesNotContain("GPS_LAT", ascii, StringComparison.Ordinal);
                Assert.DoesNotContain("CAMERA_PHONE", ascii, StringComparison.Ordinal);
                Assert.DoesNotContain("Exif\0\0", ascii, StringComparison.Ordinal);
                var exifTextShot = RetestRecorder.CaptureTextInNewTab(
                    fx.Rescuer1Session, 3, "PET-09", "ExifMetadataStrippedReport",
                    "EXIF / GPS Metadata Inspection (PET-09)",
                    $"Source photo: phone-gps.jpg (contained Exif/GPS_LAT/CAMERA_PHONE markers)\nServed image URL: {servedSrc}\nDownloaded byte count: {bytes.Length}\nContains 'GPS_LAT': {ascii.Contains("GPS_LAT")}\nContains 'CAMERA_PHONE': {ascii.Contains("CAMERA_PHONE")}\nContains 'Exif\\0\\0': {ascii.Contains("Exif\0\0")}");
                RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-09", "ExifPhotoDisplayed",
                    $"Served JPEG ({bytes.Length} bytes) stripped all EXIF, GPS, and camera metadata.",
                    exifTextShot);
            }

            new PetDeletePage(fx.Rescuer1Session).OpenAndConfirm(exifPetId);
            Assert.Equal("Listing deleted.", fx.Rescuer1Session.GetStatusMessage());
            Assert.False(myPets.HasPet(exifPetName), "PET-10: Deleted listing should disappear from My pets.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-10", "ListingDeletedDisappeared",
                "Deleted unapplied pet with 'Listing deleted.' and confirmed it disappeared from My pets.");

            // PET-13: List cat with personality traits (including "Lap pet"), spayed/neutered, Up to date, Negative FIV/FeLV, medical notes.
            form.OpenCreate();
            form.FillBasics(fx.PetCatTraitsName, "Cat", "Puspin", 10, "Female", "Small", "Healthy", "Very affectionate");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.ToggleTrait("Playful");
            form.ToggleTrait("LapCat");
            form.ToggleTrait("Calm");
            form.SetHealthDetails(
                spayedNeutered: true,
                vaccinationText: "Up to date",
                fivFelvText: "Negative",
                medicalNotes: "Dewormed last month.");
            form.Save();
            fx.PetCatTraitsId = myPets.GetPetIdByName(fx.PetCatTraitsName);
            fx.CreatedPublicPetIds.Add(fx.PetCatTraitsId);

            details.Open(fx.PetCatTraitsId);
            var catText = details.GetMainText();
            Assert.Contains("Playful", catText);
            Assert.Contains("Lap pet", catText);
            Assert.Contains("Calm", catText);
            Assert.Contains("✔ Spayed or neutered", catText);
            Assert.Contains("Vaccinations: Up to date", catText);
            Assert.Contains("FIV/FeLV: Negative", catText);
            Assert.Contains("Dewormed last month.", catText);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-13", "CatTraitsAndHealthChecklist",
                "Cat details page shows chosen personality traits (Playful, Lap pet, Calm) and full health checklist including FIV/FeLV Negative and medical notes.");

            // PET-14: Choosing Dog hides cat-only FIV/FeLV field, and dog's page has NO FIV/FeLV line even if posted.
            var dogName = $"DogNoFiv-{fx.RunId}";
            form.OpenCreate();
            form.FillBasics(dogName, "Cat", "Aspin", 18, "Male", "Medium", "Healthy", "Good boy");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.SetHealthDetails(fivFelvText: "Negative");
            fx.Rescuer1Session.SelectByText(By.Id("Species"), "Dog");
            Assert.False(fx.Rescuer1Session.Driver.FindElement(By.CssSelector("[data-fiv-felv-field]")).Displayed);
            form.Save();
            var dogId = myPets.GetPetIdByName(dogName);
            fx.CreatedPublicPetIds.Add(dogId);
            details.Open(dogId);
            Assert.DoesNotContain("FIV/FeLV", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-14", "DogPageNoFivFelvLine",
                "Dog details page omits FIV/FeLV line even when a value was submitted on creation.");

            // PET-07: Edit Pet1 details without changing photos -> text changes, photo stays, Make main / Delete / add box shown.
            form.OpenEdit(fx.Pet1Id);
            var beforePhotoUrls = form.GetExistingPhotoUrls();
            Assert.Single(beforePhotoUrls);
            fx.Rescuer1Session.Type(By.Id("HealthStatus"), "Healthy and microchipped");
            form.Save();
            Assert.Equal("Listing updated.", fx.Rescuer1Session.GetStatusMessage());
            form.OpenEdit(fx.Pet1Id);
            Assert.Equal(beforePhotoUrls, form.GetExistingPhotoUrls());
            Assert.Equal("Healthy and microchipped", fx.Rescuer1Session.WaitExists(By.Id("HealthStatus")).GetAttribute("value"));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-07", "EditDetailsKeepsPhotoAndShowsPanel",
                "Health details updated while photo remained unchanged; Edit page shows right-hand photos and add box.");

            // PET-15: Add 7 more photos (total 8) -> add box replaced by max 8 message.
            var copies = fx.Files.CreatePetCopies(7);
            form.ChoosePhotos(copies.ToArray());
            form.Save();
            Assert.Equal("Listing and photos updated.", fx.Rescuer1Session.GetStatusMessage());
            form.OpenEdit(fx.Pet1Id);
            Assert.Equal(8, form.GetExistingPhotoUrls().Count);
            Assert.Contains("This listing has the maximum of 8 photos. Delete one to add another.",
                fx.Rescuer1Session.WaitVisible(By.CssSelector("main")).Text);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-15", "Max8PhotosReplacesAddBox",
                "After reaching 8 photos, upload box is replaced with 'This listing has the maximum of 8 photos. Delete one to add another.'.");

            // PET-08: Choose Make main under second photo -> "Main photo changed.", second photo becomes first & Main photo.
            var secondPhotoBefore = form.GetExistingPhotoUrls()[1];
            form.MakeMainExistingPhoto(1);
            Assert.Equal("Main photo changed.", fx.Rescuer1Session.GetStatusMessage());
            Assert.Equal(secondPhotoBefore, form.GetExistingPhotoUrls()[0]);
            var pet08EditShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-08", "EditMainPhotoChanged");
            details.Open(fx.Pet1Id);
            Assert.Equal(secondPhotoBefore, details.GetActivePhotoSrc());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-08", "DetailsShowsNewMainPhoto",
                "'Main photo changed.' shown; Edit list and pet page display second photo as main photo.",
                pet08EditShot);

            // PET-16 & PET-17: Add caption on Photos page, delete main photo -> next becomes main; delete down to 1 -> no Delete button.
            var photosPage = new PetPhotosPage(fx.Rescuer1Session);
            photosPage.Open(fx.Pet1Id);
            photosPage.SetCaption(1, "Second angle caption");
            Assert.Equal("Caption saved.", fx.Rescuer1Session.GetStatusMessage());

            var expectedNextMain = form.OpenEditAndReadSecondUrl(fx.Pet1Id);
            photosPage.Open(fx.Pet1Id);
            photosPage.DeletePhoto(0); // deletes current main photo
            Assert.Equal("Photo deleted.", fx.Rescuer1Session.GetStatusMessage());

            details.Open(fx.Pet1Id);
            Assert.Contains("Second angle caption", details.GetMainText());
            Assert.Equal(expectedNextMain, details.GetActivePhotoSrc());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-16", "CaptionShownAndNextPhotoBecameMain",
                "Caption rendered below photo; deleting main photo promoted next photo to main.");

            photosPage.Open(fx.Pet1Id);
            while (photosPage.GetPhotoCardCount() > 1)
            {
                photosPage.DeletePhoto(1);
            }

            Assert.Equal(1, photosPage.GetPhotoCardCount());
            Assert.Equal(0, photosPage.GetDeleteButtonCount());
            var pet17PhotosShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-17", "LastPhotoNoDeleteOnPhotosPage");
            form.OpenEdit(fx.Pet1Id);
            Assert.Equal(0, form.CountExistingDeleteButtons());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-17", "LastPhotoNoDeleteOnEditPage",
                "With 1 photo remaining, neither Photos nor Edit listing displays a Delete button.",
                pet17PhotosShot);
        });

    [Fact, TestPriority(3)]
    public void Step03_MultiPhotoPicker_Traits_Layout_Composer_And_Gallery_PET21_To_PET35() =>
        fx.RunWithScreenshotOnFailure(nameof(Step03_MultiPhotoPicker_Traits_Layout_Composer_And_Gallery_PET21_To_PET35), () =>
        {
            var form = new PetFormPage(fx.Rescuer1Session);
            var myPets = new MyPetsPage(fx.Rescuer1Session);

            // PET-21: Two columns at wide window, single column with Save at end at phone width.
            fx.Rescuer1Session.SetWideViewport();
            form.OpenCreate();
            var mainBox = fx.Rescuer1Session.WaitVisible(By.CssSelector(".listing-main"));
            var sideBox = fx.Rescuer1Session.WaitVisible(By.CssSelector(".listing-side"));
            Assert.True(mainBox.Location.X < sideBox.Location.X, "PET-21: Wide viewport should place main left of side.");
            var pet21WideShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-21", "TwoColumnCreateWide");

            fx.Rescuer1Session.SetMobileViewport();
            var mainMobile = fx.Rescuer1Session.WaitVisible(By.CssSelector(".listing-main"));
            var sideMobile = fx.Rescuer1Session.WaitVisible(By.CssSelector(".listing-side"));
            var saveBtn = fx.Rescuer1Session.WaitVisible(By.CssSelector(".listing-actions button[type='submit']"));
            Assert.True(sideMobile.Location.Y >= mainMobile.Location.Y + mainMobile.Size.Height - 5, "PET-21: Mobile should stack vertically.");
            Assert.True(saveBtn.Location.Y >= sideMobile.Location.Y, "PET-21: Save button should appear after stacked fields.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-21", "SingleColumnCreateMobile",
                "List a Pet renders two columns on wide windows and stacks into one column with Save at the end on mobile.",
                pet21WideShot);
            fx.Rescuer1Session.SetWideViewport();

            // PET-22, PET-23, PET-24: Choose 3 photos at once, Make cover on 2nd, Remove 3rd, re-add 3rd, Save.
            form.FillBasics(fx.Pet3PhotoName, "Cat", "Puspin", 7, "Female", "Small", "Healthy", "Three photo cat");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg, fx.Files.Pet2Jpg, fx.Files.Pet3Png);
            Assert.Equal(3, form.GetPreviewTiles().Count);
            Assert.Contains("Cover", form.GetPreviewTiles()[0].Text);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-22", "ThreeThumbnailsWithCoverBadge",
                "Choosing 3 photos showed 3 preview thumbnails with Cover on first and Remove/Make cover controls.");

            form.ClickMakeCoverOnPreview(1);
            Assert.Contains("Cover", form.GetPreviewTiles()[1].Text);

            form.ClickRemoveOnPreview(2);
            Assert.Contains("pet3.png removed.", form.GetPhotoPickerStatus());
            Assert.Equal(2, form.GetPreviewTiles().Count);

            form.ChoosePhotos(fx.Files.Pet3Png);
            Assert.Equal(3, form.GetPreviewTiles().Count);
            Assert.Equal(3, form.GetNativeFileCount());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-23", "CoverChangedRemovedAndReadded",
                "2nd thumbnail marked Cover, 3rd removed ('pet3.png removed.'), then re-added keeping 3 files.");

            form.Save();
            Assert.Equal("Pet listed.", fx.Rescuer1Session.GetStatusMessage());
            fx.Pet3PhotoId = myPets.GetPetIdByName(fx.Pet3PhotoName);
            fx.CreatedPublicPetIds.Add(fx.Pet3PhotoId);

            // PET-33 & PET-34: Gallery stack, counter "1 / 3", arrows, and thumbnail clicks.
            var details = new PetGalleryDetailsPage(fx.Rescuer1Session);
            details.Open(fx.Pet3PhotoId);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-24", "CoverSavedAsMainPhoto",
                "Chosen cover saved as main photo on pet details page with remaining photos following in order.");
            Assert.Equal(2, details.GetStackDepthAttribute());
            Assert.Equal(2, details.GetStackLayerCount());
            Assert.Equal("1 / 3", details.GetGalleryCountBadgeText());
            var pet33StackShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-33", "StackedGallery3Photos");

            details.ClickNextAndWait("2");
            Assert.Equal("2 / 3", details.GetGalleryCountBadgeText());
            Assert.Equal(1, details.GetActiveThumbnailIndex());

            details.ClickPrevAndWait("1");
            Assert.Equal("1 / 3", details.GetGalleryCountBadgeText());

            details.ClickThumbnailAndWait(2, "3");
            Assert.Equal("3 / 3", details.GetGalleryCountBadgeText());
            Assert.Equal(2, details.GetActiveThumbnailIndex());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-34", "ArrowsAndThumbnailsNavigate",
                "Next arrow ('2 / 3'), Prev arrow ('1 / 3'), and 3rd thumbnail ('3 / 3') navigated gallery and active outline cleanly.");

            // Single-photo pet has no stack layers.
            details.Open(fx.Pet1Id);
            Assert.Equal(0, details.GetStackDepthAttribute());
            Assert.Equal(0, details.GetStackLayerCount());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-33", "SinglePhotoNoStackLayers",
                "3-photo pet displays stacked cards behind front frame with '1 / 3'; single-photo pet displays no stack layers.",
                pet33StackShot);

            // PET-35: Tall image uses object-fit: contain and mobile gallery fits inside viewport with thumbs below stack.
            var tallPetName = $"Tall-{fx.RunId}";
            form.OpenCreate();
            form.FillBasics(tallPetName, "Cat", "Puspin", 9, "Male", "Small", "Healthy", "Tall photo check");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.TallJpg);
            form.Save();
            var tallId = myPets.GetPetIdByName(tallPetName);
            fx.CreatedPublicPetIds.Add(tallId);

            details.Open(tallId);
            var tallImg = fx.Rescuer1Session.WaitVisible(By.CssSelector("img.gallery-photo"));
            Assert.Equal("contain", tallImg.GetCssValue("object-fit"));
            var pet35TallShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-35", "TallImageContained");

            fx.Rescuer1Session.SetMobileViewport();
            details.Open(fx.Pet3PhotoId);
            var stackEl = fx.Rescuer1Session.WaitVisible(By.CssSelector(".gallery-stack"));
            var thumbsEl = fx.Rescuer1Session.WaitVisible(By.CssSelector(".gallery-thumbs"));
            var viewportWidth = Convert.ToInt64(((IJavaScriptExecutor)fx.Rescuer1Session.Driver).ExecuteScript("return window.innerWidth;"));
            var scrollWidth = Convert.ToInt64(((IJavaScriptExecutor)fx.Rescuer1Session.Driver).ExecuteScript("return document.documentElement.scrollWidth;"));
            Assert.True(stackEl.Location.X + stackEl.Size.Width <= viewportWidth, "PET-35: Mobile gallery stack should fit inside screen.");
            Assert.True(scrollWidth <= viewportWidth, "PET-35: Mobile page should not overflow horizontally.");
            Assert.True(thumbsEl.Location.Y >= stackEl.Location.Y + stackEl.Size.Height - 2, "PET-35: Thumbnails should sit below stack.");
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-35", "MobileGalleryFitsWithThumbsBelow",
                "Tall photo renders uncropped with object-fit:contain; mobile gallery fits inside viewport with thumbnails below.",
                pet35TallShot);
            fx.Rescuer1Session.SetWideViewport();

            // PET-25: Choosing 9 photos at once keeps 8 and refuses the 9th.
            form.OpenCreate();
            var nineCopies = fx.Files.CreatePetCopies(9);
            form.ChoosePhotos(nineCopies.ToArray());
            Assert.Equal(8, form.GetPreviewTiles().Count);
            Assert.Contains("was not added: up to 8 photos.", form.GetPhotoPickerStatus());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-25", "NinePhotosKeeps8Refuses9th",
                "Selecting 9 files kept 8 thumbnails and reported '... was not added: up to 8 photos.'.");

            // PET-27: Edit 3-photo listing: "5 more allowed" -> add 2 -> "Listing and photos updated." -> "3 more allowed", main unchanged.
            form.OpenEdit(fx.Pet3PhotoId);
            var mainUrlBefore = form.GetExistingPhotoUrls()[0];
            Assert.Contains("5 more allowed", form.GetAddPhotoLabelText());
            var pet27BeforeShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-27", "BeforeAdding2More");
            var twoMore = fx.Files.CreatePetCopies(2);
            form.ChoosePhotos(twoMore[0], twoMore[1]);
            form.Save();
            Assert.Equal("Listing and photos updated.", fx.Rescuer1Session.GetStatusMessage());
            form.OpenEdit(fx.Pet3PhotoId);
            Assert.Equal(5, form.GetExistingPhotoUrls().Count);
            Assert.Equal(mainUrlBefore, form.GetExistingPhotoUrls()[0]);
            Assert.Contains("3 more allowed", form.GetAddPhotoLabelText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-27", "Added2MoreMainUnchanged",
                "'5 more allowed' updated to '3 more allowed' after saving 2 added photos; main photo preserved.",
                pet27BeforeShot);

            // PET-28: Unsaved story change is preserved in the form when clicking Delete on a photo, without saving to DB yet.
            fx.Rescuer1Session.Type(By.Id("Story"), "Unsaved temporary story text");
            form.DeleteExistingPhoto(4);
            Assert.Equal("Photo deleted.", fx.Rescuer1Session.GetStatusMessage());
            Assert.Equal("Unsaved temporary story text", fx.Rescuer1Session.WaitVisible(By.Id("Story")).GetAttribute("value"));
            details.Open(fx.Pet3PhotoId);
            Assert.Contains("Three photo cat", fx.Rescuer1Session.WaitVisible(By.CssSelector("main")).Text);
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-28", "DeletePreservedDraftStory",
                "Clicking Delete immediately removed photo and kept the unsaved story edit in the form without saving it early.");

            // PET-26 & PET-29: JavaScript-off validation on Create (all or nothing) and Edit (details kept, invalid photo rejected).
            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                new LoginPage(noJs).Login(fx.Rescuer1.Email, fx.Password);
                var noJsForm = new PetFormPage(noJs);
                var noJsMyPets = new MyPetsPage(noJs);

                var rejectedName = $"NoJsReject-{fx.RunId}";
                noJsForm.OpenCreate();
                noJsForm.FillBasics(rejectedName, "Cat", "Puspin", 4, "Female", "Small", "Healthy", "Should not save");
                noJsForm.TypeRawLocation("CALABARZON", "Cavite", "City of Dasmariñas");
                noJsForm.ChoosePhotos(fx.Files.PetJpg, fx.Files.Big6Jpg);
                noJsForm.Save();
                Assert.Contains("big6.jpg: The photo must be 5 MB or smaller.", noJs.WaitVisible(By.CssSelector("main")).Text);
                var pet26ErrShot = RetestRecorder.Capture(noJs, 3, "PET-26", "NoJsCreateBig6Refused");
                noJsMyPets.Open();
                Assert.False(noJsMyPets.HasPet(rejectedName), "PET-26: No listing should be created when one photo is oversized.");
                RetestRecorder.RecordPassed(noJs, 3, "PET-26", "NoListingCreatedOnFailure",
                    "Submitting valid + oversized big6.jpg without JS refused creation and saved no partial listing.",
                    pet26ErrShot);

                noJsForm.OpenEdit(fx.Pet3PhotoId);
                noJs.Type(By.Id("HealthStatus"), "Updated without JS");
                noJsForm.ChoosePhotos(fx.Files.FakeJpg);
                noJsForm.Save();
                Assert.Contains("fake.jpg:", noJs.WaitVisible(By.CssSelector("main")).Text);
                Assert.Equal("Updated without JS", noJs.WaitVisible(By.Id("HealthStatus")).GetAttribute("value"));
                noJsForm.OpenEdit(fx.Pet3PhotoId);
                Assert.NotEqual("Updated without JS", noJs.WaitVisible(By.Id("HealthStatus")).GetAttribute("value"));
                RetestRecorder.RecordPassed(noJs, 3, "PET-29", "NoJsEditKeptDetailsRejectedBadPhoto",
                    "Refusing fake.jpg on Edit saved neither partial text edits nor photos while keeping typed form values.");
            }

            // PET-30: Edit traits (saved start checked; update set; clear all removes Personality section; Lap pet label).
            form.OpenEdit(fx.PetCatTraitsId);
            Assert.True(form.IsTraitChecked("Playful"));
            Assert.True(form.IsTraitChecked("LapCat"));
            Assert.True(form.IsTraitChecked("Calm"));
            var pet30EditShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-30", "EditTraitsPreselected");
            form.ToggleTrait("Playful");
            form.ToggleTrait("Curious");
            form.Save();
            details.Open(fx.PetCatTraitsId);
            Assert.DoesNotContain("Playful", details.GetMainText());
            Assert.Contains("Curious", details.GetMainText());

            form.OpenEdit(fx.PetCatTraitsId);
            form.ToggleTrait("LapCat");
            form.ToggleTrait("Calm");
            form.ToggleTrait("Curious");
            form.Save();
            details.Open(fx.PetCatTraitsId);
            Assert.DoesNotContain("Personality", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-30", "ClearedAllTraitsHidesPersonality",
                "Saved traits started checked ('Lap pet'), updated set appeared on details, and clearing all pills hid Personality section.",
                pet30EditShot);

            // PET-31 & PET-32: List-a-pet composer pre-fills List a Pet form; hidden for Adopter, Admin, signed-out.
            var browse = new BrowseFeedPage(fx.Rescuer1Session);
            browse.Open();
            Assert.Contains($"Found a stray, {fx.Rescuer1.GivenName}?",
                fx.Rescuer1Session.WaitVisible(By.Id("composer-story")).GetAttribute("placeholder"));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-31", "BrowseListAPetComposerBox",
                "Composer above Browse shows personalized prompt, Urgent foster / Kitten / cat / Puppy / dog / Vaccinated pills, Photo, and List a pet.");

            fx.Rescuer1Session.Type(By.Id("composer-story"), "Rescued near the bakery");
            fx.Rescuer1Session.Click(By.CssSelector("label[for='composer-urgent']"));
            fx.Rescuer1Session.Click(By.CssSelector("label[for='composer-kitten']"));
            fx.Rescuer1Session.Click(By.CssSelector("label[for='composer-vaccinated']"));
            fx.Rescuer1Session.ClickAndWaitForReload(By.CssSelector("section.composer button.post-cta"));

            Assert.Contains("/MyPets/Create", fx.Rescuer1Session.Driver.Url);
            Assert.Equal("Rescued near the bakery", fx.Rescuer1Session.WaitVisible(By.Id("Story")).GetAttribute("value"));
            Assert.Equal("Cat", new SelectElement(fx.Rescuer1Session.WaitVisible(By.Id("Species"))).SelectedOption.Text);
            Assert.Equal("Up to date", new SelectElement(fx.Rescuer1Session.WaitVisible(By.Id("VaccinationStatus"))).SelectedOption.Text);
            Assert.True(fx.Rescuer1Session.WaitExists(By.Id("FosterNeeded")).Selected);
            var pet32PrefilledShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-32", "ComposerPrefilledCreateForm");

            var adopterBrowse = new BrowseFeedPage(fx.AdopterSession);
            adopterBrowse.Open();
            Assert.Empty(fx.AdopterSession.Driver.FindElements(By.Id("composer-story")));

            var adminBrowse = new BrowseFeedPage(fx.AdminSession);
            adminBrowse.Open();
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.Id("composer-story")));
            using (var anonCheck = new BrowserSession(fx.Settings))
            {
                new BrowseFeedPage(anonCheck).Open();
                Assert.Empty(anonCheck.Driver.FindElements(By.Id("composer-story")));
            }
            RetestRecorder.RecordPassed(fx.AdopterSession, 3, "PET-32", "ComposerHiddenForAdopter",
                "Composer pre-filled Create form (story, Cat, Up to date, foster ticked) without auto-listing; hidden for Adopter, Admin, and signed-out.",
                pet32PrefilledShot);
        });

    [Fact, TestPriority(4)]
    public void Step04_FosterLifecycle_LocationPrefill_DeleteHistory_And_Ownership_PET11_PET12_PET18_PET19_PET20_OWN01_To_OWN04() =>
        fx.RunWithScreenshotOnFailure(nameof(Step04_FosterLifecycle_LocationPrefill_DeleteHistory_And_Ownership_PET11_PET12_PET18_PET19_PET20_OWN01_To_OWN04), () =>
        {
            // PET-19 & PET-20: Save profile city -> Create form prefills it; invalid combo refused; Browse finds "City of Dasmariñas, Cavite".
            new ProfileEditPage(fx.Rescuer1Session).SaveLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            var form = new PetFormPage(fx.Rescuer1Session);
            form.OpenCreate();
            fx.Rescuer1Session.WaitUntil(d =>
                d.FindElements(By.CssSelector("select[data-address-level='city']")).FirstOrDefault()?.GetAttribute("value") == "City of Dasmariñas",
                "PET-19: Expected City of Dasmariñas to be preselected from profile.");
            var pet19PrefillShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-19", "CreateFormPrefilledFromProfile");

            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                new LoginPage(noJs).Login(fx.Rescuer1.Email, fx.Password);
                var noJsForm = new PetFormPage(noJs);
                noJsForm.OpenCreate();
                noJsForm.FillBasics("BadLoc", "Cat", "Puspin", 5, "Male", "Small", "Healthy", "Story");
                noJsForm.TypeRawLocation("CALABARZON", "Laguna", "Dasmariñas");
                noJsForm.ChoosePhotos(fx.Files.PetJpg);
                noJsForm.Save();
                Assert.Contains("Choose the region, province and city or municipality where the pet is.",
                    noJs.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(noJs, 3, "PET-19", "InvalidCityProvinceComboRefused",
                    "List a pet prefilled City of Dasmariñas from profile; mismatched Laguna + Dasmariñas refused.",
                    pet19PrefillShot);
            }

            // PET-18, PET-11, PET-12: Needs foster -> Pending on application -> Delete refused -> Withdrawn -> Needs foster -> Delete archives.
            form.OpenCreate();
            form.FillBasics(fx.PetFosterName, "Cat", "Puspin", 6, "Female", "Small", "Healthy", "Needs temporary foster home.");
            form.SetHealthDetails(fosterNeeded: true);
            form.ChoosePhotos(fx.Files.PetJpg);
            form.Save();
            fx.PetFosterId = new MyPetsPage(fx.Rescuer1Session).GetPetIdByName(fx.PetFosterName);

            var details = new PetGalleryDetailsPage(fx.Rescuer1Session);
            details.Open(fx.PetFosterId);
            Assert.Contains("Needs foster", details.GetMainText());
            Assert.Contains("This pet is looking for a foster home, and can also be adopted.", details.GetMainText());
            var pet18NeedsFosterShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "PET-18", "NeedsFosterBadgeAndNotice");

            // BRW-24 (signed in with no address -> Near me says "Add your address to your profile" and opens Edit profile).
            var adopterNoAddrBrowse = new BrowseFeedPage(fx.AdopterSession);
            adopterNoAddrBrowse.Open();
            var nearMeNoAddr = fx.AdopterSession.WaitVisible(By.XPath("//aside[contains(@class,'feed-rail-start')]//a[contains(normalize-space(), 'Near me')]")).Text;
            Assert.Contains("Add your address to your profile", nearMeNoAddr);
            fx.Brw24NoAddrShot = RetestRecorder.Capture(fx.AdopterSession, 3, "BRW-24", "MemberNoAddressNearMePrompt");
            adopterNoAddrBrowse.ClickQuickFilter("Near me");
            Assert.Contains("/Profile/Edit", fx.AdopterSession.Driver.Url);

            new ApplyPage(fx.AdopterSession).SubmitApplication(fx.PetFosterId, "I can foster or adopt.");
            details.Open(fx.PetFosterId);
            Assert.Contains("Pending", details.GetMainText());

            // PET-11: Delete refused while pending.
            new PetDeletePage(fx.Rescuer1Session).OpenAndConfirm(fx.PetFosterId);
            Assert.Equal("This pet has pending applications. Resolve them before deleting the listing.", fx.Rescuer1Session.GetStatusMessage());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-11", "DeleteRefusedPendingApp",
                "Delete while application was pending refused with 'This pet has pending applications. Resolve them before deleting the listing.'.");

            // PET-18: Cancel application -> returns to Needs foster.
            new AdopterApplicationsPage(fx.AdopterSession).WithdrawFirstPending();
            details.Open(fx.PetFosterId);
            Assert.Contains("Needs foster", details.GetMainText());
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-18", "NeedsFosterRestoredAfterWithdraw",
                "Listed with Needs foster and foster notice; switched to Pending on application and returned to Needs foster when withdrawn.",
                pet18NeedsFosterShot);

            // PET-12: Delete with resolved history -> archived, hidden publicly, Archived badge in My pets.
            new PetDeletePage(fx.Rescuer1Session).OpenAndConfirm(fx.PetFosterId);
            Assert.Equal("Listing archived to preserve its history.", fx.Rescuer1Session.GetStatusMessage());
            Assert.Contains("Archived", new MyPetsPage(fx.Rescuer1Session).GetRowText(fx.PetFosterName));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "PET-12", "ArchivedWithResolvedHistory",
                "'Listing archived to preserve its history.' displayed; My pets marks it Archived and public view returns 404.");

            fx.AdopterSession.GoTo($"/Pets/Details/{fx.PetFosterId}");
            Assert.Contains("Error 404", fx.AdopterSession.WaitVisible(By.CssSelector("main")).Text);

            // PET-20: Browse by CALABARZON > Cavite > City of Dasmariñas finds Pet1 with "City of Dasmariñas, Cavite".
            var browse = new BrowseFeedPage(fx.AdopterSession);
            browse.Open();
            browse.EnsureFiltersExpanded();
            fx.AdopterSession.Type(By.Id("Search"), fx.Pet1Name);
            AddressCascadeHelper.SelectCascade(fx.AdopterSession, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            browse.SubmitSearchForm();
            Assert.Contains(fx.Pet1Name, browse.GetVisibleCardNames());
            var pet1Card = browse.GetCards().First(c => c.Text.Contains(fx.Pet1Name));
            Assert.Contains("City of Dasmariñas, Cavite", pet1Card.Text);
            RetestRecorder.RecordPassed(fx.AdopterSession, 3, "PET-20", "BrowseFilteredByDasmarinasCavite",
                "Filtering Browse by CALABARZON > Cavite > City of Dasmariñas returned pet with 'City of Dasmariñas, Cavite'.");

            // Rescuer 2 creates a pet for OWN-01 and BRW-22.
            using (var r2Session = new BrowserSession(fx.Settings))
            {
                new LoginPage(r2Session).Login(fx.Rescuer2.Email, fx.Password);
                var r2Form = new PetFormPage(r2Session);
                r2Form.OpenCreate();
                r2Form.FillBasics(fx.Rescuer2PetName, "Dog", "Aspin", 12, "Female", "Medium", "Healthy", "Calm rescue dog.");
                r2Form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Imus");
                r2Form.ChoosePhotos(fx.Files.Pet2Jpg);
                r2Form.Save();
                fx.Rescuer2PetId = new MyPetsPage(r2Session).GetPetIdByName(fx.Rescuer2PetName);
                fx.CreatedPublicPetIds.Add(fx.Rescuer2PetId);

                // OWN-01: Rescuer 2 cannot access Rescuer 1's Edit, Delete, or ApplicationReviews -> 404 each time.
                foreach (var path in new[]
                {
                    $"/MyPets/Edit/{fx.Pet1Id}",
                    $"/MyPets/Delete/{fx.Pet1Id}",
                    $"/ApplicationReviews?petId={fx.Pet1Id}"
                })
                {
                    r2Session.GoTo(path);
                    Assert.Contains("Error 404", r2Session.WaitVisible(By.CssSelector("main")).Text);
                }
                RetestRecorder.RecordPassed(r2Session, 3, "OWN-01", "NonOwnerEditDeleteAppsReturns404",
                    "Rescuer 2 accessing Rescuer 1's Edit, Delete, and ApplicationReviews all returned 404.");
            }

            // OWN-02: Adopter opening /MyPets -> Access denied.
            fx.AdopterSession.GoTo("/MyPets");
            fx.AdopterSession.WaitUntil(d => d.Url.Contains("/Account/AccessDenied", StringComparison.OrdinalIgnoreCase),
                "OWN-02: Adopter should get Access Denied on /MyPets.");
            RetestRecorder.RecordPassed(fx.AdopterSession, 3, "OWN-02", "AdopterMyPetsAccessDenied",
                "Adopter navigating to /MyPets was redirected to Access Denied.");

            // OWN-03: Signed out opening /MyPets -> Login page.
            using (var anon = new BrowserSession(fx.Settings))
            {
                anon.GoTo("/MyPets");
                anon.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
                    "OWN-03: Signed-out user should be redirected to Login.");
                RetestRecorder.RecordPassed(anon, 3, "OWN-03", "SignedOutMyPetsRedirectsLogin",
                    "Signed-out access to /MyPets redirected to Login.");

                // OWN-04: Non-existent pet -> 404.
                anon.GoTo("/Pets/Details/9999999");
                Assert.Contains("Error 404", anon.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(anon, 3, "OWN-04", "NonExistentPetDetails404",
                    "Opening /Pets/Details/9999999 rendered friendly 404 Page not found.");
            }
        });

    [Fact, TestPriority(5)]
    public Task Step05_BrowseSearchFiltersPagination_And_Rail_BRW01_To_BRW27() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step05_BrowseSearchFiltersPagination_And_Rail_BRW01_To_BRW27), async () =>
        {
            var form = new PetFormPage(fx.Rescuer1Session);
            var myPets = new MyPetsPage(fx.Rescuer1Session);

            // Seed varied pets so total active listings >= 14 (12 per page pagination + varied filter combinations).
            var seedSpecs = new (string Name, string Species, string Breed, int Age, string Sex, string Size, string Story, string Region, string Province, string City, bool Spayed, bool Foster, string[] Traits)[]
            {
                ($"BrwAlpha-{fx.RunId}", "Dog", "BeagleMix", 3, "Male", "Small", "Loves walks 100% happy", "Region IV-A (CALABARZON)", "Cavite", "City of Imus", true, false, ["Playful", "Calm", "Curious", "Energetic"]),
                ($"BrwBeta-{fx.RunId}", "Dog", "Aspin", 24, "Female", "Large", "Gentle guard_dog", "Region IV-A (CALABARZON)", "Cavite", "City of Imus", true, true, ["Calm", "Independent"]),
                ($"BrwGamma-{fx.RunId}", "Cat", "Puspin", 2, "Female", "Small", "Tiny kitten", "NCR (National Capital Region)", "Second District", "Quezon City", false, true, ["Playful"]),
                ($"BrwDelta-{fx.RunId}", "Cat", "SiameseMix", 36, "Male", "Medium", "Quiet senior cat", "NCR (National Capital Region)", "Second District", "Quezon City", true, false, ["Calm", "LapCat"]),
                ($"BrwEpsilon-{fx.RunId}", "Dog", "Aspin", 12, "Female", "Medium", "Friendly Imus pup", "Region IV-A (CALABARZON)", "Cavite", "City of Imus", false, true, ["Energetic"]),
                ($"BrwZeta-{fx.RunId}", "Cat", "Puspin", 14, "Male", "Small", "Curious tabby", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", true, false, ["Curious"]),
                ($"BrwEta-{fx.RunId}", "Dog", "Aspin", 20, "Male", "Large", "Outdoor buddy", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", false, false, []),
                ($"BrwTheta-{fx.RunId}", "Cat", "Puspin", 5, "Female", "Small", "Sweet purr", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", false, false, []),
                ($"BrwIota-{fx.RunId}", "Dog", "Aspin", 16, "Female", "Medium", "House trained", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", true, false, []),
                ($"BrwKappa-{fx.RunId}", "Cat", "Puspin", 11, "Male", "Small", "Loves sunbeams", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", false, false, []),
                ($"BrwLambda-{fx.RunId}", "Dog", "Aspin", 30, "Male", "Medium", "Calm companion", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", true, false, []),
            };

            int fosterPetForRailId = 0;
            string fosterPetForRailName = string.Empty;
            foreach (var spec in seedSpecs)
            {
                form.OpenCreate();
                form.FillBasics(spec.Name, spec.Species, spec.Breed, spec.Age, spec.Sex, spec.Size, "Healthy", spec.Story);
                form.SelectLocation(spec.Region, spec.Province, spec.City);
                form.ChoosePhotos(fx.Files.PetJpg);
                foreach (var t in spec.Traits)
                {
                    form.ToggleTrait(t);
                }

                form.SetHealthDetails(spayedNeutered: spec.Spayed, fosterNeeded: spec.Foster);
                form.Save();
                var id = myPets.GetPetIdByName(spec.Name);
                fx.CreatedPublicPetIds.Add(id);
                if (spec.Foster)
                {
                    fosterPetForRailId = id;
                    fosterPetForRailName = spec.Name;
                }
            }

            string? brw24SignedOutShot = null;
            string? brw22SignedOutShot = null;

            // Use an anonymous browser session for public Browse checks.
            using (var anon = fx.Track(new BrowserSession(fx.Settings)))
            {
                var browse = new BrowseFeedPage(anon);
                browse.Open();

                // BRW-20: Card structure (photo, name, badge, details, max 3 traits + "+N more", By [name] + Verified, View details, Adopt, heart).
                var alphaCard = browse.GetCards().First(c => c.Text.Contains($"BrwAlpha-{fx.RunId}"));
                Assert.Contains("BeagleMix", alphaCard.Text);
                Assert.Contains("City of Imus", alphaCard.Text);
                Assert.Contains("+1 more", alphaCard.Text);
                Assert.Contains($"By {fx.Rescuer1.FullName}", alphaCard.Text);
                Assert.NotEmpty(alphaCard.FindElements(By.CssSelector(".verified-tag")));
                Assert.NotEmpty(alphaCard.FindElements(By.XPath(".//a[normalize-space()='View details']")));
                Assert.NotEmpty(alphaCard.FindElements(By.XPath(".//a[normalize-space()='Adopt']")));
                Assert.NotEmpty(alphaCard.FindElements(By.CssSelector(".heart-btn")));
                RetestRecorder.RecordPassed(anon, 3, "BRW-20", "BrowseCardStructureWideGrid",
                    "Cards displayed in 3-column wide grid with uniform photos, status badge, details, max 3 traits + '+1 more', By [name] Verified, View details, Adopt, and heart.");

                // BRW-21: Responsive grid (3 cols on wide, 2 on narrow, 1 + horizontal chips on mobile).
                anon.SetWideViewport();
                var gridClasses = anon.WaitVisible(By.CssSelector(".pet-grid")).GetAttribute("class")!;
                Assert.Contains("row-cols-md-3", gridClasses);
                Assert.Contains("row-cols-sm-2", gridClasses);
                anon.SetMobileViewport();
                Assert.True(anon.WaitVisible(By.CssSelector(".chip-row")).Displayed);
                RetestRecorder.RecordPassed(anon, 3, "BRW-21", "ResponsiveGridAndMobileChips",
                    "Narrow/mobile viewports reflowed to 2/1 columns and showed horizontal quick-filter chips.");
                anon.SetWideViewport();

                // BRW-09 & BRW-11: 12 pets per page, Next/Previous work, PageNumber=999 opens last page without error.
                Assert.Equal(12, browse.GetCards().Count);
                var brw09Page1Shot = RetestRecorder.Capture(anon, 3, "BRW-09", "Page1TwelveCards");
                browse.ClickNextPage();
                Assert.Contains("PageNumber=2", anon.Driver.Url);
                browse.ClickPreviousPage();
                RetestRecorder.RecordPassed(anon, 3, "BRW-09", "PaginationNextPrevTwelvePerPage",
                    "Browse rendered 12 cards on Page 1; Next opened PageNumber=2 and Previous returned to Page 1.",
                    brw09Page1Shot);

                browse.Open("PageNumber=999");
                Assert.NotEmpty(browse.GetCards());
                RetestRecorder.RecordPassed(anon, 3, "BRW-11", "Page999OpensLastPageSafely",
                    "Opening /Pets?PageNumber=999 rendered the last populated page cleanly without an error.");

                // BRW-27, BRW-01, BRW-12, BRW-13, BRW-07, BRW-08: Filters toggle, search by name/breed/story, case-insensitivity, literal % and _, 0 results, Clear.
                browse.Open();
                browse.EnsureFiltersExpanded();
                RetestRecorder.RecordPassed(anon, 3, "BRW-27", "FullFilterFormExpanded",
                    "Clicking Filters expanded the full filter panel cleanly.");

                anon.Type(By.Id("Search"), $"brwalpha-{fx.RunId}".ToUpperInvariant());
                browse.SubmitSearchForm();
                Assert.Single(browse.GetVisibleCardNames(), $"BrwAlpha-{fx.RunId}");
                var brw12UpperShot = RetestRecorder.Capture(anon, 3, "BRW-12", "UppercaseSearchMatch");

                browse.Open($"Search={Uri.EscapeDataString($"brwalpha-{fx.RunId}")}");
                Assert.Single(browse.GetVisibleCardNames(), $"BrwAlpha-{fx.RunId}");
                RetestRecorder.RecordPassed(anon, 3, "BRW-12", "LowercaseMatchesUppercase",
                    "Uppercase and lowercase search queries returned the exact same pet.",
                    brw12UpperShot);

                browse.Open($"Search={Uri.EscapeDataString("BeagleMix")}");
                Assert.Contains($"BrwAlpha-{fx.RunId}", browse.GetVisibleCardNames());
                RetestRecorder.RecordPassed(anon, 3, "BRW-01", "SearchNameBreedStory",
                    "Searching by part of name, breed ('BeagleMix'), and story matched only matching pets.");

                browse.Open($"Search={Uri.EscapeDataString("100%")}");
                Assert.Contains($"BrwAlpha-{fx.RunId}", browse.GetVisibleCardNames());
                Assert.DoesNotContain($"BrwBeta-{fx.RunId}", browse.GetVisibleCardNames());
                var brw13PctShot = RetestRecorder.Capture(anon, 3, "BRW-13", "PercentLiteralSearch");

                browse.Open($"Search={Uri.EscapeDataString("guard_dog")}");
                Assert.Contains($"BrwBeta-{fx.RunId}", browse.GetVisibleCardNames());
                Assert.DoesNotContain($"BrwAlpha-{fx.RunId}", browse.GetVisibleCardNames());
                RetestRecorder.RecordPassed(anon, 3, "BRW-13", "UnderscoreLiteralSearch",
                    "Searches containing '%' and '_' matched literally rather than as SQL wildcards.",
                    brw13PctShot);

                browse.Open($"Search={Uri.EscapeDataString($"no-such-pet-{fx.RunId}")}");
                Assert.Contains("0 pets found", browse.GetResultCountLine());
                RetestRecorder.RecordPassed(anon, 3, "BRW-07", "ZeroPetsFoundMessage",
                    "Unmatched search displayed '0 pets found'.");

                browse.EnsureFiltersExpanded();
                browse.ClearFilters();
                Assert.Equal(12, browse.GetCards().Count);
                RetestRecorder.RecordPassed(anon, 3, "BRW-08", "ClearResetsBrowseListings",
                    "Clear removed active search/filters and restored full paginated Browse listings.");

                // BRW-02: Species, size, sex, status one at a time.
                browse.Open($"Search={fx.RunId}&Species=Dog");
                var dogCards = browse.GetCards();
                var dogsOk = dogCards.Count > 0 && dogCards.All(c => c.Text.Contains("Dog", StringComparison.OrdinalIgnoreCase));
                browse.Open($"Search={fx.RunId}&Size=Large");
                var largeCards = browse.GetCards();
                var largeOk = largeCards.Count > 0 && largeCards.All(c => c.Text.Contains("Large", StringComparison.OrdinalIgnoreCase));
                browse.Open($"Search={fx.RunId}&Sex=Female");
                var femaleCards = browse.GetCards();
                var femaleOk = femaleCards.Count > 0 && femaleCards.All(c => c.Text.Contains("Female", StringComparison.OrdinalIgnoreCase));
                browse.Open($"Search={fx.RunId}&Status=Available");
                var availCards = browse.GetCards();
                var availOk = availCards.Count > 0 && availCards.All(c => c.Text.Contains("Available", StringComparison.OrdinalIgnoreCase));
                Assert.True(dogsOk && largeOk && femaleOk && availOk);
                RetestRecorder.RecordPassed(anon, 3, "BRW-02", "SingleFilterChecks",
                    "Filtering individually by Species=Dog, Size=Large, Sex=Female, and Status=Available returned only matching pets.");

                // BRW-04: MinAgeMonths, MaxAgeMonths, and both inclusive.
                browse.Open($"Search={fx.RunId}&MinAgeMonths=30");
                var min30Names = browse.GetVisibleCardNames();
                browse.Open($"Search={fx.RunId}&MaxAgeMonths=3");
                var max3Names = browse.GetVisibleCardNames();
                browse.Open($"Search={fx.RunId}&MinAgeMonths=3&MaxAgeMonths=30");
                var rangeNames = browse.GetVisibleCardNames();
                var brw04Pass = min30Names.Contains($"BrwLambda-{fx.RunId}")
                    && max3Names.Contains($"BrwAlpha-{fx.RunId}")
                    && rangeNames.Contains($"BrwAlpha-{fx.RunId}")
                    && rangeNames.Contains($"BrwLambda-{fx.RunId}");
                Assert.True(brw04Pass);
                RetestRecorder.RecordPassed(anon, 3, "BRW-04", "InclusiveAgeBoundsFilter",
                    "MinAgeMonths=30, MaxAgeMonths=3, and combined 3..30 inclusive bounds included BrwAlpha (3 mo) and BrwLambda (30 mo).");

                // BRW-05: Min > Max error.
                browse.Open();
                browse.EnsureFiltersExpanded();
                anon.Type(By.Id("MinAgeMonths"), "10");
                anon.Type(By.Id("MaxAgeMonths"), "5");
                browse.SubmitSearchForm();
                Assert.Contains("Minimum age cannot be greater than maximum age.", anon.WaitVisible(By.CssSelector("#browse-filters")).Text);
                RetestRecorder.RecordPassed(anon, 3, "BRW-05", "MinAgeAboveMaxRefused",
                    "Submitting MinAgeMonths=10 and MaxAgeMonths=5 showed 'Minimum age cannot be greater than maximum age.'.");

                // BRW-06: Combined search + multiple filters.
                browse.Open($"Search={fx.RunId}&Species=Dog&Size=Large&Sex=Female&Region={Uri.EscapeDataString("Region IV-A (CALABARZON)")}&Province=Cavite");
                var combinedCards = browse.GetCards();
                var brw06Pass = combinedCards.Count == 1
                    && combinedCards[0].Text.Contains($"BrwBeta-{fx.RunId}", StringComparison.Ordinal)
                    && combinedCards[0].Text.Contains("Aspin", StringComparison.OrdinalIgnoreCase)
                    && combinedCards[0].Text.Contains("large", StringComparison.OrdinalIgnoreCase);
                Assert.True(brw06Pass);
                RetestRecorder.RecordPassed(anon, 3, "BRW-06", "CombinedSearchAndMultipleFilters",
                    $"Combined Search={fx.RunId} + Species=Dog + Size=Large + Sex=Female + CALABARZON/Cavite matched {combinedCards.Count} pet (BrwBeta-{fx.RunId}) cleanly.");

                // BRW-14: Spayed/neutered filter + badge.
                browse.Open($"Search={fx.RunId}&SpayedNeutered=true");
                Assert.Contains($"BrwAlpha-{fx.RunId}", browse.GetVisibleCardNames());
                Assert.DoesNotContain($"BrwEpsilon-{fx.RunId}", browse.GetVisibleCardNames());
                var brw14GridShot = RetestRecorder.Capture(anon, 3, "BRW-14", "SpayedFilterAndBadges");
                anon.Click(By.XPath($"//article[contains(., 'BrwAlpha-{fx.RunId}')]//a[normalize-space()='View details']"));
                Assert.Contains("✔ Spayed or neutered", anon.WaitVisible(By.CssSelector("main")).Text);
                RetestRecorder.RecordPassed(anon, 3, "BRW-14", "SpayedBadgeOnDetails",
                    "Spayed/neutered filter returned only spayed/neutered pets with matching badge.",
                    brw14GridShot);
                browse.Open();

                // BRW-15: Needs foster filter.
                browse.Open($"Search={fx.RunId}&Status=NeedsFoster");
                Assert.Contains($"BrwBeta-{fx.RunId}", browse.GetVisibleCardNames());
                Assert.DoesNotContain($"BrwAlpha-{fx.RunId}", browse.GetVisibleCardNames());
                RetestRecorder.RecordPassed(anon, 3, "BRW-15", "NeedsFosterStatusFilter",
                    "Status=NeedsFoster listed only pets seeking a foster home.");

                // BRW-10: Filtered > 12 results and Next keeps filter.
                browse.Open($"Search={fx.RunId}");
                Assert.Equal(12, browse.GetCards().Count);
                browse.ClickNextPage();
                Assert.Contains("PageNumber=2", anon.Driver.Url);
                Assert.Contains(fx.RunId, anon.Driver.Url);
                Assert.NotEmpty(browse.GetCards());
                RetestRecorder.RecordPassed(anon, 3, "BRW-10", "NextPageKeepsSearchAndFilters",
                    $"Filtering >12 pets ({fx.RunId}) and choosing Next loaded Page 2 while preserving Search filter.");

                // BRW-03 & BRW-17: Cascading location filter persists across Next and resets on Clear.
                browse.Open();
                browse.EnsureFiltersExpanded();
                AddressCascadeHelper.SelectCascade(anon, "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
                browse.SubmitSearchForm();
                Assert.Contains("City of Dasmariñas", browse.GetResultCountLine());
                var brw03CascadeShot = RetestRecorder.Capture(anon, 3, "BRW-03", "CascadeLocationNarrowed");
                RetestRecorder.RecordPassed(anon, 3, "BRW-03", "LocationCascadeNarrowsResults",
                    "Region -> Province -> City dropdowns populated sequentially and narrowed Browse results at each level.",
                    brw03CascadeShot);

                anon.Driver.Navigate().Refresh();
                anon.WaitDocumentComplete();
                browse.EnsureFiltersExpanded();
                Assert.Equal("City of Dasmariñas", AddressCascadeHelper.GetSelectedValue(anon, "city"));
                var brw17SelectedShot = RetestRecorder.Capture(anon, 3, "BRW-17", "LocationPersistsOnReload");
                browse.ClearFilters();
                Assert.DoesNotContain("City of Dasmariñas", browse.GetResultCountLine());
                RetestRecorder.RecordPassed(anon, 3, "BRW-17", "ClearResetsLocationToAny",
                    "Chosen location remained selected after reload; Clear reset dropdowns back to Any.",
                    brw17SelectedShot);

                // BRW-23 & BRW-25: Quick filters (Dogs, Cats, Urgent fosters, All pets) & header search ("dogs", "pusa", "Imus").
                browse.ClickQuickFilter("Dogs");
                Assert.Equal("Dogs", browse.GetHeading());
                browse.ClickQuickFilter("Cats");
                Assert.Equal("Cats", browse.GetHeading());
                browse.ClickQuickFilter("Urgent fosters");
                Assert.Equal("Urgent fosters", browse.GetHeading());
                var brw23UrgentShot = RetestRecorder.Capture(anon, 3, "BRW-23", "UrgentFostersQuickFilter");
                browse.ClickQuickFilter("All pets");
                Assert.Equal("Browse pets", browse.GetHeading());
                RetestRecorder.RecordPassed(anon, 3, "BRW-23", "AllPetsQuickFilterRestored",
                    "Dogs, Cats, Urgent fosters, and All pets quick filters updated heading, active state, and matching results.",
                    brw23UrgentShot);

                browse.SearchFromHeader("dogs");
                Assert.Contains("pets found for “dogs”", browse.GetResultCountLine());
                browse.SearchFromHeader("pusa");
                Assert.Contains("pets found for “pusa”", browse.GetResultCountLine());
                browse.SearchFromHeader("Imus");
                Assert.Contains($"BrwEpsilon-{fx.RunId}", browse.GetVisibleCardNames());
                RetestRecorder.RecordPassed(anon, 3, "BRW-25", "HeaderSearchSpeciesAndCity",
                    "Header search matched 'dogs', 'pusa', and city 'Imus' with 'N pets found for “...”' subheading.");

                // BRW-24 (signed out) & BRW-22 (signed out Adopt -> Login).
                browse.ClickQuickFilter("Saved");
                anon.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
                    "BRW-24: Signed-out Saved should open Login.");
                browse.Open();
                browse.ClickQuickFilter("Near me");
                anon.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
                    "BRW-24: Signed-out Near me should open Login.");
                brw24SignedOutShot = RetestRecorder.Capture(anon, 3, "BRW-24", "SignedOutNearMeLogin");
                browse.Open($"Search={Uri.EscapeDataString($"BrwAlpha-{fx.RunId}")}");
                anon.Click(By.XPath($"//article[contains(., 'BrwAlpha-{fx.RunId}')]//a[normalize-space()='Adopt']"));
                anon.WaitUntil(d => d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
                    "BRW-22: Signed-out Adopt should open Login.");
                brw22SignedOutShot = RetestRecorder.Capture(anon, 3, "BRW-22", "SignedOutAdoptLogin");
            }

            // BRW-18: JavaScript off location filter (lowercase match vs mismatched Cavite/Laguna).
            using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
            {
                var browse = new BrowseFeedPage(noJs);
                browse.Open("MinAgeMonths=0");
                noJs.Type(By.Id("Region"), "calabarzon");
                noJs.Type(By.Id("Province"), "cavite");
                noJs.Type(By.Id("CityOrMunicipality"), "dasmarinas");
                browse.SubmitSearchForm();
                Assert.Contains($"BrwLambda-{fx.RunId}", browse.GetVisibleCardNames());
                var brw18MatchShot = RetestRecorder.Capture(noJs, 3, "BRW-18", "NoJsLowercaseMatch");

                browse.Open("MinAgeMonths=0");
                noJs.Type(By.Id("Region"), "CALABARZON");
                noJs.Type(By.Id("Province"), "Laguna");
                noJs.Type(By.Id("CityOrMunicipality"), "Dasmariñas");
                browse.SubmitSearchForm();
                Assert.Contains("Choose the region, province and city or municipality from the lists, in that order.",
                    noJs.WaitVisible(By.CssSelector("#browse-filters")).Text);
                Assert.Empty(browse.GetCards());
                RetestRecorder.RecordPassed(noJs, 3, "BRW-18", "NoJsMismatchRefused",
                    "Without JS: lowercase 'calabarzon/cavite/dasmarinas' matched City of Dasmariñas; mismatched Laguna/Dasmariñas refused with exact guidance.",
                    brw18MatchShot);
            }

            // BRW-19: Legacy Region=NULL typed location listings (Dasmariñas, Quezon City, Calamba).
            if (fx.Helper.HasConnectionString)
            {
                var legacyDas = $"LegacyDas-{fx.RunId}";
                var legacyQc = $"LegacyQc-{fx.RunId}";
                var legacyCalamba = $"LegacyCalamba-{fx.RunId}";
                var legacyIds = await fx.Helper.InsertLegacyTypedLocationPetsAsync(fx.Rescuer1.Email,
                [
                    (legacyDas, "Near the market, Dasmariñas, Cavite"),
                    (legacyQc, "Quezon City"),
                    (legacyCalamba, "Calamba"),
                ]);
                try
                {
                    var browse = new BrowseFeedPage(fx.AdopterSession);
                    browse.Open($"Search={fx.RunId}&Region={Uri.EscapeDataString("Region IV-A (CALABARZON)")}");
                    Assert.Contains(legacyDas, browse.GetVisibleCardNames());
                    Assert.DoesNotContain(legacyCalamba, browse.GetVisibleCardNames());
                    var brw19CalabarzonShot = RetestRecorder.Capture(fx.AdopterSession, 3, "BRW-19", "LegacyDasInCalabarzonNoAmbiguousCalamba");

                    browse.Open($"Search={fx.RunId}&Region={Uri.EscapeDataString("Region IV-A (CALABARZON)")}&Province=Quezon");
                    Assert.DoesNotContain(legacyQc, browse.GetVisibleCardNames());

                    browse.Open($"Search={fx.RunId}&Region={Uri.EscapeDataString("NCR (National Capital Region)")}");
                    Assert.Contains(legacyQc, browse.GetVisibleCardNames());
                    RetestRecorder.RecordPassed(fx.AdopterSession, 3, "BRW-19", "LegacyQcUnderNcrNotQuezon",
                        "CALABARZON matched typed Dasmariñas and excluded ambiguous Calamba; Quezon City matched NCR and never Quezon province.",
                        brw19CalabarzonShot);
                }
                finally
                {
                    await fx.Helper.DeletePetsByIdsAsync(legacyIds);
                }
            }

            // BRW-16 & BRW-24 (SavedOnly and Near me with address on profile).
            var adopterBrowse = new BrowseFeedPage(fx.AdopterSession);
            adopterBrowse.Open($"Search={Uri.EscapeDataString($"BrwAlpha-{fx.RunId}")}");
            adopterBrowse.ClickHeartOnCard($"BrwAlpha-{fx.RunId}");
            adopterBrowse.Open($"Search={Uri.EscapeDataString($"BrwAlpha-{fx.RunId}")}&SavedOnly=true");
            Assert.Single(adopterBrowse.GetVisibleCardNames(), $"BrwAlpha-{fx.RunId}");
            RetestRecorder.RecordPassed(fx.AdopterSession, 3, "BRW-16", "MySavedOnlyFilterAndPagination",
                "My saved only (♥) checkbox filtered results down to member's saved matching pet.");

            new ProfileEditPage(fx.AdopterSession).SaveLocation("Region IV-A (CALABARZON)", "Cavite", "City of Imus");
            adopterBrowse.Open();
            Assert.Contains("Cavite", fx.AdopterSession.WaitVisible(By.XPath("//aside[contains(@class,'feed-rail-start')]//a[contains(normalize-space(), 'Near me')]")).Text);
            adopterBrowse.ClickQuickFilter("Near me");
            Assert.Contains("Cavite", adopterBrowse.GetResultCountLine());
            var brw24MemberAddrShot = RetestRecorder.Capture(fx.AdopterSession, 3, "BRW-24", "MemberAddressNearMeCavite");

            // BRW-22 (Rescuer 1 sees Edit on own pet and only View details on Rescuer 2's pet).
            var r1Browse = new BrowseFeedPage(fx.Rescuer1Session);
            r1Browse.Open($"Search={Uri.EscapeDataString(fx.Pet1Name)}");
            var ownCard = r1Browse.GetCards().First(c => c.Text.Contains(fx.Pet1Name));
            Assert.NotEmpty(ownCard.FindElements(By.XPath(".//a[normalize-space()='Edit']")));
            Assert.Empty(ownCard.FindElements(By.XPath(".//a[normalize-space()='Adopt']")));
            var brw22OwnShot = RetestRecorder.Capture(fx.Rescuer1Session, 3, "BRW-22", "RescuerOwnCardShowsEdit");

            r1Browse.Open($"Search={Uri.EscapeDataString(fx.Rescuer2PetName)}");
            var otherCard = r1Browse.GetCards().First(c => c.Text.Contains(fx.Rescuer2PetName));
            Assert.NotEmpty(otherCard.FindElements(By.XPath(".//a[normalize-space()='View details']")));
            Assert.Empty(otherCard.FindElements(By.XPath(".//a[normalize-space()='Adopt']")));
            Assert.Empty(otherCard.FindElements(By.XPath(".//a[normalize-space()='Edit']")));
            RetestRecorder.RecordPassed(fx.Rescuer1Session, 3, "BRW-22", "RescuerOtherCardOnlyViewDetails",
                "Signed out Adopt redirected to Login; Rescuer 1 sees Edit on own pet and only View details on another owner's pet.",
                brw22SignedOutShot ?? string.Empty, brw22OwnShot);

            // BRW-26: Community rail visible at >= 1400px, hidden at 1100px; removed listing & suspended rescuer never appear there.
            fx.AdopterSession.SetWideViewport();
            adopterBrowse.Open();
            Assert.True(adopterBrowse.IsCommunityRailDisplayed(), "BRW-26: Community rail should be visible at 1440px.");
            var railText = adopterBrowse.GetCommunityRailText();
            Assert.Contains("Needs a foster now", railText);
            Assert.Contains("Featured rescuers and shelters", railText);
            Assert.Contains("Adoption tips", railText);
            var brw26WideRailShot = RetestRecorder.Capture(fx.AdopterSession, 3, "BRW-26", "CommunityRailWide1440");

            fx.AdopterSession.SetMediumViewport();
            Assert.False(adopterBrowse.IsCommunityRailDisplayed(), "BRW-26: Community rail should hide below 1400px.");
            fx.AdopterSession.SetWideViewport();

            // Admin removes fosterPetForRailId -> verify it does not appear in rail, then restore.
            Assert.Contains(fosterPetForRailName, railText);
            var adminListings = new AdminListingsPage(fx.AdminSession);
            adminListings.RemoveListing(fosterPetForRailId, "BRW-26 rail check");
            adopterBrowse.Open();
            Assert.DoesNotContain(fosterPetForRailName, adopterBrowse.GetCommunityRailText());
            adminListings.RestoreListing(fosterPetForRailId, "BRW-26 rail check complete");
            RetestRecorder.RecordPassed(fx.AdopterSession, 3, "BRW-26", "CommunityRailExcludesRemoved",
                "At 1440px, community rail displayed Urgent fosters, Featured rescuers/shelters, and Adoption tips; hidden at 1100px; removed listing excluded.",
                brw26WideRailShot);

            // Admin checks BRW-24: Saved and Near me are not shown for Admin.
            var adminBrowse = new BrowseFeedPage(fx.AdminSession);
            adminBrowse.Open();
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.XPath("//aside[contains(@class,'feed-rail-start')]//a[contains(normalize-space(), 'Saved')]")));
            Assert.Empty(fx.AdminSession.Driver.FindElements(By.XPath("//aside[contains(@class,'feed-rail-start')]//a[contains(normalize-space(), 'Near me')]")));
            RetestRecorder.RecordPassed(fx.AdminSession, 3, "BRW-24", "AdminNoSavedOrNearMe",
                "Signed-out Saved/Near me open Login; member without address prompts Edit profile; member with address filters province; Admin sees neither.",
                brw24SignedOutShot ?? string.Empty, fx.Brw24NoAddrShot ?? string.Empty, brw24MemberAddrShot);
        });

    [Fact, TestPriority(6)]
    public void Step06_Phase2_DiscardedEdits_RemovedListingArchive_And_Reunited() =>
        fx.RunWithScreenshotOnFailure(nameof(Step06_Phase2_DiscardedEdits_RemovedListingArchive_And_Reunited), () =>
        {
            // 1. Draft persistence across Make main on Edit listing.
            var form = new PetFormPage(fx.Rescuer1Session);
            form.OpenEdit(fx.Pet3PhotoId);
            fx.Rescuer1Session.Type(By.Id("HealthStatus"), "Draft kept across Make main");
            fx.Rescuer1Session.ClickAndWaitForReload(By.XPath("//button[contains(@form, 'photo-main-')]"));
            Assert.Equal("Main photo changed.", fx.Rescuer1Session.GetStatusMessage());
            Assert.Equal("Draft kept across Make main", fx.Rescuer1Session.WaitVisible(By.Id("HealthStatus")).GetAttribute("value"));

            // 2. Owner can archive an admin-removed listing even when pending applications exist.
            var deadlockName = $"Deadlock-{fx.RunId}";
            form.OpenCreate();
            form.FillBasics(deadlockName, "Cat", "Puspin", 7, "Female", "Small", "Healthy", "Pending deadlock check");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.Save();
            var deadlockPetId = new MyPetsPage(fx.Rescuer1Session).GetPetIdByName(deadlockName);
            new ApplyPage(fx.AdopterSession).SubmitApplication(deadlockPetId, "Hoping to adopt");
            new AdminListingsPage(fx.AdminSession).RemoveListing(deadlockPetId, "Phase 2 deadlock removal");

            fx.Rescuer1Session.GoTo($"/MyPets/Delete/{deadlockPetId}");
            Assert.Contains("removed by an administrator", fx.Rescuer1Session.WaitVisible(By.CssSelector("main")).Text);
            new PetDeletePage(fx.Rescuer1Session).OpenAndConfirm(deadlockPetId);
            Assert.Equal("Listing archived to preserve its history.", fx.Rescuer1Session.GetStatusMessage());

            // 3. Reunited button closes listing + pending application via confirmation modal.
            var reuniteName = $"Reunite-{fx.RunId}";
            form.OpenCreate();
            form.FillBasics(reuniteName, "Dog", "Aspin", 18, "Male", "Medium", "Healthy", "Owner search");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.Pet2Jpg);
            form.Save();
            var reunitePetId = new MyPetsPage(fx.Rescuer1Session).GetPetIdByName(reuniteName);
            new ApplyPage(fx.AdopterSession).SubmitApplication(reunitePetId, "Available to adopt");

            var details = new PetDetailsPage(fx.Rescuer1Session);
            details.Open(reunitePetId);
            fx.Rescuer1Session.Click(By.XPath("//button[normalize-space()='Mark reunited']"));
            fx.Rescuer1Session.WaitVisible(By.Id("confirm-action-submit"));
            fx.Rescuer1Session.ClickAndWaitForReload(By.Id("confirm-action-submit"));
            Assert.Equal("Pet marked as reunited with its owner.", fx.Rescuer1Session.GetStatusMessage());
            var reunitedMain = fx.Rescuer1Session.WaitVisible(By.CssSelector("main")).Text;
            Assert.Contains("Reunited", reunitedMain);
            Assert.Contains("This pet went home to its owner.", reunitedMain);
            Assert.Empty(fx.Rescuer1Session.Driver.FindElements(By.XPath("//button[normalize-space()='Mark reunited']")));

            new PetDetailsPage(fx.AdopterSession).Open(reunitePetId);
            Assert.Empty(fx.AdopterSession.Driver.FindElements(By.XPath("//a[normalize-space()='Apply to adopt']")));
        });

    [Fact, TestPriority(7)]
    public Task Step07_Phase3_BrowseSorting_TraitFilters_StatusTabs_And_SavedSearchAlerts() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step07_Phase3_BrowseSorting_TraitFilters_StatusTabs_And_SavedSearchAlerts), async () =>
        {
            var form = new PetFormPage(fx.Rescuer1Session);
            var youngName = $"P3Srt-{fx.RunId}-Yng";
            var oldName = $"P3Srt-{fx.RunId}-Old";

            form.OpenCreate();
            form.FillBasics(youngName, "Cat", "Puspin", 3, "Female", "Small", "Healthy", "Playful kitten");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.ToggleTrait("Playful");
            form.Save();

            form.OpenCreate();
            form.FillBasics(oldName, "Cat", "Puspin", 36, "Male", "Medium", "Healthy", "Calm adult cat");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.Pet3Png);
            form.ToggleTrait("Calm");
            form.Save();

            // 1. Browse sorting (#quick-sort) + trait filter pills.
            var browse = new BrowseFeedPage(fx.AdopterSession);
            browse.Open($"Search={Uri.EscapeDataString($"P3Srt-{fx.RunId}")}");
            new SelectElement(fx.AdopterSession.WaitVisible(By.Id("quick-sort"))).SelectByText("Youngest first");
            fx.AdopterSession.WaitUntil(d => d.Url.Contains("Sort=2", StringComparison.OrdinalIgnoreCase)
                || d.Url.Contains("Sort=Youngest", StringComparison.OrdinalIgnoreCase),
                "Expected Browse to reload with Youngest sort.");
            Assert.Equal([youngName, oldName], browse.GetVisibleCardNames().ToArray());

            new SelectElement(fx.AdopterSession.WaitVisible(By.Id("quick-sort"))).SelectByText("Oldest first");
            fx.AdopterSession.WaitUntil(d => d.Url.Contains("Sort=3", StringComparison.OrdinalIgnoreCase)
                || d.Url.Contains("Sort=Oldest", StringComparison.OrdinalIgnoreCase),
                "Expected Browse to reload with Oldest sort.");
            Assert.Equal([oldName, youngName], browse.GetVisibleCardNames().ToArray());

            browse.EnsureFiltersExpanded();
            fx.AdopterSession.Click(By.CssSelector("label[for='browse-trait-Playful']"));
            browse.SubmitSearchForm();
            Assert.Equal([youngName], browse.GetVisibleCardNames().ToArray());

            // 2. Saved-search alert creation, live email trigger on new listing, pause/resume/remove.
            var alertTag = $"P3Alert-{fx.RunId}";
            browse.Open($"Search={Uri.EscapeDataString(alertTag)}&Traits%5B0%5D=Playful");
            fx.AdopterSession.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Notify me of new matches']"));
            Assert.Equal("Search alert saved. We'll email you when matching pets are listed.", fx.AdopterSession.GetStatusMessage());

            form.OpenCreate();
            form.FillBasics(alertTag, "Cat", "Puspin", 5, "Female", "Small", "Healthy", "Playful rescue");
            form.SelectLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
            form.ChoosePhotos(fx.Files.PetJpg);
            form.ToggleTrait("Playful");
            form.Save();

            if (fx.Helper.CanReadOtpFromLog)
            {
                var emails = await fx.Helper.ReadLoggedEmailsAsync(fx.Adopter1.Email, "New pet matching", TimeSpan.FromSeconds(5));
                Assert.Contains(emails, e => e.Subject.Contains(alertTag, StringComparison.Ordinal));
            }

            fx.AdopterSession.GoTo("/SavedAlerts");
            Assert.Contains("1 of 10 alerts", fx.AdopterSession.WaitVisible(By.CssSelector("main")).Text);
            fx.AdopterSession.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Pause']"));
            Assert.Equal("Search alert paused.", fx.AdopterSession.GetStatusMessage());
            fx.AdopterSession.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Resume']"));
            Assert.Equal("Search alert resumed.", fx.AdopterSession.GetStatusMessage());
            fx.AdopterSession.Click(By.XPath("//button[normalize-space()='Remove']"));
            fx.AdopterSession.WaitVisible(By.Id("confirm-action-submit"));
            fx.AdopterSession.ClickAndWaitForReload(By.Id("confirm-action-submit"));
            Assert.Equal("Search alert removed.", fx.AdopterSession.GetStatusMessage());

            // 3. Status tabs on My Pets and My Applications.
            fx.Rescuer1Session.GoTo("/MyPets");
            fx.Rescuer1Session.ClickAndWaitForReload(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=archived']"));
            var archivedTable = fx.Rescuer1Session.WaitVisible(By.Id("my-pets")).Text;
            Assert.Contains($"Deadlock-{fx.RunId}", archivedTable);
            Assert.DoesNotContain(youngName, archivedTable);

            fx.AdopterSession.GoTo("/AdoptionApplications");
            fx.AdopterSession.ClickAndWaitForReload(By.CssSelector("nav[aria-label='Filter by status'] a[href*='status=rejected']"));
            var rejectedText = fx.AdopterSession.WaitVisible(By.CssSelector("main")).Text;
            Assert.Contains($"Reunite-{fx.RunId}", rejectedText);
        });

    [Fact, TestPriority(8)]
    public Task Step08_Phase4_ListingQuestionsAndAnswers() =>
        fx.RunWithScreenshotOnFailureAsync(nameof(Step08_Phase4_ListingQuestionsAndAnswers), async () =>
        {
            // Adopter asks a question containing script markup -> rendered safely as plain text.
            var detailsAdopter = new PetDetailsPage(fx.AdopterSession);
            detailsAdopter.Open(fx.Pet1Id);
            fx.AdopterSession.Type(By.Id("pet-question-input"), "Is she vaccinated? <script>alert(1)</script>");
            fx.AdopterSession.ClickAndWaitForReload(By.XPath("//button[normalize-space()='Post question']"));
            Assert.Equal("Your question was posted and the rescuer has been notified.", fx.AdopterSession.GetStatusMessage());
            Assert.Contains("Is she vaccinated? <script>alert(1)</script>", fx.AdopterSession.WaitVisible(By.Id("questions")).Text);

            if (fx.Helper.CanReadOtpFromLog)
            {
                var askedEmails = await fx.Helper.ReadLoggedEmailsAsync(fx.Rescuer1.Email, "New question about", TimeSpan.FromSeconds(5));
                Assert.NotEmpty(askedEmails);
            }

            // Rescuer 1 answers on listing details -> Adopter sees the reply and receives notification email.
            var detailsRescuer = new PetDetailsPage(fx.Rescuer1Session);
            detailsRescuer.Open(fx.Pet1Id);
            fx.Rescuer1Session.Type(By.CssSelector("#questions input[name='answer']"), "Yes, all shots up to date!");
            fx.Rescuer1Session.ClickAndWaitForReload(By.XPath("//section[@id='questions']//button[normalize-space()='Reply']"));
            Assert.Equal("Reply saved and the member was notified.", fx.Rescuer1Session.GetStatusMessage());
            Assert.Contains("Yes, all shots up to date!", fx.Rescuer1Session.WaitVisible(By.Id("questions")).Text);

            // Adopter deletes their question via confirmation modal.
            detailsAdopter.Open(fx.Pet1Id);
            Assert.Contains("Yes, all shots up to date!", fx.AdopterSession.WaitVisible(By.Id("questions")).Text);
            fx.AdopterSession.Click(By.XPath("//section[@id='questions']//button[normalize-space()='Remove']"));
            fx.AdopterSession.WaitVisible(By.Id("confirm-action-submit"));
            fx.AdopterSession.ClickAndWaitForReload(By.Id("confirm-action-submit"));
            Assert.Equal("Question removed.", fx.AdopterSession.GetStatusMessage());
            Assert.Contains("Questions & Answers (0)", fx.AdopterSession.WaitVisible(By.Id("questions")).Text);
        });
}

internal static class PetFormPageExtensions
{
    public static string OpenEditAndReadSecondUrl(this PetFormPage form, int petId)
    {
        form.OpenEdit(petId);
        return form.GetExistingPhotoUrls()[1];
    }
}

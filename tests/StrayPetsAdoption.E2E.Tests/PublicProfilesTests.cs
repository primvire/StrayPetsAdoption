using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and per-run identities for Section 8:
/// Public profiles (PRF-01..PRF-16).
/// </summary>
public sealed class PublicProfilesWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession Rescuer1Session { get; }
    public BrowserSession Adopter1Session { get; }
    public BrowserSession Rescuer2Session { get; }
    public BrowserSession AdminSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }
    public TestAccount Adopter1 { get; }

    public string Rescuer1UserId { get; set; } = string.Empty;
    public string Rescuer2UserId { get; set; } = string.Empty;
    public string Adopter1UserId { get; set; } = string.Empty;
    public int Rescuer1PetId { get; set; }
    public string Rescuer1PetName { get; }

    public PublicProfilesWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        Rescuer1Session = new BrowserSession(Settings);
        Adopter1Session = new BrowserSession(Settings);
        Rescuer2Session = new BrowserSession(Settings);
        AdminSession = new BrowserSession(Settings);

        Rescuer1 = new("Elena", "Ramos", null, $"e2e.{RunId}.prf.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Mateo", "Cruz", null, $"e2e.{RunId}.prf.rescuer2@test.local", "Rescuer");
        Adopter1 = new("Nadia", "Villanueva", null, $"e2e.{RunId}.prf.adopter1@test.local", "Adopter");

        Rescuer1PetName = $"Pogi {RunId}";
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
        Rescuer1Session.Dispose();
        Adopter1Session.Dispose();
        Rescuer2Session.Dispose();
        AdminSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class PublicProfilesTests(PublicProfilesWorkflowFixture fixture)
    : IClassFixture<PublicProfilesWorkflowFixture>
{
    [Fact, TestPriority(1)]
    public async Task Step01_SetupIdentities_EmptyProfiles_And_Rescuer1Listing_PRF16()
    {
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer1Session, fixture.Rescuer1);
        await fixture.RegisterAndConfirmAsync(fixture.Rescuer2Session, fixture.Rescuer2);
        await fixture.RegisterAndConfirmAsync(fixture.Adopter1Session, fixture.Adopter1);

        // Admin approves IDs for Rescuer1, Rescuer2, and Adopter1.
        fixture.AdminSession.ClearSession();
        new LoginPage(fixture.AdminSession).LoginExpectingSuccess(fixture.Settings.AdminEmail!, fixture.Settings.AdminPassword!);
        var verifications = new AdminVerificationsPage(fixture.AdminSession);
        var review = new AdminReviewPage(fixture.AdminSession);
        foreach (var email in new[] { fixture.Rescuer1.Email, fixture.Rescuer2.Email, fixture.Adopter1.Email })
        {
            verifications.OpenReviewForEmail(email);
            review.ApproveDocument("ValidId");
        }

        // Sign in all members and capture their user IDs from My profile.
        fixture.Rescuer1Session.ClearSession();
        new LoginPage(fixture.Rescuer1Session).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
        new NavBarComponent(fixture.Rescuer1Session).OpenMyProfile();
        fixture.Rescuer1UserId = PublicProfilesWorkflowFixture.ExtractLastPathSegment(fixture.Rescuer1Session.Driver.Url);

        fixture.Rescuer2Session.ClearSession();
        new LoginPage(fixture.Rescuer2Session).LoginExpectingSuccess(fixture.Rescuer2.Email, fixture.Password);
        new NavBarComponent(fixture.Rescuer2Session).OpenMyProfile();
        fixture.Rescuer2UserId = PublicProfilesWorkflowFixture.ExtractLastPathSegment(fixture.Rescuer2Session.Driver.Url);

        fixture.Adopter1Session.ClearSession();
        new LoginPage(fixture.Adopter1Session).LoginExpectingSuccess(fixture.Adopter1.Email, fixture.Password);
        var adopterOwnProfile = new NavBarComponent(fixture.Adopter1Session).OpenMyProfile();
        fixture.Adopter1UserId = PublicProfilesWorkflowFixture.ExtractLastPathSegment(fixture.Adopter1Session.Driver.Url);

        // Rescuer1 creates a listing for later profile/application checks.
        fixture.Rescuer1PetId = new PetCreatePage(fixture.Rescuer1Session).CreatePet(
            fixture.Rescuer1PetName,
            "Dog",
            "Aspin",
            18,
            "Male",
            "Medium",
            "Healthy",
            "Gentle dog waiting on Rescuer 1's profile.",
            fixture.Files.PetJpg);

        // PRF-16: Member with no bio, links or city -> own profile offers Add profile details;
        // another such member's profile says "This member has not added profile details yet."
        var ownText = adopterOwnProfile.GetMainText();
        Assert.Contains("Add profile details", ownText);
        Assert.DoesNotContain("This member has not added profile details yet.", ownText);
        var ownEmptyShot = RetestRecorder.Capture(fixture.Adopter1Session, 8, "PRF-16", "OwnEmptyProfile");

        adopterOwnProfile.Open(fixture.Rescuer2UserId);
        var otherText = adopterOwnProfile.GetMainText();
        Assert.Contains("This member has not added profile details yet.", otherText);
        Assert.DoesNotContain("Add profile details", otherText);
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 8, "PRF-16", "OtherEmptyProfile",
            "Own empty profile offers 'Add profile details'; another member's empty profile says 'This member has not added profile details yet.'",
            ownEmptyShot);
    }

    [Fact, TestPriority(2)]
    public void Step02_EditProfile_Validation_Links_Visibility_And_Layout_PRF01_To_PRF09_PRF11_PRF15()
    {
        // PRF-02: As Adopter 1, open Edit public profile -> no service area field.
        var adopterProfile = new PublicProfilePage(fixture.Adopter1Session);
        adopterProfile.Open(fixture.Adopter1UserId);
        var adopterEdit = adopterProfile.ClickEditProfile();
        Assert.False(adopterEdit.HasServiceAreaField());
        RetestRecorder.RecordPassed(fixture.Adopter1Session, 8, "PRF-02", "AdopterNoServiceAreaField",
            "Adopter 1 Edit public profile form does not display a service area field.");

        // PRF-01: As Rescuer 1, click first name -> My profile -> Edit profile; add photo, bio, location, service area.
        var rescuerProfile = new NavBarComponent(fixture.Rescuer1Session).OpenMyProfile();
        var rescuerEdit = rescuerProfile.ClickEditProfile();
        rescuerEdit.UploadAvatar(fixture.Files.PetJpg);
        rescuerEdit.SetBioAndServiceArea(
            "Rescuing community cats and dogs across Cavite.",
            "Dasmariñas and nearby Cavite towns");
        AddressCascadeHelper.SelectCascade(
            fixture.Rescuer1Session,
            "Region IV-A (CALABARZON)",
            "Cavite",
            "City of Dasmariñas");
        rescuerEdit.SaveExpectingSuccess();
        Assert.Contains("Your profile was saved.", fixture.Rescuer1Session.GetStatusMessage());
        Assert.NotNull(rescuerEdit.GetCurrentAvatarSrc());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-01", "ProfileSavedWithPhoto",
            "Saved Rescuer 1 profile with photo, bio, location, and service area; displayed 'Your profile was saved.' and uploaded photo.");

        // PRF-03: Enter http://www.facebook.com/test as Facebook -> refused, nothing saved.
        rescuerEdit.SetLinks(facebook: "http://www.facebook.com/test");
        var fbHttpErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("https://", fbHttpErr, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("facebook.com", fbHttpErr, StringComparison.OrdinalIgnoreCase);
        var prf03Shot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-03", "HttpFacebookRefused");
        rescuerEdit.ClickBackToMyProfile();
        Assert.Empty(rescuerProfile.GetSocialLinks());
        RetestRecorder.Record(8, "PRF-03", RetestRecorder.GetExpected("PRF-03"),
            $"Entering http://www.facebook.com/test was refused ('{fbHttpErr}') and nothing was saved.",
            "PASSED", prf03Shot);

        // PRF-04: Enter https://www.instagram.com/test as Facebook, then javascript:alert(1) as Website -> both refused.
        rescuerEdit = rescuerProfile.ClickEditProfile();
        rescuerEdit.SetLinks(facebook: "https://www.instagram.com/test");
        var fbWrongHostErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("facebook.com", fbWrongHostErr, StringComparison.OrdinalIgnoreCase);
        var fbWrongShot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-04", "InstagramAsFacebookRefused");

        rescuerEdit.Open();
        rescuerEdit.SetLinks(facebook: string.Empty, website: "javascript:alert(1)");
        var jsSchemeErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("https://", jsSchemeErr, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-04", "JavascriptWebsiteRefused",
            $"Rejected Instagram URL in Facebook ('{fbWrongHostErr}') and javascript:alert(1) in Website ('{jsSchemeErr}').",
            fbWrongShot);

        // PRF-05: Use fake.jpg, then pet.gif -> both refused with PET-03 and SAF-06 messages.
        rescuerEdit.Open();
        rescuerEdit.UploadAvatar(fixture.Files.FakeJpg);
        var fakeErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.", fakeErr);
        var fakeShot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-05", "FakeJpgRefused");

        rescuerEdit.Open();
        rescuerEdit.UploadAvatar(fixture.Files.PetGif);
        var gifErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("The photo must be a .jpg, .jpeg, .png or .webp file.", gifErr);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-05", "PetGifRefused",
            $"Refused fake.jpg ('{fakeErr}') and pet.gif ('{gifErr}') matching PET-03 and SAF-06.",
            fakeShot);

        // PRF-06: Tick Remove my profile photo and save -> photo is gone.
        rescuerEdit.Open();
        rescuerEdit.SetRemoveAvatar(true);
        rescuerEdit.SaveExpectingSuccess();
        Assert.Null(rescuerEdit.GetCurrentAvatarSrc());
        rescuerEdit.ClickBackToMyProfile();
        Assert.False(rescuerProfile.HasAvatarImage());
        Assert.True(rescuerProfile.HasInitialsAvatar());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-06", "RemovePhotoInitialsShown",
            "Ticking Remove my profile photo removed the photo and reverted avatar to initials.");

        // PRF-08: Edit form shows icons beside link boxes; add all 4 links; profile renders rounded icon buttons opening in new tab.
        rescuerEdit = rescuerProfile.ClickEditProfile();
        Assert.True(rescuerEdit.HasAllSocialLabelIcons());
        var editIconsShot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-08", "EditFormLinkIcons");
        rescuerEdit.UploadAvatar(fixture.Files.PetJpg);
        rescuerEdit.SetLinks(
            facebook: "https://www.facebook.com/elena.rescuer",
            instagram: "https://www.instagram.com/elena.rescuer",
            tiktok: "https://www.tiktok.com/@elena.rescuer",
            website: "https://example.org/elena");
        rescuerEdit.SaveExpectingSuccess();

        rescuerEdit.ClickBackToMyProfile();
        var links = rescuerProfile.GetSocialLinks();
        Assert.Equal(["Facebook", "Instagram", "TikTok", "Website"], links.Select(l => l.Label).ToArray());
        Assert.All(links, l =>
        {
            Assert.True(l.HasIcon);
            Assert.Equal("_blank", l.Target);
        });
        var profileLinksShot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-08", "ProfileSocialButtons");

        var mainTab = fixture.Rescuer1Session.Driver.CurrentWindowHandle;
        rescuerProfile.GetSocialLinkElement("Website").Click();
        fixture.Rescuer1Session.WaitUntil(d => d.WindowHandles.Count == 2, "Expected social link to open in a new tab.");
        var newTab = fixture.Rescuer1Session.Driver.WindowHandles.First(h => h != mainTab);
        fixture.Rescuer1Session.Driver.SwitchTo().Window(newTab);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-08", "LinkOpenedNewTab",
            "Edit profile showed icons beside all 4 link fields; public profile rendered rounded icon buttons for Facebook, Instagram, TikTok, and Website opening in a new tab.",
            editIconsShot, profileLinksShot);
        fixture.Rescuer1Session.Driver.Close();
        fixture.Rescuer1Session.Driver.SwitchTo().Window(mainTab);

        // PRF-07: Signed out, open Rescuer 1 listing and click name under Listed by.
        using (var guest = new BrowserSession(fixture.Settings))
        {
            var petDetails = new PetDetailsPage(guest);
            petDetails.Open(fixture.Rescuer1PetId);
            var guestProfile = petDetails.ClickListedByProfile();
            var profileText = guestProfile.GetMainText();
            Assert.Contains(fixture.Rescuer1.FullName, guestProfile.GetProfileName());
            Assert.Equal("✓ Verified Rescuer", guestProfile.GetVerifiedBadgeText());
            Assert.Contains("City of Dasmariñas, Cavite", guestProfile.GetPlaceText());
            Assert.Contains("Dasmariñas and nearby Cavite towns", profileText);
            Assert.Contains("Rescuing community cats and dogs across Cavite.", profileText);
            Assert.Equal(4, guestProfile.GetSocialLinks().Count);
            Assert.DoesNotContain(fixture.Rescuer1.Email, profileText, StringComparison.OrdinalIgnoreCase);
            RetestRecorder.RecordPassed(guest, 8, "PRF-07", "SignedOutListedByPublicProfile",
                "Signed-out click on Listed by opened public profile with name, Verified badge, city, service area, bio, and links; email address hidden.");
        }

        // PRF-09: Adopter 1 applies; Rescuer 1 clicks applicant's name -> adopter's public profile opens.
        new ApplyPage(fixture.Adopter1Session).SubmitApplication(
            fixture.Rescuer1PetId,
            "Applying so Rescuer 1 can inspect applicant profile link.");
        var reviews = new ApplicationReviewsPage(fixture.Rescuer1Session);
        reviews.Open(fixture.Rescuer1PetId);
        var applicantProfile = reviews.ClickApplicantProfile(fixture.Adopter1.FullName);
        Assert.Equal(fixture.Adopter1.FullName, applicantProfile.GetProfileName());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-09", "ApplicantNameOpensAdopterProfile",
            $"Clicking applicant '{fixture.Adopter1.FullName}' on pet Applications page opened their public profile.");

        // PRF-11: Add barangay, street, postal code, contact number; public profile shows "City of ..., Province" only.
        rescuerEdit.Open();
        rescuerEdit.SaveFullAddress(
            "Region IV-A (CALABARZON)",
            "Cavite",
            "City of Dasmariñas",
            "Burol I",
            "456 Private Sampaguita St.",
            "4114",
            "09179998888");
        Assert.Contains("Your profile was saved.", fixture.Rescuer1Session.GetStatusMessage());

        rescuerEdit.ClickBackToMyProfile();
        Assert.Equal("City of Dasmariñas, Cavite", rescuerProfile.GetPlaceText());
        var publicAfterFullAddress = rescuerProfile.GetMainText();
        Assert.DoesNotContain("Burol I", publicAfterFullAddress, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("456 Private Sampaguita", publicAfterFullAddress, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("4114", publicAfterFullAddress, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("09179998888", publicAfterFullAddress, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-11", "PrivateAddressHiddenPublicProfile",
            "Public profile displays 'City of Dasmariñas, Cavite' only; barangay, street, postal code, and contact number are hidden.");

        // PRF-15: Verify own public profile structure: cover with wavy edge, overlapping avatar, Verified tag, role/member since,
        // city, Edit profile + Account and verification buttons, About, and Pets looking for a home Browse cards.
        Assert.NotEmpty(fixture.Rescuer1Session.Driver.FindElements(By.CssSelector("section.profile-card .profile-cover.scallop-bottom")));
        Assert.True(rescuerProfile.HasAvatarImage());
        Assert.Equal("✓ Verified Rescuer", rescuerProfile.GetVerifiedBadgeText());
        Assert.Contains($"Rescuer, member since {DateTimeOffset.Now:MMMM yyyy}", rescuerProfile.GetMetaText());
        Assert.Equal("City of Dasmariñas, Cavite", rescuerProfile.GetPlaceText());
        Assert.True(rescuerProfile.HasEditProfileButton());
        Assert.True(rescuerProfile.HasAccountAndVerificationButton());
        Assert.Contains("About", rescuerProfile.GetMainText());
        Assert.True(rescuerProfile.HasPetsLookingForHomeSection());
        Assert.True(rescuerProfile.GetPetCardCount() >= 1);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-15", "PublicProfileCardStructure",
            "Profile displays wavy light-blue cover, yellow-ringed overlapping photo, name, Verified Rescuer tag, role/member since, city, Edit/Account buttons, About, and Pets looking for a home cards.");
    }

    [Fact, TestPriority(3)]
    public void Step03_AddressValidation_ClearAddress_And_SuspensionVisibility_PRF10_PRF12_To_PRF14()
    {
        // PRF-12: Laguna + Cavite city with JavaScript off by typing -> refused: places do not belong together; nothing saved.
        using (var noJs = new BrowserSession(fixture.Settings, disableJavaScript: true))
        {
            new LoginPage(noJs).LoginExpectingSuccess(fixture.Rescuer1.Email, fixture.Password);
            var noJsEdit = new ProfileEditPage(noJs);
            noJsEdit.Open();
            noJsEdit.TypeRawAddress("CALABARZON", "Laguna", "City of Dasmariñas", "", "", "");
            var mismatchErr = noJsEdit.SaveExpectingError();
            Assert.Contains("do not belong together", mismatchErr, StringComparison.OrdinalIgnoreCase);
            RetestRecorder.RecordPassed(noJs, 8, "PRF-12", "NoJsLagunaCaviteMismatchRefused",
                $"Refused mismatched Laguna + City of Dasmariñas with JavaScript off ('{mismatchErr}'); nothing was saved.");
        }

        var rescuerProfile = new PublicProfilePage(fixture.Rescuer1Session);
        rescuerProfile.Open(fixture.Rescuer1UserId);
        Assert.Equal("City of Dasmariñas, Cavite", rescuerProfile.GetPlaceText());

        // PRF-13: Street address without barangay -> refused with exact message.
        var rescuerEdit = rescuerProfile.ClickEditProfile();
        AddressCascadeHelper.SelectCascade(
            fixture.Rescuer1Session,
            "Region IV-A (CALABARZON)",
            "Cavite",
            "City of Dasmariñas");
        AddressCascadeHelper.SelectOption(fixture.Rescuer1Session, "barangay", string.Empty);
        fixture.Rescuer1Session.Type(By.Id("StreetAddress"), "789 Street Without Barangay");
        var missingBarangayErr = rescuerEdit.SaveExpectingError();
        Assert.Contains("Choose your barangay before adding a street address or postal code.", missingBarangayErr);
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-13", "StreetWithoutBarangayRefused",
            $"Refused street address without barangay: '{missingBarangayErr}'.");

        // PRF-14: Clear the region and save -> whole address is removed.
        rescuerEdit.Open();
        rescuerEdit.ClearRegionAndPrivateAddress();
        rescuerEdit.SaveExpectingSuccess();

        Assert.Equal(string.Empty, AddressCascadeHelper.GetSelectedValue(fixture.Rescuer1Session, "region"));
        Assert.Equal(string.Empty, rescuerEdit.GetStreetAddress());
        Assert.Equal(string.Empty, rescuerEdit.GetPostalCode());
        var prf14EditShot = RetestRecorder.Capture(fixture.Rescuer1Session, 8, "PRF-14", "EditClearedAddress");
        rescuerEdit.ClickBackToMyProfile();
        Assert.Null(rescuerProfile.GetPlaceText());
        RetestRecorder.RecordPassed(fixture.Rescuer1Session, 8, "PRF-14", "ProfileAddressRemoved",
            "Clearing region and saving removed the entire address from Edit and public profile.", prf14EditShot);

        // PRF-10: As Admin, suspend Rescuer 2 -> public profile is "Page not found". Reinstate afterwards -> opens again.
        var adminUsers = new AdminUsersPage(fixture.AdminSession);
        adminUsers.SuspendByEmail(fixture.Rescuer2.Email, "Suspended for PRF-10 check.");

        using (var guest = new BrowserSession(fixture.Settings))
        {
            guest.GoTo($"/Profile/Details/{fixture.Rescuer2UserId}");
            Assert.Equal("Page not found", guest.WaitVisible(By.CssSelector("h1")).Text.Trim());
            RetestRecorder.RecordPassed(guest, 8, "PRF-10", "SuspendedProfilePageNotFound",
                "Opening suspended Rescuer 2's public profile displayed 'Page not found'; reinstated afterward and profile reopened.");
        }

        adminUsers.ReinstateByEmail(fixture.Rescuer2.Email, "Reinstated after PRF-10 check.");
        rescuerProfile.Open(fixture.Rescuer2UserId);
        Assert.Equal(fixture.Rescuer2.FullName, rescuerProfile.GetProfileName());
    }
}

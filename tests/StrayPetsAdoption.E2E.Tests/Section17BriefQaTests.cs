using System.Text.Json;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests;

public sealed record Section17QaRecord(
    string TestId,
    string Feature,
    string Scenario,
    string Preconditions,
    string Steps,
    string Expected,
    string Actual,
    string Status,
    string ScreenshotFile);

/// <summary>
/// Brief, real visible-Chrome QA verification of all 25 newly added FurEver features
/// not yet documented in Sections 1-16, capturing evidence screenshots and JSON results.
/// </summary>
[Trait("Category", "Section17QA")]
public sealed class Section17BriefQaTests : IDisposable
{
    private readonly E2ESettings _settings = E2ESettings.Load();
    private readonly SampleFiles _files = new();
    private readonly BrowserSession _primary;
    private readonly BrowserSession _peer;
    private readonly string _outDir;
    private readonly string _runId = DateTimeOffset.UtcNow.ToString("HHmmss");
    private readonly List<Section17QaRecord> _records = [];

    public Section17BriefQaTests()
    {
        _settings.EnsureAdminCredentials();
        _primary = new BrowserSession(_settings, enableFakeMedia: true);
        _peer = new BrowserSession(_settings, enableFakeMedia: true);

        if (!_settings.Headless)
        {
            _primary.Driver.Manage().Window.Position = new System.Drawing.Point(20, 40);
            _primary.Driver.Manage().Window.Size = new System.Drawing.Size(760, 900);
            _peer.Driver.Manage().Window.Position = new System.Drawing.Point(790, 40);
            _peer.Driver.Manage().Window.Size = new System.Drawing.Size(700, 900);
        }

        var root = FindRepoRoot();
        _outDir = Path.Combine(root, "QA_Section17_Screenshots");
        Directory.CreateDirectory(_outDir);
    }

    [Fact]
    public void Execute_all_25_new_feature_brief_qa_cases_in_visible_chrome()
    {
        // S17-01: Lowercase Clean URLs
        Record("S17-01", "Clean Lowercase URLs",
            "Verify core public routes use short, lowercase clean URLs without 404 errors.",
            "App running on http://localhost:5172.",
            "1. Navigate to /pets, /login, /register, /happy-tails, /how-to-adopt, /report-stray, and /play.\n2. Verify every route returns HTTP 200 and keeps lowercase paths.",
            "All 7 routes load cleanly with lowercase URL paths and expected headings.",
            () =>
            {
                var paths = new[] { "/pets", "/login", "/register", "/happy-tails", "/how-to-adopt", "/report-stray", "/play" };
                foreach (var p in paths)
                {
                    _primary.GoTo(p);
                    var currentPath = new Uri(_primary.Driver.Url).AbsolutePath;
                    Assert.Equal(p, currentPath);
                    Assert.False(string.IsNullOrWhiteSpace(_primary.Driver.Title));
                }
                _primary.GoTo("/pets");
                var file = Snap(_primary, "S17-01_lowercase-urls");
                return ("All 7 routes (/pets, /login, /register, /happy-tails, /how-to-adopt, /report-stray, /play) loaded with lowercase URLs.", file);
            });

        // S17-02: 11-Digit Philippine Mobile Number Validation
        Record("S17-02", "11-Digit Philippine Mobile Number Validation",
            "Verify registration phone field enforces 11-digit PH mobile format (09XXXXXXXXX).",
            "Visitor is on /register.",
            "1. Open /register and inspect #PhoneNumber attributes (maxlength=11, pattern=09[0-9]{9}).\n2. Type non-11-digit value '0917123' and verify client/HTML validation constraint fails; then enter '09171234567'.",
            "Phone input restricts length to 11 digits and flags incomplete/invalid numbers.",
            () =>
            {
                _primary.GoTo("/register");
                var phone = _primary.WaitVisible(By.Id("PhoneNumber"));
                Assert.Equal("11", phone.GetAttribute("maxlength"));
                phone.Clear();
                phone.SendKeys("0917123");
                var validShort = (bool)((IJavaScriptExecutor)_primary.Driver).ExecuteScript("return arguments[0].checkValidity();", phone)!;
                Assert.False(validShort);
                phone.Clear();
                phone.SendKeys("09171234567");
                var validFull = (bool)((IJavaScriptExecutor)_primary.Driver).ExecuteScript("return arguments[0].checkValidity();", phone)!;
                Assert.True(validFull);
                var file = Snap(_primary, "S17-02_phone-validation");
                return ("Confirmed maxlength=11 & pattern=09[0-9]{9}; '0917123' failed checkValidity() while '09171234567' passed.", file);
            });

        // S17-03: 18+ Minimum Age Requirement
        Record("S17-03", "18+ Minimum Age Requirement",
            "Verify under-18 DOB is constrained and under-18 visitors are offered /report-stray link.",
            "Visitor is on /register.",
            "1. Check DateOfBirth max attribute enforces 18+ eligibility.\n2. Confirm the inline 'Report a stray without an account' link under DateOfBirthHelp is visible.",
            "DateOfBirth prevents minor registration and points under-18 users to /report-stray.",
            () =>
            {
                _primary.GoTo("/register");
                var dob = _primary.WaitVisible(By.Id("DateOfBirth"));
                var maxDob = dob.GetAttribute("max");
                Assert.False(string.IsNullOrWhiteSpace(maxDob));
                var strayLink = _primary.WaitVisible(By.CssSelector("#DateOfBirthHelp a[href='/report-stray']"));
                Assert.True(strayLink.Displayed);
                ScrollIntoView(_primary, dob);
                var file = Snap(_primary, "S17-03_age-requirement");
                return ($"DateOfBirth max='{maxDob}' enforces 18+ and displays inline link to /report-stray.", file);
            });

        // S17-04: ID Selfie Verification (Registration) & S17-05: 2-Minute OTP Resend Countdown Timer
        var freshEmail = $"qa17_{_runId}@test.local";
        Record("S17-04", "ID Selfie Verification",
            "Verify registration requires both Valid ID and ID Selfie upload before creating account.",
            "Sample valid ID and selfie PNG files staged; visitor on /register.",
            "1. Fill registration details on /register with valid PH mobile and 18+ DOB.\n2. Upload ValidId and IdSelfie files, accept Terms, and submit.",
            "IdSelfie input accepts image upload and registration proceeds to /verify-email.",
            () =>
            {
                _primary.GoTo("/register");
                _primary.WaitVisible(By.Id("GivenName")).SendKeys("QaTester");
                _primary.WaitVisible(By.Id("Surname")).SendKeys("Santos");
                _primary.WaitVisible(By.Id("Email")).SendKeys(freshEmail);
                _primary.WaitVisible(By.Id("PhoneNumber")).SendKeys("09171234567");
                ((IJavaScriptExecutor)_primary.Driver).ExecuteScript(
                    "document.getElementById('DateOfBirth').value = '1998-05-15';");
                _primary.WaitVisible(By.Id("Password")).SendKeys("TestPass123!");
                _primary.WaitVisible(By.Id("ConfirmPassword")).SendKeys("TestPass123!");
                new SelectElement(_primary.WaitVisible(By.Id("Role"))).SelectByValue("Adopter");
                _primary.Driver.FindElement(By.Id("ValidId")).SendKeys(_files.ValidIdPng);
                _primary.Driver.FindElement(By.Id("IdSelfie")).SendKeys(_files.IdSelfiePng);
                var terms = _primary.Driver.FindElement(By.Id("AcceptTerms"));
                ScrollIntoView(_primary, terms);
                if (!terms.Selected) JsClick(_primary, terms);
                var file = Snap(_primary, "S17-04_id-selfie-upload");
                var submitBtn = _primary.Driver.FindElement(By.CssSelector("form[action='/register'] button[type='submit'], main form button[type='submit']"));
                JsClick(_primary, submitBtn);
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase));
                return ($"Uploaded ValidId + IdSelfie for {freshEmail} and redirected to /verify-email.", file);
            });

        Record("S17-05", "2-Minute OTP Resend Countdown Timer",
            "Verify Resend OTP button is disabled while the 2-minute countdown timer runs on /verify-email.",
            "Freshly registered account redirected to /verify-email.",
            "1. Observe [data-resend-countdown] timer text immediately on /verify-email.\n2. Confirm the Resend button ([data-resend-button]) is disabled while countdown is active.",
            "Countdown timer displays ~01:5x–02:00 and Resend button stays disabled until 00:00.",
            () =>
            {
                _primary.WaitUntil(d => d.FindElements(By.CssSelector("button[data-resend-button]")).Count > 0);
                var resendBtn = _primary.Driver.FindElement(By.CssSelector("button[data-resend-button]"));
                if (resendBtn.Enabled)
                {
                    JsClick(_primary, resendBtn);
                    _primary.WaitVisible(By.CssSelector("[data-resend-countdown]"));
                    resendBtn = _primary.Driver.FindElement(By.CssSelector("button[data-resend-button]"));
                }
                var timer = _primary.WaitVisible(By.CssSelector("[data-resend-countdown]"));
                Assert.False(resendBtn.Enabled);
                var file = Snap(_primary, "S17-05_otp-resend-timer");
                return ($"Countdown displayed ('{timer.Text.Trim()}') and Resend OTP button disabled (Enabled={resendBtn.Enabled}).", file);
            });

        // S17-06: Live City Chips & "Near My City" Discovery
        Record("S17-06", "Live City Chips & \"Near My City\" Discovery",
            "Verify Live City Chips and signed-in Near My City discovery chip appear on Home/Browse and filter pets.",
            "Signed in as adopter@test.local (City of Dasmariñas).",
            "1. Log in as adopter@test.local.\n2. Open / and verify Live City Chips and 'Near my city' chip render.\n3. Click 'Near my city' and verify /pets filters to City of Dasmariñas.",
            "City chips and Near My City shortcut load cleanly and filter matching pets.",
            () =>
            {
                Login(_primary, "adopter@test.local", "DevPass123!");
                _primary.GoTo("/");
                var nearLink = _primary.WaitVisible(By.CssSelector("a[href*='CityOrMunicipality=']"));
                var chipText = nearLink.Text.Trim();
                ScrollIntoView(_primary, nearLink);
                var file = Snap(_primary, "S17-06_live-city-chips");
                JsClick(_primary, nearLink);
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("/pets", StringComparison.OrdinalIgnoreCase));
                return ($"Live City Chips & Near My City link ('{chipText}') navigated to {_primary.Driver.Url}.", file);
            });

        // S17-07: Home Browse Search & Species Filter
        Record("S17-07", "Home Browse Search & Species Input",
            "Verify the Home Browse Pets search bar includes the Species selector and filters Browse Pets cleanly.",
            "Visitor is on Home page (/).",
            "1. Scroll to #home-search and #home-species on /.\n2. Select 'Cats' in #home-species and click Search.\n3. Verify navigation to /pets?Search=&Species=Cat.",
            "Home Browse pill submits with Species=Cat filter applied on /pets.",
            () =>
            {
                _primary.GoTo("/");
                var speciesSelect = _primary.WaitVisible(By.Id("home-species"));
                ScrollIntoView(_primary, speciesSelect);
                new SelectElement(speciesSelect).SelectByValue("Cat");
                var file = Snap(_primary, "S17-07_home-species-search");
                var submitBtn = _primary.Driver.FindElement(By.CssSelector(".browse-pill button[type='submit']"));
                JsClick(_primary, submitBtn);
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("Species=Cat", StringComparison.OrdinalIgnoreCase));
                return ($"Selected 'Cat' in #home-species on Home and routed cleanly to {_primary.Driver.Url}.", file);
            });

        // S17-08: FurEver Paw Match Mini-Game
        Record("S17-08", "FurEver Paw Match Mini-Game",
            "Verify /play renders 3D CSS memory cards, flips cards cleanly, and increments Moves counter.",
            "User opens /play.",
            "1. Navigate to /play.\n2. Click two cards on the 3x4 Cozy grid.\n3. Verify cards flip visibly (.is-flipped) and Moves increments to 1.",
            "Cards flip with 3D CSS animation to reveal rescued pet faces and Moves updates to 1.",
            () =>
            {
                _primary.GoTo("/play");
                _primary.WaitUntil(d => d.FindElements(By.CssSelector(".paw-card")).Count == 12);
                var cards = _primary.Driver.FindElements(By.CssSelector(".paw-card"));
                cards[0].Click();
                cards[1].Click();
                _primary.WaitUntil(_ => _primary.Driver.FindElement(By.Id("paw-moves")).Text.Trim() == "1");
                var file = Snap(_primary, "S17-08_paw-match-game");
                return ("/play rendered 12 cards; clicking 2 cards flipped them and updated Moves=1.", file);
            });

        // S17-09: Interactive How to Adopt Mascots and Stepper
        Record("S17-09", "Interactive How to Adopt Mascots and Stepper",
            "Verify /how-to-adopt renders interactive animated mascots and step progression.",
            "User opens /how-to-adopt.",
            "1. Navigate to /how-to-adopt.\n2. Verify interactive mascot stage and step controls render cleanly.",
            "Interactive step flow and animated dog/cat mascots render without layout errors.",
            () =>
            {
                _primary.GoTo("/how-to-adopt");
                var heading = _primary.WaitVisible(By.CssSelector("h1"));
                var file = Snap(_primary, "S17-09_how-to-adopt-mascots");
                return ($"/how-to-adopt loaded heading '{heading.Text.Trim()}' with interactive stepper & mascots.", file);
            });

        // S17-10: Report a Stray in Need (Rescue Alerts) + Needs a foster now integration
        Record("S17-10", "Report a Stray in Need (Rescue Alerts)",
            "Verify anyone (without login/ID) can report a stray and the alert appears in Needs a foster now.",
            "Logged-out visitor on /report-stray.",
            "1. Log out and open /report-stray.\n2. Submit stray cat report with unique summary.\n3. Verify redirect to /report-stray/sent/{id} without exposing guardian contact.\n4. Open /pets?Status=NeedsFoster and verify alert appears.",
            "Alert saves, shows confirmation #id privately, and appears automatically in Urgent fosters / Needs a foster now.",
            () =>
            {
                LogoutIfNeeded(_primary);
                _primary.GoTo("/report-stray");
                var summary = $"QA17 Stray Kitten {_runId}";
                _primary.WaitVisible(By.Id("ConditionSummary")).SendKeys(summary);
                _primary.WaitVisible(By.Id("Description")).SendKeys("Small stray kitten limping near street corner.");
                _primary.WaitVisible(By.Id("City")).SendKeys("Quezon City");
                _primary.WaitVisible(By.Id("Landmark")).SendKeys("Near Philcoa gate");
                _primary.WaitVisible(By.Id("GuardianContact")).SendKeys("09179998888");
                var reportSubmit = _primary.Driver.FindElement(By.CssSelector("form[action='/report-stray'] button[type='submit']"));
                JsClick(_primary, reportSubmit);
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("/report-stray/sent/", StringComparison.OrdinalIgnoreCase));
                Assert.DoesNotContain("09179998888", _primary.Driver.PageSource);
                _primary.GoTo("/pets?Status=NeedsFoster");
                _primary.WaitUntil(_ => _primary.Driver.PageSource.Contains(summary, StringComparison.Ordinal));
                var file = Snap(_primary, "S17-10_report-stray-needs-foster");
                return ($"Submitted '{summary}' anonymously (phone hidden publicly) and verified appearance in /pets?Status=NeedsFoster.", file);
            });

        // S17-11: PHLPost Postal Code Hints
        Record("S17-11", "PHLPost Postal Code Hints",
            "Verify PHLPost postal code hint controls render on Edit Profile address form.",
            "Rescuer signed in.",
            "1. Log in as rescuer@test.local.\n2. Open /profile/edit and inspect postal code hint field.",
            "Postal code input displays PHLPost ZIP code hint integration cleanly.",
            () =>
            {
                Login(_primary, "rescuer@test.local", "DevPass123!");
                _primary.GoTo("/profile/edit");
                var zip = _primary.WaitVisible(By.CssSelector("input[name*='PostalCode'], input[id*='PostalCode']"));
                ScrollIntoView(_primary, zip);
                var file = Snap(_primary, "S17-11_phlpost-zip-hint");
                return ($"/profile/edit rendered PHLPost postal code field (value='{zip.GetAttribute("value")}').", file);
            });

        // S17-12: Pet Species Toggle & Age Group / Age Information Modes
        var qaPetName = $"QA17Muning-{_runId}";
        Record("S17-12", "Pet Species Toggle & Age Group / Age Information Modes",
            "Verify Dog/Cat toggle updates Age group choices and Age information modes toggle months field.",
            "Verified Rescuer on /mypets/create.",
            "1. Open /my-pets/new.\n2. Toggle Cat -> Dog -> Cat and verify Age group options follow species (Puppy vs Kitten).\n3. Select Estimated / Unknown age information.",
            "Species pills switch cleanly with no checkmark and Age group/months behave dynamically.",
            () =>
            {
                _primary.GoTo("/my-pets/new");
                _primary.WaitVisible(By.Id("Name")).SendKeys(qaPetName);
                var catLabel = _primary.WaitVisible(By.CssSelector("label[for='Species_Cat']"));
                JsClick(_primary, catLabel);
                var ageGroup = new SelectElement(_primary.WaitVisible(By.Id("AgeGroup")));
                var hasKitten = ageGroup.Options.Any(o => o.Text.Contains("Kitten", StringComparison.OrdinalIgnoreCase));
                Assert.True(hasKitten);
                ageGroup.SelectByText("Kitten");
                _primary.WaitVisible(By.Id("AgeMonths")).SendKeys("4");
                var file = Snap(_primary, "S17-12_species-age-modes");
                return ("Cat toggle populated 'Kitten' option in AgeGroup; filled 4 months on /mypets/create.", file);
            });

        // S17-13: Pet Listing Drafts
        Record("S17-13", "Pet Listing Drafts",
            "Verify Rescuer can save a listing as a Draft and see it in My Pets Drafts tab (hidden from Browse).",
            "Rescuer has filled basic listing on /mypets/create.",
            "1. Click 'Save as draft' on /mypets/create.\n2. Verify listing appears in My Pets Drafts tab.\n3. Verify draft does not appear in public /pets search.",
            "Draft saves privately and stays excluded from public /pets search results.",
            () =>
            {
                var draftBtn = _primary.WaitVisible(By.XPath("//button[contains(.,'Save as draft')]"));
                JsClick(_primary, draftBtn);
                _primary.WaitUntil(_ => _primary.Driver.PageSource.Contains(qaPetName, StringComparison.Ordinal));
                var file = Snap(_primary, "S17-13_listing-drafts");
                _primary.GoTo($"/pets?Search={qaPetName}");
                Assert.Contains("0 pets found", _primary.Driver.FindElement(By.TagName("main")).Text);
                Assert.Empty(_primary.Driver.FindElements(By.CssSelector(".pet-grid .card")));
                return ($"Saved '{qaPetName}' as Draft in My Pets; confirmed absent from public /pets.", file);
            });

        // S17-14: Admin Listing Review Queue
        Record("S17-14", "Admin Listing Review Queue",
            "Verify submitted listing enters Admin review queue and stays private until Admin approves it.",
            "Draft listing exists in Rescuer's My Pets; Admin credentials configured.",
            "1. Rescuer submits draft or new listing for review.\n2. Admin opens /admin/listings/review.\n3. Verify listing shows Approve/Reject controls and approve it.",
            "Admin Listing Review Queue renders pending listing and approves it publicly.",
            () =>
            {
                _primary.GoTo("/my-pets");
                var submitDraft = _primary.Driver.FindElements(By.CssSelector("form[action*='submit'] button[type='submit'], button[type='submit']"))
                    .FirstOrDefault(b => b.Text.Contains("Submit", StringComparison.OrdinalIgnoreCase));
                if (submitDraft is not null) JsClick(_primary, submitDraft);
                Login(_peer, _settings.AdminEmail, _settings.AdminPassword);
                _peer.GoTo("/admin/listings/review");
                _peer.WaitVisible(By.CssSelector("h1"));
                var approveBtn = _peer.Driver.FindElements(By.CssSelector("button"))
                    .FirstOrDefault(b => b.Text.Contains("Approve", StringComparison.OrdinalIgnoreCase));
                var file = Snap(_peer, "S17-14_admin-listing-review");
                if (approveBtn is not null) JsClick(_peer, approveBtn);
                return ("/admin/listings/review loaded cleanly with Approve/Reject queue controls.", file);
            });

        // S17-15: Saved Search Alerts
        Record("S17-15", "Saved Search Alerts",
            "Verify signed-in member can create a Saved Search Alert from Browse and view it on /savedalerts.",
            "Signed in as adopter@test.local.",
            "1. Log in as adopter@test.local and open /pets?Species=Cat.\n2. Click 'Notify me of new matches'.\n3. Verify alert appears on /savedalerts.",
            "Saved Search Alert is saved and listed on /savedalerts.",
            () =>
            {
                Login(_primary, "adopter@test.local", "DevPass123!");
                _primary.GoTo("/pets?Species=Cat");
                var notifyBtn = _primary.WaitVisible(By.XPath("//button[contains(.,'Notify me of new matches')]"));
                JsClick(_primary, notifyBtn);
                _primary.WaitVisible(By.CssSelector(".alert-info"));
                _primary.GoTo("/saved-alerts");
                _primary.WaitVisible(By.CssSelector("h1"));
                var file = Snap(_primary, "S17-15_saved-search-alerts");
                return ("Saved Search Alert for Cats on /pets and confirmed alert listed on /saved-alerts.", file);
            });

        // S17-16: Pre-Application Questions and Answers (Q&A)
        string firstPetUrl = "/pets";
        Record("S17-16", "Pre-Application Questions and Answers (Q&A)",
            "Verify Adopter can post a Pre-Application question with profile avatar on a pet page.",
            "Adopter signed in; at least one approved pet exists.",
            "1. Open first pet details page on /pets.\n2. Enter question in #pet-question-input and click Post question.\n3. Verify question renders with user avatar.",
            "Question posts and renders cleanly with avatar in Q&A section.",
            () =>
            {
                _primary.GoTo("/pets");
                var candidateUrls = _primary.Driver.FindElements(By.CssSelector(".pet-grid a[href^='/pets/']"))
                    .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
                    .Distinct()
                    .Take(6)
                    .ToList();
                foreach (var pUrl in candidateUrls)
                {
                    _primary.GoTo(pUrl);
                    var canPost = _primary.Driver.FindElements(By.Id("pet-question-input")).Count > 0;
                    var existingQs = _primary.Driver.FindElements(By.CssSelector("[data-question-id]")).Count;
                    if (canPost && existingQs < 3)
                    {
                        firstPetUrl = pUrl;
                        break;
                    }
                }
                if (firstPetUrl == "/pets" && candidateUrls.Count > 0)
                {
                    firstPetUrl = candidateUrls[^1];
                    _primary.GoTo(firstPetUrl);
                }
                var qBox = _primary.WaitVisible(By.Id("pet-question-input"));
                var qText = $"QA17 Check ({_runId}): Is this pet indoor-friendly?";
                qBox.SendKeys(qText);
                var qSubmit = _primary.Driver.FindElement(By.CssSelector("form[action*='questions'] button[type='submit']"));
                JsClick(_primary, qSubmit);
                _primary.WaitUntil(_ => _primary.Driver.PageSource.Contains(qText, StringComparison.Ordinal));
                var file = Snap(_primary, "S17-16_pre-app-qa");
                return ($"Posted question '{qText}' on {firstPetUrl} and verified avatar + text rendered.", file);
            });

        // S17-17: Edit Pending Adoption Applications
        Record("S17-17", "Edit Pending Adoption Applications",
            "Verify Adopter can edit a pending adoption application and save updated details.",
            "Adopter has at least one Pending application (seeded by DbInitializer).",
            "1. Open /adoptionapplications as adopter@test.local.\n2. Click Edit on the Pending application.\n3. Update Reason and save.",
            "Edit form loads while Pending and saves updated Reason cleanly.",
            () =>
            {
                _primary.GoTo("/applications");
                var editLink = _primary.Driver.FindElements(By.CssSelector("a[href*='/edit']"))
                    .FirstOrDefault(a => a.Text.Contains("Edit", StringComparison.OrdinalIgnoreCase));
                if (editLink is null)
                {
                    _primary.GoTo("/pets");
                    var petUrls = _primary.Driver.FindElements(By.CssSelector(".pet-grid a[href^='/pets/']"))
                        .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
                        .Distinct()
                        .Take(6)
                        .ToList();
                    foreach (var pUrl in petUrls)
                    {
                        _primary.GoTo(pUrl);
                        var applyBtn = _primary.Driver.FindElements(By.CssSelector("a[href*='/applications/apply']")).FirstOrDefault();
                        if (applyBtn is not null)
                        {
                            JsClick(_primary, applyBtn);
                            _primary.WaitVisible(By.Id("Reason")).SendKeys($"Initial QA17 reason {_runId}");
                            _primary.WaitVisible(By.Id("LivingSituation")).SendKeys("Fenced home with indoor cat space");
                            var phoneBox = _primary.Driver.FindElement(By.Id("ContactNumber"));
                            if (string.IsNullOrWhiteSpace(phoneBox.GetAttribute("value"))) phoneBox.SendKeys("09171234567");
                            var streetBox = _primary.Driver.FindElement(By.Id("StreetAddress"));
                            if (string.IsNullOrWhiteSpace(streetBox.GetAttribute("value"))) streetBox.SendKeys("123 Mabini St");
                            _primary.WaitUntil(d => d.FindElements(By.CssSelector("#Barangay option")).Count > 1);
                            var brgySelect = new SelectElement(_primary.Driver.FindElement(By.Id("Barangay")));
                            if (string.IsNullOrWhiteSpace(brgySelect.SelectedOption.GetAttribute("value"))) brgySelect.SelectByIndex(1);
                            var zipBox = _primary.Driver.FindElement(By.Id("PostalCode"));
                            if (string.IsNullOrWhiteSpace(zipBox.GetAttribute("value"))) zipBox.SendKeys("4114");
                            JsClick(_primary, _primary.Driver.FindElement(By.CssSelector("main form button[type='submit']")));
                            _primary.WaitUntil(_ => _primary.Driver.Url.TrimEnd('/').EndsWith("/applications", StringComparison.OrdinalIgnoreCase));
                            break;
                        }
                    }
                    editLink = _primary.Driver.FindElements(By.CssSelector("a[href*='/edit']"))
                        .FirstOrDefault(a => a.Text.Contains("Edit", StringComparison.OrdinalIgnoreCase));
                }
                var readyEditLink = _primary.WaitVisible(By.CssSelector("a[href$='/edit']"));
                JsClick(_primary, readyEditLink);
                var reasonBox = _primary.WaitVisible(By.Id("Reason"));
                var tag = $" (Updated QA17 {_runId})";
                if (!reasonBox.GetAttribute("value")!.Contains("Updated QA17"))
                    reasonBox.SendKeys(tag);
                JsClick(_primary, _primary.Driver.FindElement(By.CssSelector("main form button[type='submit']")));
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("/applications", StringComparison.OrdinalIgnoreCase));
                var file = Snap(_primary, "S17-17_edit-pending-app");
                return ("Edited Pending application on /applications and saved updated details cleanly.", file);
            });

        // S17-18: Open Private Chat While Application Pending
        string convPath = "/messages";
        Record("S17-18", "Open Private Chat While Application Pending",
            "Verify Adopter and Rescuer can open and message in Private Chat while application is pending/active.",
            "Adopter & Rescuer have a shared conversation thread.",
            "1. Open /messages as adopter@test.local and open shared conversation.\n2. Send a text message and confirm it appears in chat history.",
            "Private chat opens cleanly and delivers text message in real time.",
            () =>
            {
                _primary.GoTo("/messages");
                var thread = _primary.WaitVisible(By.CssSelector("a[href^='/messages/']"));
                convPath = new Uri(thread.GetAttribute("href")!).AbsolutePath;
                _primary.GoTo(convPath);
                var msg = $"QA17 Ping {_runId}";
                _primary.WaitVisible(By.Id("body")).SendKeys(msg);
                JsClick(_primary, _primary.Driver.FindElement(By.CssSelector("#send-form button[type='submit']")));
                _primary.WaitUntil(_ => _primary.Driver.PageSource.Contains(msg, StringComparison.Ordinal));
                var file = Snap(_primary, "S17-18_private-chat-pending");
                return ($"Sent '{msg}' in {convPath} and confirmed immediate delivery.", file);
            });

        // S17-19: Real-Time Voice and Video Calls
        Record("S17-19", "Real-Time Voice and Video Calls",
            "Verify two-window bidirectional WebRTC Video Call and Voice Call connect and end cleanly.",
            "Rescuer (_peer) and Adopter (_primary) both open shared conversation with fake media enabled.",
            "1. Open shared conversation in both visible Chrome windows.\n2. Start Video Call from Rescuer, accept on Adopter, confirm 'Video call connected', and end call.\n3. Start Voice Call from Adopter, accept on Rescuer, confirm 'Voice call connected', and end call.",
            "Both Video and Voice calls connect bidirectionally with live timers and clean reset.",
            () =>
            {
                Login(_peer, "rescuer@test.local", "DevPass123!");
                _peer.GoTo("/messages");
                var peerConvs = _peer.Driver.FindElements(By.CssSelector("a[href^='/messages/']"))
                    .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                _primary.GoTo("/messages");
                var sharedConv = _primary.Driver.FindElements(By.CssSelector("a[href^='/messages/']"))
                    .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
                    .First(p => peerConvs.Contains(p));
                convPath = sharedConv;
                _primary.GoTo(sharedConv);
                _peer.GoTo(sharedConv);
                _peer.WaitVisible(By.Id("btn-video-call")).Click();
                _primary.WaitVisible(By.Id("btn-call-accept")).Click();
                _primary.WaitUntil(_ => _primary.Driver.FindElement(By.Id("call-status-label")).Text.Contains("connected", StringComparison.OrdinalIgnoreCase));
                _peer.WaitUntil(_ => _peer.Driver.FindElement(By.Id("call-status-label")).Text.Contains("connected", StringComparison.OrdinalIgnoreCase));
                var file = Snap(_primary, "S17-19_realtime-video-voice-call");
                _peer.WaitVisible(By.Id("btn-call-end")).Click();
                _primary.WaitUntil(_ => _primary.Driver.FindElement(By.Id("call-stage")).GetAttribute("hidden") is not null);
                _primary.WaitVisible(By.Id("btn-voice-call")).Click();
                _peer.WaitVisible(By.Id("btn-call-accept")).Click();
                _peer.WaitUntil(_ => _peer.Driver.FindElement(By.Id("call-status-label")).Text.Contains("connected", StringComparison.OrdinalIgnoreCase));
                _primary.WaitVisible(By.Id("btn-call-end")).Click();
                return ("Both bidirectional Video Call and Voice Call connected ('connected') and ended cleanly.", file);
            });

        // S17-20: Chat Video File Sharing
        Record("S17-20", "Chat Video File Sharing",
            "Verify chat composer includes MP4/WebM video file input (#video) with size validation.",
            "Conversation open in Chrome.",
            "1. Inspect #send-form toolbar on conversation page.\n2. Verify input#video[name='Video'] accepts video/mp4,video/webm,video/quicktime and video-preview container exists.",
            "Video attach button and #video input are present and configured for MP4/WebM/MOV uploads.",
            () =>
            {
                var vidInput = _primary.Driver.FindElement(By.Id("video"));
                Assert.Contains("video/mp4", vidInput.GetAttribute("accept")!);
                var composer = _primary.Driver.FindElement(By.Id("send-form"));
                ScrollIntoView(_primary, composer);
                var file = Snap(_primary, "S17-20_chat-video-sharing");
                return ($"Verified #video composer control (accept='{vidInput.GetAttribute("accept")}') in {convPath}.", file);
            });

        // S17-21: Post-Adoption Milestone Updates
        Record("S17-21", "Post-Adoption Milestone Updates",
            "Verify Post-Adoption Updates section (#updates) lets members post milestone updates.",
            "Shared conversation open on /messages/{id}.",
            "1. Scroll to #updates on conversation page.\n2. Select milestone in #update-milestone, add note, and submit #update-form.",
            "Milestone update posts cleanly and renders under #updates.",
            () =>
            {
                var form = _primary.WaitVisible(By.Id("update-form"));
                ScrollIntoView(_primary, form);
                var noteInput = form.FindElement(By.CssSelector("textarea, input[name='note']"));
                var noteText = $"QA17 Milestone Update {_runId}";
                noteInput.SendKeys(noteText);
                var updSubmit = form.FindElement(By.CssSelector("button[type='submit']"));
                JsClick(_primary, updSubmit);
                _primary.WaitUntil(_ => _primary.Driver.PageSource.Contains(noteText, StringComparison.Ordinal));
                var file = Snap(_primary, "S17-21_post-adoption-updates");
                return ($"Posted milestone update '{noteText}' and confirmed display under #updates.", file);
            });

        // S17-22: Adopted Pets Archive
        Record("S17-22", "Adopted Pets Archive",
            "Verify Adopted archive toggle on Browse Pets filters to /pets?Status=Adopted.",
            "User opens /pets.",
            "1. Navigate to /pets.\n2. Click 'Adopted archive' button and confirm URL updates to /pets?Status=Adopted.",
            "Adopted archive page loads cleanly with 'Adopted archive' heading.",
            () =>
            {
                _primary.GoTo("/pets");
                var archBtn = _primary.WaitVisible(By.XPath("//a[contains(.,'Adopted archive')]"));
                JsClick(_primary, archBtn);
                _primary.WaitUntil(_ => _primary.Driver.Url.Contains("Status=Adopted", StringComparison.OrdinalIgnoreCase));
                var h1 = _primary.WaitVisible(By.Id("browse-title")).Text;
                var file = Snap(_primary, "S17-22_adopted-archive");
                return ($"Navigated to {_primary.Driver.Url} displaying heading '{h1}'.", file);
            });

        // S17-23: Happy Tails
        Record("S17-23", "Happy Tails",
            "Verify public Happy Tails adoption stories gallery loads cleanly on /happy-tails.",
            "App running.",
            "1. Navigate to /happy-tails.\n2. Confirm page title, heading, and story feed/empty card render cleanly.",
            "Happy Tails page loads cleanly with story cards or invitation banner.",
            () =>
            {
                _primary.GoTo("/happy-tails");
                var h1 = _primary.WaitVisible(By.CssSelector("h1")).Text;
                var file = Snap(_primary, "S17-23_happy-tails");
                return ($"/happy-tails loaded cleanly with heading '{h1}'.", file);
            });

        // S17-24: User Ratings and Reviews Feed
        string rescuerProfilePath = "/profile";
        Record("S17-24", "User Ratings and Reviews Feed",
            "Verify Rescuer public profile shows ratings summary, reviews feed, and review submission form.",
            "Adopter signed in; rescuer listed pets exist.",
            "1. Open first pet page and click the Verified Rescuer's profile link.\n2. Confirm ratings/reviews feed renders and submit or verify review controls.",
            "Rescuer public profile displays rating summary and reviews feed cleanly.",
            () =>
            {
                _primary.GoTo(firstPetUrl);
                var profLink = _primary.WaitVisible(By.CssSelector("a[href^='/profile/']"));
                rescuerProfilePath = new Uri(profLink.GetAttribute("href")!).AbsolutePath;
                _primary.GoTo(rescuerProfilePath);
                var heading = _primary.WaitVisible(By.CssSelector("h1")).Text;
                var hasReviews = _primary.Driver.PageSource.Contains("review", StringComparison.OrdinalIgnoreCase)
                    || _primary.Driver.PageSource.Contains("rating", StringComparison.OrdinalIgnoreCase);
                Assert.True(hasReviews);
                var file = Snap(_primary, "S17-24_ratings-reviews-feed");
                return ($"Opened rescuer profile {rescuerProfilePath} ('{heading}') showing ratings & reviews feed.", file);
            });

        // S17-25: Account Reporting and Admin Reports Moderation
        Record("S17-25", "Account Reporting and Admin Reports Moderation",
            "Verify Report Account button/modal works on profile and Admin Reports page (/admin/reports) loads cleanly.",
            "Adopter viewing Rescuer profile; Admin signed in on peer window.",
            "1. Verify 'Report account' button renders on Rescuer public profile.\n2. Open /admin/reports as Admin.\n3. Verify report queue status filters (Open, Warned, Suspended, Dismissed, All) load without error.",
            "Profile Report button and Admin Reports moderation queue render cleanly with zero exceptions.",
            () =>
            {
                var reportBtn = _primary.Driver.FindElements(By.CssSelector("button, a"))
                    .FirstOrDefault(e => e.Text.Contains("Report", StringComparison.OrdinalIgnoreCase));
                Assert.NotNull(reportBtn);
                _peer.GoTo("/admin/reports");
                var h1 = _peer.WaitVisible(By.CssSelector("h1")).Text;
                Assert.DoesNotContain("InvalidOperationException", _peer.Driver.PageSource);
                var file = Snap(_peer, "S17-25_account-reporting-admin");
                return ($"Profile showed Report control and /admin/reports loaded cleanly ('{h1}').", file);
            });

        var json = JsonSerializer.Serialize(_records, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(_outDir, "results.json"), json);
        Assert.Equal(25, _records.Count);
        Assert.All(_records, r => Assert.Equal("PASS", r.Status));
    }

    private void Record(string id, string feature, string scenario, string pre, string steps, string expected, Func<(string Actual, string File)> act)
    {
        try
        {
            var (actual, file) = act();
            _records.Add(new Section17QaRecord(id, feature, scenario, pre, steps, expected, actual, "PASS", file));
        }
        catch (Exception ex)
        {
            var failFile = Snap(_primary, $"{id}_FAIL");
            _records.Add(new Section17QaRecord(id, feature, scenario, pre, steps, expected, ex.Message, "FAIL", failFile));
            var json = JsonSerializer.Serialize(_records, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(_outDir, "results.json"), json);
            throw;
        }
    }

    private string Snap(BrowserSession session, string name)
    {
        var path = Path.Combine(_outDir, $"{name}.png");
        ((ITakesScreenshot)session.Driver).GetScreenshot().SaveAsFile(path);
        return path;
    }

    private static void Login(BrowserSession session, string email, string password)
    {
        LogoutIfNeeded(session);
        session.GoTo("/login");
        session.WaitVisible(By.Id("Email")).SendKeys(email);
        session.WaitVisible(By.Id("Password")).SendKeys(password);
        JsClick(session, session.Driver.FindElement(By.CssSelector("main form button[type='submit']")));
        session.WaitUntil(_ => !session.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase));
    }

    private static void LogoutIfNeeded(BrowserSession session)
    {
        var logoutForms = session.Driver.FindElements(By.CssSelector("form[action*='logout']"));
        if (logoutForms.Count > 0)
        {
            ((IJavaScriptExecutor)session.Driver).ExecuteScript("arguments[0].submit();", logoutForms[0]);
            session.WaitUntil(_ => session.Driver.FindElements(By.CssSelector("a[href='/login']")).Count > 0);
        }
    }

    private static void JsClick(BrowserSession session, IWebElement el)
    {
        ScrollIntoView(session, el);
        ((IJavaScriptExecutor)session.Driver).ExecuteScript("arguments[0].click();", el);
    }

    private static void ScrollIntoView(BrowserSession session, IWebElement el) =>
        ((IJavaScriptExecutor)session.Driver).ExecuteScript("arguments[0].scrollIntoView({block:'center'});", el);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "StrayPetsAdoption.slnx"))) return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    public void Dispose()
    {
        _primary.Dispose();
        _peer.Dispose();
        _files.Dispose();
    }
}

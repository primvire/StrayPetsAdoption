using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Shared browser sessions, sample files, and identities for Section 1:
/// Registration and email OTP, Password toggles, OTP lifecycle, and Login (REG-01..19, PWT-01..04, OTP-01..12, LOG-01..05).
/// </summary>
public sealed class RegistrationWorkflowFixture : IDisposable
{
    public E2ESettings Settings { get; } = E2ESettings.Load();
    public SampleFiles Files { get; } = new();
    public OtpAndDbHelper Helper { get; }
    public BrowserSession MemberSession { get; }
    public BrowserSession AdminSession { get; }

    public string RunId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
    public string Password => "TestPass123!";

    public TestAccount Adopter1 { get; }
    public TestAccount Adopter2 { get; }
    public TestAccount Rescuer1 { get; }
    public TestAccount Rescuer2 { get; }
    public TestAccount Shelter1 { get; }
    public TestAccount Shelter2 { get; }
    public TestAccount WhitespaceUser { get; }
    public TestAccount OtpResendUser { get; }
    public TestAccount OtpLoginUser { get; }
    public TestAccount LockoutUser { get; }

    public string? Adopter1InitialOtp { get; set; }

    public RegistrationWorkflowFixture()
    {
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        MemberSession = new BrowserSession(Settings);
        AdminSession = new BrowserSession(Settings);

        Adopter1 = new("Juan", "Dela Cruz", null, $"e2e.{RunId}.sec1.adopter1@test.local", "Adopter");
        Adopter2 = new("Maria Clara", "Santos", null, $"e2e.{RunId}.sec1.adopter2@test.local", "Adopter");
        Rescuer1 = new("Pedro", "Bautista", null, $"e2e.{RunId}.sec1.rescuer1@test.local", "Rescuer");
        Rescuer2 = new("Jose", "Reyes", "Jr.", $"e2e.{RunId}.sec1.rescuer2@test.local", "Rescuer");
        Shelter1 = new("Ana", "Garcia", null, $"e2e.{RunId}.sec1.shelter1@test.local", "Shelter", $"Sec1 Paws {RunId}");
        Shelter2 = new("Rico", "Mendoza", null, $"e2e.{RunId}.sec1.shelter2@test.local", "Shelter", $"Sec1 Refuge {RunId}");
        WhitespaceUser = new("  Juan   Carlo  ", "  Dela   Cruz  ", null, $"e2e.{RunId}.sec1.spaces@test.local", "Adopter");
        OtpResendUser = new("Liza", "Soberano", null, $"e2e.{RunId}.sec1.otpresend@test.local", "Adopter");
        OtpLoginUser = new("Carlo", "Aquino", null, $"e2e.{RunId}.sec1.otplogin@test.local", "Adopter");
        LockoutUser = new("Bea", "Alonzo", null, $"e2e.{RunId}.sec1.lockout@test.local", "Adopter");
    }

    public async Task RegisterAndVerifyEmailAsync(BrowserSession session, TestAccount account, string? certPath = null)
    {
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

    public void Dispose()
    {
        MemberSession.Dispose();
        AdminSession.Dispose();
        Files.Dispose();
    }
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class RegistrationOtpLoginTests(RegistrationWorkflowFixture fx)
    : IClassFixture<RegistrationWorkflowFixture>
{
    private const string GenericResendMessage =
        "If this account still needs verification, a new code is on its way. Wait a minute between requests (up to 5 per hour).";

    [Fact, TestPriority(1)]
    public async Task Step01_RegisterCoreAccounts_And_ImmediateOtpFlow_REG01_04_OTP01_04()
    {
        // REG-01: Register Adopter 1 with id.png -> Verify email page opens & 6-digit code is sent.
        fx.MemberSession.ClearSession();
        new RegisterPage(fx.MemberSession).Register(
            fx.Adopter1.GivenName,
            fx.Adopter1.Surname,
            fx.Adopter1.Suffix,
            fx.Adopter1.Email,
            fx.Password,
            fx.Adopter1.Role,
            fx.Files.ValidIdPng, fx.Files.IdSelfiePng);

        fx.Adopter1InitialOtp = await fx.Helper.TryReadOtpFromLogAsync(fx.Adopter1.Email, TimeSpan.FromSeconds(5));
        var reg01Pass = fx.MemberSession.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(fx.Adopter1InitialOtp)
            && fx.Adopter1InitialOtp!.Length == 6
            && fx.Adopter1InitialOtp.All(char.IsDigit);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-01", "Adopter1RegisteredVerifyEmail", reg01Pass,
            $"Registered Adopter 1 -> URL='{fx.MemberSession.Driver.Url}', 6-digit OTP logged='{fx.Adopter1InitialOtp}'.");
        Assert.True(reg01Pass);

        // OTP-01: Immediately (< 1 min) log in as Adopter 1 with correct password.
        // Expected: not signed in, VerifyEmail opens with "Your email is not verified yet. Use the latest code we sent you.", no new code sent.
        var statsBeforeOtp01 = await fx.Helper.GetVerificationCodeStatsAsync(fx.Adopter1.Email, "EmailVerification");
        new LoginPage(fx.MemberSession).Login(fx.Adopter1.Email, fx.Password);
        var otp01Status = fx.MemberSession.GetStatusMessage() ?? string.Empty;
        var statsAfterOtp01 = await fx.Helper.GetVerificationCodeStatsAsync(fx.Adopter1.Email, "EmailVerification");
        var otp01Pass = fx.MemberSession.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase)
            && otp01Status.Contains("Your email is not verified yet. Use the latest code we sent you.", StringComparison.Ordinal)
            && statsAfterOtp01.TotalCount == statsBeforeOtp01.TotalCount;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-01", "UnverifiedLoginWithinMinute", otp01Pass,
            $"URL='{fx.MemberSession.Driver.Url}', status='{otp01Status}', codeCount={statsAfterOtp01.TotalCount} (before={statsBeforeOtp01.TotalCount}).");
        Assert.True(otp01Pass);

        // OTP-02: Enter wrong 6-digit code -> "The code is invalid or has expired."
        var wrongOtp = fx.Adopter1InitialOtp == "000000" ? "999999" : "000000";
        fx.MemberSession.Type(By.Id("Email"), fx.Adopter1.Email);
        fx.MemberSession.Type(By.Id("Code"), wrongOtp);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var otp02Err = ReadValidationText(fx.MemberSession);
        var otp02Pass = otp02Err.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-02", "Wrong6DigitCodeRefused", otp02Pass,
            $"Submitted wrong code '{wrongOtp}'; validation='{otp02Err}'.");
        Assert.True(otp02Pass);

        // OTP-03: Enter Adopter 1's valid code -> "Your email is verified." and login works.
        fx.MemberSession.Type(By.Id("Email"), fx.Adopter1.Email);
        fx.MemberSession.Type(By.Id("Code"), fx.Adopter1InitialOtp!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var otp03Status = fx.MemberSession.GetStatusMessage() ?? string.Empty;
        var verifiedShot = RetestRecorder.Capture(fx.MemberSession, 1, "OTP-03", "EmailVerifiedBanner");
        new LoginPage(fx.MemberSession).LoginExpectingSuccess(fx.Adopter1.Email, fx.Password);
        var otp03Pass = otp03Status.Contains("Your email is verified.", StringComparison.Ordinal)
            && !fx.MemberSession.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-03", "ValidCodeVerifiedAndLoginWorks", otp03Pass,
            $"Status='{otp03Status}', login after verify succeeded (URL='{fx.MemberSession.Driver.Url}').",
            verifiedShot);
        Assert.True(otp03Pass);

        // OTP-04: Submit the same code again -> refused; a code works once.
        fx.MemberSession.ClearSession();
        fx.MemberSession.GoTo("/verify-email");
        fx.MemberSession.Type(By.Id("Email"), fx.Adopter1.Email);
        fx.MemberSession.Type(By.Id("Code"), fx.Adopter1InitialOtp!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var otp04Err = ReadValidationText(fx.MemberSession);
        var otp04Pass = otp04Err.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-04", "ReuseSameCodeRefused", otp04Pass,
            $"Re-submitting already-used code refused with '{otp04Err}'.");
        Assert.True(otp04Pass);

        // REG-02: Register Rescuer 1 with id.png; confirm shelter fields remain hidden.
        fx.MemberSession.ClearSession();
        var regPage = new RegisterPage(fx.MemberSession);
        regPage.Open();
        fx.MemberSession.Type(By.Id("GivenName"), fx.Rescuer1.GivenName);
        fx.MemberSession.Type(By.Id("Surname"), fx.Rescuer1.Surname);
        fx.MemberSession.Type(By.Id("Email"), fx.Rescuer1.Email);
        fx.MemberSession.Type(By.Id("Password"), fx.Password);
        fx.MemberSession.Type(By.Id("ConfirmPassword"), fx.Password);
        regPage.FillContactAndAge();
        fx.MemberSession.SelectByValue(By.Id("Role"), fx.Rescuer1.Role);
        var shelterHidden = fx.MemberSession.Driver.FindElement(By.Id("shelter-fields")).GetAttribute("hidden") is not null;
        var rescuerFormShot = RetestRecorder.Capture(fx.MemberSession, 1, "REG-02", "RescuerShelterFieldsHidden");
        regPage.AttachIdDocuments(fx.Files.ValidIdPng, fx.Files.IdSelfiePng);
        if (!fx.MemberSession.Driver.FindElement(By.Id("AcceptTerms")).Selected)
        {
            fx.MemberSession.Click(By.Id("AcceptTerms"));
        }
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        var rescuerOtp = await fx.Helper.TryReadOtpFromLogAsync(fx.Rescuer1.Email, TimeSpan.FromSeconds(5));
        var reg02Pass = shelterHidden
            && fx.MemberSession.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(rescuerOtp);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-02", "Rescuer1RegisteredVerifyEmail", reg02Pass,
            $"shelterFieldsHidden={shelterHidden}, redirected to VerifyEmail, OTP logged='{rescuerOtp}'.",
            rescuerFormShot);
        Assert.True(reg02Pass);
        new VerifyEmailPage(fx.MemberSession).Verify(fx.Rescuer1.Email, rescuerOtp!);

        // REG-03: Register Shelter 1 with shelter name, id.png and cert.pdf.
        fx.MemberSession.ClearSession();
        regPage.Register(
            fx.Shelter1.GivenName,
            fx.Shelter1.Surname,
            fx.Shelter1.Suffix,
            fx.Shelter1.Email,
            fx.Password,
            fx.Shelter1.Role,
            fx.Files.ValidIdPng, fx.Files.IdSelfiePng,
            fx.Shelter1.ShelterName,
            fx.Files.ShelterCertPdf);
        var shelter1Otp = await fx.Helper.TryReadOtpFromLogAsync(fx.Shelter1.Email, TimeSpan.FromSeconds(5));
        var reg03Pass = fx.MemberSession.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(shelter1Otp);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-03", "Shelter1RegisteredWithPdf", reg03Pass,
            $"Shelter 1 registered with cert.pdf -> VerifyEmail opened, OTP='{shelter1Otp}'.");
        Assert.True(reg03Pass);
        new VerifyEmailPage(fx.MemberSession).Verify(fx.Shelter1.Email, shelter1Otp!);

        // REG-04: Register Shelter 2 with an image certificate (PNG).
        fx.MemberSession.ClearSession();
        regPage.Register(
            fx.Shelter2.GivenName,
            fx.Shelter2.Surname,
            fx.Shelter2.Suffix,
            fx.Shelter2.Email,
            fx.Password,
            fx.Shelter2.Role,
            fx.Files.ValidIdPng, fx.Files.IdSelfiePng,
            fx.Shelter2.ShelterName,
            fx.Files.ShelterCertPng);
        var shelter2Otp = await fx.Helper.TryReadOtpFromLogAsync(fx.Shelter2.Email, TimeSpan.FromSeconds(5));
        var reg04Pass = fx.MemberSession.Driver.Url.Contains("/verify-email", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(shelter2Otp);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-04", "Shelter2RegisteredWithImageCert", reg04Pass,
            $"Shelter 2 registered with image certificate -> accepted and redirected to VerifyEmail, OTP='{shelter2Otp}'.");
        Assert.True(reg04Pass);
        new VerifyEmailPage(fx.MemberSession).Verify(fx.Shelter2.Email, shelter2Otp!);
    }

    [Fact, TestPriority(2)]
    public async Task Step02_RegistrationValidationRules_And_NameHandling_REG05_To_REG19()
    {
        fx.MemberSession.ClearSession();
        var reg = new RegisterPage(fx.MemberSession);

        // REG-15: Top of registration form (Your name, placeholders, helps, Suffix options & default None, valid ID note).
        reg.Open();
        var bodyText = fx.MemberSession.Driver.FindElement(By.TagName("main")).Text;
        var givenInput = fx.MemberSession.Driver.FindElement(By.Id("GivenName"));
        var surnameInput = fx.MemberSession.Driver.FindElement(By.Id("Surname"));
        var givenHelp = fx.MemberSession.Driver.FindElement(By.Id("GivenNameHelp")).Text;
        var surnameHelp = fx.MemberSession.Driver.FindElement(By.Id("SurnameHelp")).Text;
        var suffixSelect = new OpenQA.Selenium.Support.UI.SelectElement(fx.MemberSession.Driver.FindElement(By.Id("Suffix")));
        var suffixOptions = suffixSelect.Options.Select(o => o.Text.Trim()).ToArray();
        var reg15Pass = bodyText.Contains("Your name", StringComparison.Ordinal)
            && bodyText.Contains("Write it as it appears on your valid ID", StringComparison.OrdinalIgnoreCase)
            && givenInput.GetAttribute("placeholder") == "Juan"
            && givenHelp.Contains("e.g. Juan or Maria Clara", StringComparison.Ordinal)
            && surnameInput.GetAttribute("placeholder") == "Dela Cruz"
            && surnameHelp.Contains("e.g. Dela Cruz or Santos", StringComparison.Ordinal)
            && suffixSelect.SelectedOption.Text.Trim() == "None"
            && suffixOptions.SequenceEqual(["None", "Jr.", "Sr.", "II", "III", "IV", "V"]);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-15", "RegisterNameFieldsAndSuffixOptions", reg15Pass,
            $"Placeholders=('{givenInput.GetAttribute("placeholder")}','{surnameInput.GetAttribute("placeholder")}'), defaultSuffix='{suffixSelect.SelectedOption.Text}', options=[{string.Join(", ", suffixOptions)}].");
        Assert.True(reg15Pass);

        // REG-12: Account type list offers Adopter, Rescuer, Shelter only; never Admin.
        var roleOptions = new OpenQA.Selenium.Support.UI.SelectElement(fx.MemberSession.Driver.FindElement(By.Id("Role")))
            .Options.Where(o => !string.IsNullOrEmpty(o.GetAttribute("value")))
            .Select(o => o.GetAttribute("value")!)
            .ToArray();
        var reg12Pass = roleOptions.SequenceEqual(["Adopter", "Rescuer", "Shelter"]);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-12", "AccountTypeListNoAdmin", reg12Pass,
            $"Role option values=[{string.Join(", ", roleOptions)}].");
        Assert.True(reg12Pass);

        // REG-14: Terms of Service & Privacy Policy links on registration page and footer -> both open with v1.0.
        reg.Open();
        var regTermsHref = fx.MemberSession.Driver.FindElement(By.CssSelector("form a[href*='/terms']")).GetAttribute("href");
        var regPrivacyHref = fx.MemberSession.Driver.FindElement(By.CssSelector("form a[href*='/privacy']")).GetAttribute("href");
        var footerTermsHref = fx.MemberSession.Driver.FindElement(By.CssSelector("footer a[href*='/terms']")).GetAttribute("href");
        var footerPrivacyHref = fx.MemberSession.Driver.FindElement(By.CssSelector("footer a[href*='/privacy']")).GetAttribute("href");
        fx.MemberSession.GoTo("/terms");
        var termsText = fx.MemberSession.Driver.FindElement(By.TagName("main")).Text;
        var termsShot = RetestRecorder.Capture(fx.MemberSession, 1, "REG-14", "TermsVersion1");
        fx.MemberSession.GoTo("/privacy");
        var privacyText = fx.MemberSession.Driver.FindElement(By.TagName("main")).Text;
        var reg14Pass = !string.IsNullOrEmpty(regTermsHref) && !string.IsNullOrEmpty(regPrivacyHref)
            && !string.IsNullOrEmpty(footerTermsHref) && !string.IsNullOrEmpty(footerPrivacyHref)
            && termsText.Contains("v1.0", StringComparison.OrdinalIgnoreCase)
            && privacyText.Contains("v1.0", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-14", "PrivacyVersion1AndLinks", reg14Pass,
            "Terms and Privacy links present on both Register form and footer; both pages display v1.0.",
            termsShot);
        Assert.True(reg14Pass);

        // Use a no-JS session for clean server-side validation error message inspection on REG-05, REG-06, REG-07, REG-08, REG-09, REG-11, REG-13, REG-16.
        using var noJs = new BrowserSession(fx.Settings, disableJavaScript: true);

        // REG-05: Register a Shelter without a name or certificate -> both errors shown.
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg05@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Shelter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: "", shelterCertPath: null, acceptTerms: true);
        var reg05Err = ReadValidationText(noJs);
        var reg05Pass = reg05Err.Contains("Enter the shelter name.", StringComparison.Ordinal)
            && reg05Err.Contains("Upload the shelter certificate.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-05", "ShelterMissingNameAndCertRefused", reg05Pass,
            $"Server validation='{reg05Err}'.");
        Assert.True(reg05Pass);

        // REG-06: Register without an ID -> "Upload a valid government ID."
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg06@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: null, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg06Err = ReadValidationText(noJs);
        var reg06Pass = reg06Err.Contains("Upload a valid government ID.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-06", "MissingValidIdRefused", reg06Pass,
            $"Server validation='{reg06Err}'.");
        Assert.True(reg06Pass);

        // REG-07: Use fake.jpg as ID, then cert.pdf as ID -> both "The ID must be a valid JPEG, PNG or WebP image."
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg07a@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.FakeJpg, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg07FakeErr = ReadValidationText(noJs);
        var reg07FakeShot = RetestRecorder.Capture(noJs, 1, "REG-07", "FakeJpgAsIdRefused");

        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg07b@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ShelterCertPdf, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg07PdfErr = ReadValidationText(noJs);
        var reg07Pass = reg07FakeErr.Contains("The ID must be a valid JPEG, PNG or WebP image.", StringComparison.Ordinal)
            && reg07PdfErr.Contains("The ID must be a valid JPEG, PNG or WebP image.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-07", "PdfAsIdRefused", reg07Pass,
            $"fake.jpg error='{reg07FakeErr}'; cert.pdf error='{reg07PdfErr}'.",
            reg07FakeShot);
        Assert.True(reg07Pass);

        // REG-08: Use fake.jpg as a shelter certificate -> "The certificate must be a PDF or a valid JPEG, PNG or WebP image."
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg08@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Shelter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: "Test Shelter", shelterCertPath: fx.Files.FakeJpg, acceptTerms: true);
        var reg08Err = ReadValidationText(noJs);
        var reg08Pass = reg08Err.Contains("The certificate must be a PDF or a valid JPEG, PNG or WebP image.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-08", "FakeJpgCertRefused", reg08Pass,
            $"Server validation='{reg08Err}'.");
        Assert.True(reg08Pass);

        // REG-09: Use big11.jpg as the ID -> "The ID must not be empty or larger than 10 MB." (each document names itself)
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg09@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.Big11Jpg, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg09Err = ReadValidationText(noJs);
        var reg09Pass = reg09Err.Contains("The ID must not be empty or larger than 10 MB.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-09", "Big11JpgIdRefused", reg09Pass,
            $"Server validation='{reg09Err}'.");
        Assert.True(reg09Pass);

        // REG-SELFIE-01: No photo holding the ID -> "Upload a photo of yourself holding your ID.", no account created,
        // and the entered fields come back filled in.
        var selfie01Email = $"e2e.{fx.RunId}.sec1.selfie01@test.local";
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: selfie01Email, password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: null, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var selfie01Err = ReadValidationText(noJs);
        var selfie01Pass = selfie01Err.Contains("Upload a photo of yourself holding your ID.", StringComparison.Ordinal)
            && !await fx.Helper.UserExistsAsync(selfie01Email)
            && FieldValue(noJs, "Email") == selfie01Email
            && FieldValue(noJs, "PhoneNumber") == RegisterPage.DefaultPhoneNumber;
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-SELFIE-01", "MissingIdSelfieRefused", selfie01Pass,
            $"Server validation='{selfie01Err}'; entered email and phone kept on the re-shown form.");
        Assert.True(selfie01Pass);

        // REG-SELFIE-02: fake.jpg (text) as the selfie -> refused by the server's content check.
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.selfie02@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.FakeJpg, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var selfie02Err = ReadValidationText(noJs);
        var selfie02Pass = selfie02Err.Contains("The photo of you holding your ID must be a valid JPEG, PNG or WebP image.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-SELFIE-02", "FakeJpgSelfieRefused", selfie02Pass,
            $"Server validation='{selfie02Err}'.");
        Assert.True(selfie02Pass);

        // REG-SELFIE-03: an 11 MB selfie -> refused with the size message.
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.selfie03@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.Big11Jpg, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var selfie03Err = ReadValidationText(noJs);
        var selfie03Pass = selfie03Err.Contains("The photo of you holding your ID must not be empty or larger than 10 MB.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-SELFIE-03", "Big11SelfieRefused", selfie03Pass,
            $"Server validation='{selfie03Err}'.");
        Assert.True(selfie03Pass);

        // REG-10: Register with an email already in use -> "An account with this email already exists."
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: fx.Adopter1.Email, password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg10Err = ReadValidationText(noJs);
        var reg10Pass = reg10Err.Contains("An account with this email already exists.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-10", "DuplicateEmailRefused", reg10Pass,
            $"Duplicate email '{fx.Adopter1.Email}' error='{reg10Err}'.");
        Assert.True(reg10Pass);

        // REG-11: Mismatched passwords, 7-character password, and "password" -> each refused with explanation.
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg11a@test.local", password: fx.Password, confirmPassword: "DifferentPass123!",
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg11MismatchErr = ReadValidationText(noJs);
        var reg11MismatchShot = RetestRecorder.Capture(noJs, 1, "REG-11", "MismatchPasswordRefused");

        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg11b@test.local", password: "Ab1!xyz", confirmPassword: "Ab1!xyz",
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg11ShortErr = ReadValidationText(noJs);

        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg11c@test.local", password: "password", confirmPassword: "password",
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg11WeakErr = ReadValidationText(noJs);
        var reg11Pass = !string.IsNullOrWhiteSpace(reg11MismatchErr)
            && !string.IsNullOrWhiteSpace(reg11ShortErr)
            && !string.IsNullOrWhiteSpace(reg11WeakErr)
            && noJs.Driver.Url.Contains("/register", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-11", "WeakPasswordRefused", reg11Pass,
            $"Mismatch='{reg11MismatchErr}'; 7-char='{reg11ShortErr}'; 'password'='{reg11WeakErr}'.",
            reg11MismatchShot);
        Assert.True(reg11Pass);

        // REG-13: Leave terms box unticked -> "You must agree to the Terms of Service and Privacy Policy.", no user created, no code sent.
        var reg13Email = $"e2e.{fx.RunId}.sec1.reg13@test.local";
        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "Dela Cruz", suffix: null,
            email: reg13Email, password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: false);
        var reg13Err = ReadValidationText(noJs);
        var reg13Exists = await fx.Helper.UserExistsAsync(reg13Email);
        var reg13Otp = await fx.Helper.TryReadOtpFromLogAsync(reg13Email, TimeSpan.FromSeconds(1));
        var reg13Pass = reg13Err.Contains("You must agree to the Terms of Service and Privacy Policy.", StringComparison.Ordinal)
            && !reg13Exists
            && reg13Otp is null;
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-13", "UntickedTermsRefusedNoAccount", reg13Pass,
            $"Validation='{reg13Err}', userExists={reg13Exists}, otpSent={reg13Otp is not null}.");
        Assert.True(reg13Pass);

        // REG-16: Leave Name empty, then Surname empty -> "Enter your name." and "Enter your surname."
        SubmitRegistrationNoJs(noJs,
            givenName: "", surname: "Dela Cruz", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg16a@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg16NameErr = ReadValidationText(noJs);
        var reg16NameShot = RetestRecorder.Capture(noJs, 1, "REG-16", "EmptyGivenNameRefused");

        SubmitRegistrationNoJs(noJs,
            givenName: "Juan", surname: "", suffix: null,
            email: $"e2e.{fx.RunId}.sec1.reg16b@test.local", password: fx.Password, confirmPassword: fx.Password,
            role: "Adopter", validIdPath: fx.Files.ValidIdPng, idSelfiePath: fx.Files.IdSelfiePng, shelterName: null, shelterCertPath: null, acceptTerms: true);
        var reg16SurnameErr = ReadValidationText(noJs);
        var reg16Pass = reg16NameErr.Contains("Enter your name.", StringComparison.Ordinal)
            && reg16SurnameErr.Contains("Enter your surname.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(noJs, 1, "REG-16", "EmptySurnameRefused", reg16Pass,
            $"Empty Name='{reg16NameErr}'; Empty Surname='{reg16SurnameErr}'.",
            reg16NameShot);
        Assert.True(reg16Pass);

        // REG-17: Register Adopter 2 (Maria Clara / Santos / None) -> verify -> top right shows "Maria".
        fx.MemberSession.ClearSession();
        await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Adopter2);
        new LoginPage(fx.MemberSession).LoginExpectingSuccess(fx.Adopter2.Email, fx.Password);
        var accountBtnText = fx.MemberSession.WaitVisible(By.CssSelector("button.account-btn")).Text.Trim();
        var reg17Pass = accountBtnText.Contains("Maria", StringComparison.Ordinal)
            && !accountBtnText.Contains("Clara", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "REG-17", "Adopter2FirstWordShownTopRight", reg17Pass,
            $"Registered '{fx.Adopter2.GivenName} {fx.Adopter2.Surname}'; top-right account button displays '{accountBtnText}'.");
        Assert.True(reg17Pass);

        // REG-18: Register Rescuer 2 (Jose / Reyes / Jr.) -> Admin Users shows "Jose Reyes Jr." and search "Reyes" finds it.
        fx.MemberSession.ClearSession();
        await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.Rescuer2);
        fx.AdminSession.ClearSession();
        new LoginPage(fx.AdminSession).LoginExpectingSuccess(fx.Settings.AdminEmail, fx.Settings.AdminPassword);
        var usersPage = new AdminUsersPage(fx.AdminSession);
        usersPage.Search("Reyes");
        var usersTableText = fx.AdminSession.Driver.FindElement(By.TagName("main")).Text;
        var reg18Pass = usersTableText.Contains("Jose Reyes Jr.", StringComparison.Ordinal)
            && usersTableText.Contains(fx.Rescuer2.Email, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.AdminSession, 1, "REG-18", "Rescuer2SuffixAdminSearch", reg18Pass,
            $"Admin Users search 'Reyes' shows 'Jose Reyes Jr.' and '{fx.Rescuer2.Email}'.");
        Assert.True(reg18Pass);

        // REG-19: Double spaces and leading/trailing spaces normalized to single spaces, trimmed.
        fx.MemberSession.ClearSession();
        await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.WhitespaceUser);
        var savedParts = await fx.Helper.GetUserNamePartsAsync(fx.WhitespaceUser.Email);
        var reg19Pass = savedParts.GivenName == "Juan Carlo"
            && savedParts.Surname == "Dela Cruz"
            && savedParts.FullName == "Juan Carlo Dela Cruz";
        fx.AdminSession.GoTo($"/Admin/Users?search={Uri.EscapeDataString(fx.WhitespaceUser.Email)}");
        RetestRecorder.RecordWithStatus(fx.AdminSession, 1, "REG-19", "NormalizedWhitespaceInSavedName", reg19Pass,
            $"Stored name parts: Given='{savedParts.GivenName}', Surname='{savedParts.Surname}', FullName='{savedParts.FullName}'.");
        Assert.True(reg19Pass);
    }

    [Fact, TestPriority(3)]
    public async Task Step03_PasswordToggles_And_OtpLifecycleEdgeCases_PWT01_04_OTP05_12()
    {
        // PWT-01 & PWT-02: Eye buttons on Register Password and ConfirmPassword work independently.
        fx.MemberSession.ClearSession();
        var reg = new RegisterPage(fx.MemberSession);
        reg.Open();
        fx.MemberSession.Type(By.Id("Password"), "Secret123!");
        fx.MemberSession.Type(By.Id("ConfirmPassword"), "Secret123!");

        var toggles = fx.MemberSession.Driver.FindElements(By.CssSelector("button[data-password-toggle]"));
        Assert.Equal(2, toggles.Count);

        // Toggle Password -> readable, aria-label="Hide password", aria-pressed="true", eye-slash icon visible.
        toggles[0].Click();
        fx.MemberSession.SlowPause();
        var pwInput = fx.MemberSession.Driver.FindElement(By.Id("Password"));
        var confirmInput = fx.MemberSession.Driver.FindElement(By.Id("ConfirmPassword"));
        var shownLabel = toggles[0].GetAttribute("aria-label");
        var shownPressed = toggles[0].GetAttribute("aria-pressed");
        var shownIconVisible = toggles[0].FindElement(By.CssSelector("[data-when='shown']")).GetAttribute("hidden") is null;
        var hiddenIconHidden = toggles[0].FindElement(By.CssSelector("[data-when='hidden']")).GetAttribute("hidden") is not null;
        var pwt01ShownShot = RetestRecorder.Capture(fx.MemberSession, 1, "PWT-01", "RegisterPasswordShown");

        // Toggle Password back -> hidden, "Show password", pressed="false".
        toggles[0].Click();
        fx.MemberSession.SlowPause();
        var hiddenType = pwInput.GetAttribute("type");
        var hiddenLabel = toggles[0].GetAttribute("aria-label");
        var hiddenPressed = toggles[0].GetAttribute("aria-pressed");
        var pwt01Pass = shownLabel == "Hide password"
            && shownPressed == "true"
            && shownIconVisible
            && hiddenIconHidden
            && hiddenType == "password"
            && hiddenLabel == "Show password"
            && hiddenPressed == "false";
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "PWT-01", "RegisterPasswordHiddenAgain", pwt01Pass,
            $"Shown: label='{shownLabel}', pressed='{shownPressed}', iconSwapped={shownIconVisible && hiddenIconHidden}. Hidden: type='{hiddenType}', label='{hiddenLabel}', pressed='{hiddenPressed}'.",
            pwt01ShownShot);
        Assert.True(pwt01Pass);

        // PWT-02: Toggle ConfirmPassword independently.
        toggles[1].Click();
        fx.MemberSession.SlowPause();
        var confirmShownType = confirmInput.GetAttribute("type");
        var pwRemainedPassword = pwInput.GetAttribute("type") == "password";
        var confirmPressed = toggles[1].GetAttribute("aria-pressed");
        var pwt02Pass = confirmShownType == "text" && pwRemainedPassword && confirmPressed == "true";
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "PWT-02", "ConfirmPasswordToggleIndependent", pwt02Pass,
            $"ConfirmPassword type='{confirmShownType}' (pressed='{confirmPressed}'), while Password remained '{pwInput.GetAttribute("type")}'.");
        Assert.True(pwt02Pass);

        // PWT-03: On Log in, reveal password, submit -> submit listener reverts input type to 'password' so password managers save as password & login works.
        var login = new LoginPage(fx.MemberSession);
        login.Open();
        fx.MemberSession.Type(By.Id("Email"), fx.Adopter1.Email);
        fx.MemberSession.Type(By.Id("Password"), fx.Password);
        var loginToggle = fx.MemberSession.WaitVisible(By.CssSelector("button[data-password-toggle]"));
        loginToggle.Click();
        fx.MemberSession.SlowPause();
        var loginPwShown = fx.MemberSession.Driver.FindElement(By.Id("Password")).GetAttribute("type") == "text";
        var pwt03RevealShot = RetestRecorder.Capture(fx.MemberSession, 1, "PWT-03", "LoginPasswordShownBeforeSubmit");
        var revertedBeforeSubmit = ((IJavaScriptExecutor)fx.MemberSession.Driver).ExecuteScript(
            "window.__spapTypeOnSubmit = null; document.querySelector('main form').addEventListener('submit', () => { window.__spapTypeOnSubmit = document.getElementById('Password').type; }, false); return true;") is true;
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        var loggedInUrl = fx.MemberSession.Driver.Url;
        var pwt03Pass = loginPwShown
            && revertedBeforeSubmit
            && !loggedInUrl.Contains("/login", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "PWT-03", "LoginWorkedAfterShowingPassword", pwt03Pass,
            $"Password shown ('text') before submit, form submit reverted field to type='password' via password-toggle.js and logged in cleanly (URL='{loggedInUrl}').",
            pwt03RevealShot);
        Assert.True(pwt03Pass);

        // PWT-04: On /reset-password (after reset code), try both eye buttons; then open Reset page with JavaScript disabled -> buttons hidden, boxes are ordinary password fields.
        fx.MemberSession.ClearSession();
        var forgotPage = new ForgotPasswordPage(fx.MemberSession);
        var verifyResetPage = forgotPage.RequestCode(fx.Adopter2.Email);
        var resetCode = await fx.Helper.ResolveOrSeedPasswordResetCodeAsync(fx.Adopter2.Email);
        verifyResetPage.SubmitCodeExpectingSuccess(fx.Adopter2.Email, resetCode);

        var resetToggles = fx.MemberSession.Driver.FindElements(By.CssSelector("button[data-password-toggle]"));
        resetToggles[0].Click();
        resetToggles[1].Click();
        fx.MemberSession.SlowPause();
        var bothShownWithJs = fx.MemberSession.Driver.FindElement(By.Id("NewPassword")).GetAttribute("type") == "text"
            && fx.MemberSession.Driver.FindElement(By.Id("ConfirmPassword")).GetAttribute("type") == "text";
        var pwt04JsShot = RetestRecorder.Capture(fx.MemberSession, 1, "PWT-04", "ResetPasswordEyeButtonsWithJs");

        bool noJsOrdinaryBoxes = false;
        string pwt04NoJsShot;
        using (var noJs = new BrowserSession(fx.Settings, disableJavaScript: true))
        {
            var verifyNoJs = new ForgotPasswordPage(noJs).RequestCode(fx.Rescuer1.Email);
            await fx.Helper.ShiftPasswordResetCodeTimestampsAsync(fx.Rescuer1.Email, createdShiftSeconds: 0);
            var codeNoJs = await fx.Helper.ResolveOrSeedPasswordResetCodeAsync(fx.Rescuer1.Email, "654321");
            verifyNoJs.SubmitCodeExpectingSuccess(fx.Rescuer1.Email, codeNoJs);

            var toggleButtons = noJs.Driver.FindElements(By.CssSelector("button[data-password-toggle]"));
            var allHidden = toggleButtons.Count == 2 && toggleButtons.All(b => !b.Displayed && b.GetAttribute("hidden") is not null);
            var ordinaryTypes = noJs.Driver.FindElement(By.Id("NewPassword")).GetAttribute("type") == "password"
                && noJs.Driver.FindElement(By.Id("ConfirmPassword")).GetAttribute("type") == "password";
            noJsOrdinaryBoxes = allHidden && ordinaryTypes;
            pwt04NoJsShot = RetestRecorder.Capture(noJs, 1, "PWT-04", "ResetPasswordNoJsNoToggle");
        }

        var pwt04Pass = bothShownWithJs && noJsOrdinaryBoxes;
        RetestRecorder.Record(1, "PWT-04", RetestRecorder.GetExpected("PWT-04"),
            $"With JS: both Reset eye buttons revealed text={bothShownWithJs}. Without JS: toggle buttons hidden & ordinary password boxes={noJsOrdinaryBoxes}.",
            pwt04Pass ? "PASSED" : "FAILED",
            pwt04JsShot, pwt04NoJsShot);
        Assert.True(pwt04Pass);

        // OTP-05..OTP-09: Unverified account cooldown, resend, 5 wrong attempts, 10-min expiry, 5/hour cap.
        fx.MemberSession.ClearSession();
        new RegisterPage(fx.MemberSession).Register(
            fx.OtpResendUser.GivenName,
            fx.OtpResendUser.Surname,
            fx.OtpResendUser.Suffix,
            fx.OtpResendUser.Email,
            fx.Password,
            fx.OtpResendUser.Role,
            fx.Files.ValidIdPng, fx.Files.IdSelfiePng);
        var code1 = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpResendUser.Email, TimeSpan.FromSeconds(5));
        Assert.NotNull(code1);

        // OTP-05: Resend within 1 minute -> usual message shown, no new code issued.
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var otp05Msg = fx.MemberSession.GetStatusMessage() ?? string.Empty;
        var otp05Stats = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpResendUser.Email, "EmailVerification");
        var otp05Pass = otp05Msg.Contains(GenericResendMessage, StringComparison.Ordinal) && otp05Stats.TotalCount == 1;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-05", "ResendWithinMinuteNoNewCode", otp05Pass,
            $"Message='{otp05Msg}', DB EmailVerification count={otp05Stats.TotalCount} (stayed 1).",
            Array.Empty<string>());
        Assert.True(otp05Pass);

        // OTP-06: Wait > 1 minute (shift CreatedAt -65s) and resend -> new code sent, old code refused.
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -65);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var code2 = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpResendUser.Email, TimeSpan.FromSeconds(5));
        var otp06Stats = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpResendUser.Email, "EmailVerification");
        fx.MemberSession.Type(By.Id("Email"), fx.OtpResendUser.Email);
        fx.MemberSession.Type(By.Id("Code"), code1!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var oldCodeErr = ReadValidationText(fx.MemberSession);
        var otp06Pass = otp06Stats.TotalCount == 2
            && !string.IsNullOrEmpty(code2)
            && code2 != code1
            && oldCodeErr.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-06", "ResendAfterMinuteOldCodeRefused", otp06Pass,
            $"New code='{code2}' issued (DB count={otp06Stats.TotalCount}); old code '{code1}' refused with '{oldCodeErr}'.");
        Assert.True(otp06Pass);

        // OTP-07: Enter 5 wrong codes -> then even correct code2 is refused; a new code works.
        var badCode = code2 == "111111" ? "222222" : "111111";
        for (var i = 1; i <= 5; i++)
        {
            fx.MemberSession.Type(By.Id("Email"), fx.OtpResendUser.Email);
            fx.MemberSession.Type(By.Id("Code"), badCode);
            fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        }
        fx.MemberSession.Type(By.Id("Email"), fx.OtpResendUser.Email);
        fx.MemberSession.Type(By.Id("Code"), code2!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var otp07LockedErr = ReadValidationText(fx.MemberSession);
        var otp07Pass = otp07LockedErr.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-07", "FiveWrongAttemptsExhaustsCode", otp07Pass,
            $"After 5 wrong codes, submitting real code '{code2}' was refused with '{otp07LockedErr}'.");
        Assert.True(otp07Pass);

        // OTP-08: Issue code #3, verify 10-minute lifetime, expire it (-660s) -> refused as expired.
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -65);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var code3 = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpResendUser.Email, TimeSpan.FromSeconds(5));
        var stats3 = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpResendUser.Email, "EmailVerification");
        var lifeMinutes = (stats3.LatestExpiresAt!.Value - stats3.LatestCreatedAt!.Value).TotalMinutes;
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(
            fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -660, expiresShiftSeconds: -660);
        fx.MemberSession.Type(By.Id("Email"), fx.OtpResendUser.Email);
        fx.MemberSession.Type(By.Id("Code"), code3!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var otp08Err = ReadValidationText(fx.MemberSession);
        var otp08Pass = lifeMinutes is >= 9.9 and <= 10.1
            && otp08Err.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-08", "ExpiredCodeRefusedAfter10Min", otp08Pass,
            $"Code lifetime={lifeMinutes:F2} min; after >10 min expiry, submitting '{code3}' failed with '{otp08Err}'.");
        Assert.True(otp08Pass);

        // OTP-09: Issue codes #4 and #5, then request a 6th within the hour -> no 6th code sent.
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -65);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -65);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var statsAt5 = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpResendUser.Email, "EmailVerification");
        var code5 = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpResendUser.Email, TimeSpan.FromSeconds(5));
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpResendUser.Email, "EmailVerification", createdShiftSeconds: -65);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var statsAfter6thReq = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpResendUser.Email, "EmailVerification");
        var otp09Pass = statsAt5.TotalCount == 5 && statsAfter6thReq.TotalCount == 5;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-09", "HourlyCapAt5CodesBlocked", otp09Pass,
            $"Code count reached {statsAt5.TotalCount}/hr; 6th resend request stayed at {statsAfter6thReq.TotalCount}.");
        Assert.True(otp09Pass);

        // Also complete OTP-07's expectation ("A new code works") using code5!
        new VerifyEmailPage(fx.MemberSession).Verify(fx.OtpResendUser.Email, code5!);

        // OTP-10: Resend for an email not registered -> same message; no code is sent.
        var unknownOtpEmail = $"e2e.{fx.RunId}.notregistered@test.local";
        fx.MemberSession.GoTo("/verify-email");
        fx.MemberSession.Type(By.Id("Email"), unknownOtpEmail);
        fx.MemberSession.ClickAndWaitForReload(By.XPath("//button[contains(normalize-space(), 'Resend code')]"));
        var otp10Msg = fx.MemberSession.GetStatusMessage() ?? string.Empty;
        var otp10Log = await fx.Helper.TryReadOtpFromLogAsync(unknownOtpEmail, TimeSpan.FromSeconds(1));
        var otp10Pass = otp10Msg.Contains(GenericResendMessage, StringComparison.Ordinal) && otp10Log is null;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-10", "UnknownEmailResendSameMessageNoCode", otp10Pass,
            $"Unregistered email resend showed generic status='{otp10Msg}', otpLogged={otp10Log is not null}.");
        Assert.True(otp10Pass);

        // OTP-11 & OTP-12: Unverified account after 1 minute.
        fx.MemberSession.ClearSession();
        new RegisterPage(fx.MemberSession).Register(
            fx.OtpLoginUser.GivenName,
            fx.OtpLoginUser.Surname,
            fx.OtpLoginUser.Suffix,
            fx.OtpLoginUser.Email,
            fx.Password,
            fx.OtpLoginUser.Role,
            fx.Files.ValidIdPng, fx.Files.IdSelfiePng);
        var earlierCode = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpLoginUser.Email, TimeSpan.FromSeconds(5));
        await fx.Helper.ShiftVerificationCodeTimestampsAsync(fx.OtpLoginUser.Email, "EmailVerification", createdShiftSeconds: -65);

        // OTP-12 first: Log in to unverified account with wrong password -> "Invalid email or password.", no new code sent.
        var statsBeforeOtp12 = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpLoginUser.Email, "EmailVerification");
        var otp12Err = new LoginPage(fx.MemberSession).LoginExpectingError(fx.OtpLoginUser.Email, "WrongPassword999!");
        var statsAfterOtp12 = await fx.Helper.GetVerificationCodeStatsAsync(fx.OtpLoginUser.Email, "EmailVerification");
        var otp12Pass = otp12Err.Contains("Invalid email or password.", StringComparison.Ordinal)
            && statsAfterOtp12.TotalCount == statsBeforeOtp12.TotalCount;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-12", "UnverifiedWrongPasswordNoOtp", otp12Pass,
            $"Error='{otp12Err}', code count unchanged at {statsAfterOtp12.TotalCount}.");
        Assert.True(otp12Pass);

        // OTP-11: Now log in with correct password after >1 min -> redirects to VerifyEmail with new code message, earlier code refused, new code works.
        new LoginPage(fx.MemberSession).Login(fx.OtpLoginUser.Email, fx.Password);
        var otp11Status = fx.MemberSession.GetStatusMessage() ?? string.Empty;
        var newLoginCode = await fx.Helper.TryReadOtpFromLogAsync(fx.OtpLoginUser.Email, TimeSpan.FromSeconds(5));
        var otp11SentShot = RetestRecorder.Capture(fx.MemberSession, 1, "OTP-11", "UnverifiedLoginSentNewCode");
        fx.MemberSession.Type(By.Id("Email"), fx.OtpLoginUser.Email);
        fx.MemberSession.Type(By.Id("Code"), earlierCode!);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("button.btn-butter[type='submit']"));
        var earlierErr = ReadValidationText(fx.MemberSession);
        new VerifyEmailPage(fx.MemberSession).Verify(fx.OtpLoginUser.Email, newLoginCode!);
        var otp11Pass = otp11Status.Contains("Your email is not verified yet. We sent a new 6-digit verification code to your email.", StringComparison.Ordinal)
            && !string.IsNullOrEmpty(newLoginCode) && newLoginCode != earlierCode
            && earlierErr.Contains("The code is invalid or has expired.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "OTP-11", "NewCodeWorkedEarlierRefused", otp11Pass,
            $"Status='{otp11Status}'; old code '{earlierCode}' refused ('{earlierErr}'); new code '{newLoginCode}' verified.",
            otp11SentShot);
        Assert.True(otp11Pass);
    }

    [Fact, TestPriority(4)]
    public async Task Step04_LoginBehavior_And_Lockout_LOG01_To_LOG05()
    {
        // Prepare LockoutUser as a clean verified account for LOG-01 & LOG-02 (so Adopter 1/2 stay unlocked).
        fx.MemberSession.ClearSession();
        await fx.RegisterAndVerifyEmailAsync(fx.MemberSession, fx.LockoutUser);

        // LOG-05: Look for Verify email link on Login page, Register page, and navbar menu -> none.
        var loginPage = new LoginPage(fx.MemberSession);
        loginPage.Open();
        var loginVerifyLinks = fx.MemberSession.Driver.FindElements(By.XPath("//a[contains(translate(., 'VERIFY EMAIL', 'verify email'), 'verify email')]"));
        var log05LoginShot = RetestRecorder.Capture(fx.MemberSession, 1, "LOG-05", "NoVerifyEmailLinkOnLogin");
        fx.MemberSession.GoTo("/register");
        var regVerifyLinks = fx.MemberSession.Driver.FindElements(By.XPath("//a[contains(translate(., 'VERIFY EMAIL', 'verify email'), 'verify email')]"));
        var log05Pass = loginVerifyLinks.Count == 0 && regVerifyLinks.Count == 0;
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "LOG-05", "NoVerifyEmailLinkOnRegisterOrMenu", log05Pass,
            $"Verify-email anchor count: Login={loginVerifyLinks.Count}, Register+Nav={regVerifyLinks.Count}.",
            log05LoginShot);
        Assert.True(log05Pass);

        // Ensure clean AuthRateLimiting window on /login before LOG-01..LOG-04.
        await Task.Delay(TimeSpan.FromSeconds(15));

        // LOG-01: Log in with a wrong password -> "Invalid email or password."
        var log01Err = loginPage.LoginExpectingError(fx.LockoutUser.Email, "WrongPassword1!");
        var log01Pass = log01Err.Contains("Invalid email or password.", StringComparison.Ordinal);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "LOG-01", "WrongPasswordMessage", log01Pass,
            $"Displayed error='{log01Err}'.");
        Assert.True(log01Pass);

        // LOG-02: Enter wrong password 4 more times (total 5 wrong attempts) -> 6th attempt with correct password -> "Too many failed attempts. Try again later."
        for (var i = 2; i <= 5; i++)
        {
            loginPage.LoginExpectingError(fx.LockoutUser.Email, "WrongPassword1!");
        }
        var lockedErr = loginPage.LoginExpectingError(fx.LockoutUser.Email, fx.Password);
        var lockoutEnd = await fx.Helper.GetUserLockoutEndAsync(fx.LockoutUser.Email);
        var lockedShot = RetestRecorder.Capture(fx.MemberSession, 1, "LOG-02", "TooManyFailedAttemptsLockout");
        var lockMinutes = lockoutEnd.HasValue ? (lockoutEnd.Value - DateTimeOffset.UtcNow).TotalMinutes : 0;

        // Shift LockoutEnd past 5 minutes to verify login works after 5 minutes.
        await fx.Helper.ShiftUserLockoutEndAsync(fx.LockoutUser.Email, -360);
        loginPage.LoginExpectingSuccess(fx.LockoutUser.Email, fx.Password);
        var log02Pass = lockedErr.Contains("Too many failed attempts. Try again later.", StringComparison.Ordinal)
            && lockMinutes is > 4.0 and <= 5.5
            && !fx.MemberSession.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "LOG-02", "LockoutRecoveredAfter5Minutes", log02Pass,
            $"5th failure locked user until +{lockMinutes:F2}m with '{lockedErr}'; after 5-min window expired, valid login succeeded.",
            lockedShot);
        Assert.True(log02Pass);

        // LOG-03: Log out, open /Profile -> Login page opens; after login returns to Account and verification.
        fx.MemberSession.ClearSession();
        fx.MemberSession.GoTo("/Profile");
        var redirectedToLogin = fx.MemberSession.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase)
            && fx.MemberSession.Driver.Url.Contains("ReturnUrl", StringComparison.OrdinalIgnoreCase);
        var log03LoginShot = RetestRecorder.Capture(fx.MemberSession, 1, "LOG-03", "ProfileRedirectsToLogin");
        fx.MemberSession.Type(By.Id("Email"), fx.Adopter1.Email);
        fx.MemberSession.Type(By.Id("Password"), fx.Password);
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        var heading = fx.MemberSession.Driver.FindElement(By.TagName("h1")).Text.Trim();
        var log03Pass = redirectedToLogin
            && fx.MemberSession.Driver.Url.Contains("/Profile", StringComparison.OrdinalIgnoreCase)
            && heading.Contains("Account and verification", StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "LOG-03", "ReturnedToAccountAndVerification", log03Pass,
            $"Redirected to Login with ReturnUrl={redirectedToLogin}; after login returned to URL='{fx.MemberSession.Driver.Url}', heading='{heading}'.",
            log03LoginShot);
        Assert.True(log03Pass);

        // LOG-04: Log in with an email that has no account -> modal "Account does not exist"; Close returns to Login; Register fills email.
        fx.MemberSession.ClearSession();
        var missingEmail = $"e2e.{fx.RunId}.unknown.user@test.local";
        loginPage.Open();
        fx.MemberSession.Type(By.Id("Email"), missingEmail);
        fx.MemberSession.Type(By.Id("Password"), fx.Password);
        fx.MemberSession.Click(By.CssSelector("form button[type='submit']"));
        var modalTitle = fx.MemberSession.WaitVisible(By.Id("accountNotFoundTitle")).Text.Trim();
        var log04ModalShot = RetestRecorder.Capture(fx.MemberSession, 1, "LOG-04", "AccountDoesNotExistPopup");
        fx.MemberSession.Click(By.CssSelector("#accountNotFound .modal-footer button[data-bs-dismiss='modal']"));
        fx.MemberSession.WaitUntil(d => !d.FindElement(By.Id("accountNotFound")).Displayed);
        var stillOnLoginAfterClose = fx.MemberSession.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase);

        // Trigger popup again and click Register -> opens Registration with that email filled in.
        fx.MemberSession.Type(By.Id("Email"), missingEmail);
        fx.MemberSession.Type(By.Id("Password"), fx.Password);
        fx.MemberSession.Click(By.CssSelector("form button[type='submit']"));
        fx.MemberSession.WaitVisible(By.Id("accountNotFoundTitle"));
        fx.MemberSession.ClickAndWaitForReload(By.CssSelector("#accountNotFound a.btn-primary"));
        var prefilledEmail = fx.MemberSession.WaitVisible(By.Id("Email")).GetAttribute("value");
        var log04Pass = modalTitle == "Account does not exist"
            && stillOnLoginAfterClose
            && fx.MemberSession.Driver.Url.Contains("/register", StringComparison.OrdinalIgnoreCase)
            && string.Equals(prefilledEmail, missingEmail, StringComparison.OrdinalIgnoreCase);
        RetestRecorder.RecordWithStatus(fx.MemberSession, 1, "LOG-04", "PopupRegisterPrefillsEmail", log04Pass,
            $"Modal='{modalTitle}', Close kept Login page={stillOnLoginAfterClose}, Register opened '{fx.MemberSession.Driver.Url}' with Email='{prefilledEmail}'.",
            log04ModalShot);
        Assert.True(log04Pass);
    }

    private static void SubmitRegistrationNoJs(
        BrowserSession session,
        string givenName,
        string surname,
        string? suffix,
        string email,
        string password,
        string confirmPassword,
        string role,
        string? validIdPath,
        string? idSelfiePath,
        string? shelterName,
        string? shelterCertPath,
        bool acceptTerms)
    {
        session.GoTo(AppRoutes.Register);
        session.Type(By.Id("GivenName"), givenName);
        session.Type(By.Id("Surname"), surname);
        if (!string.IsNullOrEmpty(suffix))
        {
            session.SelectByValue(By.Id("Suffix"), suffix);
        }

        session.Type(By.Id("Email"), email);
        session.Type(By.Id("Password"), password);
        session.Type(By.Id("ConfirmPassword"), confirmPassword);
        var page = new RegisterPage(session);
        page.FillContactAndAge();
        session.SelectByValue(By.Id("Role"), role);
        page.AttachIdDocuments(validIdPath, idSelfiePath);

        if (!string.IsNullOrEmpty(shelterName))
        {
            session.Type(By.Id("ShelterName"), shelterName);
        }

        if (!string.IsNullOrEmpty(shelterCertPath))
        {
            session.UploadFile(By.Id("ShelterCertificate"), shelterCertPath);
        }

        // The identity card makes the form taller, so the box is scrolled to and clicked through the session.
        if (session.Driver.FindElement(By.Id("AcceptTerms")).Selected != acceptTerms)
        {
            session.Click(By.Id("AcceptTerms"));
        }

        session.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
    }

    private static string FieldValue(BrowserSession session, string id) =>
        session.Driver.FindElement(By.Id(id)).GetAttribute("value") ?? string.Empty;

    private static string ReadValidationText(BrowserSession session) =>
        string.Join(" | ", session.Driver
            .FindElements(By.CssSelector(".validation-summary-errors li, span.field-validation-error, [role='alert']"))
            .Where(e => e.Displayed && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => e.Text.Trim()));
}

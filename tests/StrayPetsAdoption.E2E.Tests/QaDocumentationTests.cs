using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;
using StrayPetsAdoption.E2E.Tests.PageObjects;
using Xunit.Abstractions;

namespace StrayPetsAdoption.E2E.Tests;

public sealed class QaDocumentationFixture : IDisposable
{
    public E2ESettings Settings { get; }
    public OtpAndDbHelper Helper { get; }
    public BrowserSession Browser { get; }
    public string QaScreenshotsDir { get; }

    public QaDocumentationFixture()
    {
        // Keep Google Chrome visible throughout the QA test sequence.
        Environment.SetEnvironmentVariable("E2E_HEADLESS", "false");
        Settings = E2ESettings.Load();
        Settings.EnsureAdminCredentials();
        Helper = new OtpAndDbHelper(Settings);
        Browser = new BrowserSession(Settings);
        Browser.SetWideViewport();

        QaScreenshotsDir = Path.Combine(FindRepoRoot(), "QA_Screenshots");
        Directory.CreateDirectory(QaScreenshotsDir);
    }

    public string SaveEvidenceScreenshot(string fileName)
    {
        var path = Path.Combine(QaScreenshotsDir, fileName);
        ((ITakesScreenshot)Browser.Driver).GetScreenshot().SaveAsFile(path);
        return path;
    }

    public void Pause(int milliseconds = 2500) => Thread.Sleep(milliseconds);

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

    public void Dispose() => Browser.Dispose();
}

[TestCaseOrderer("StrayPetsAdoption.E2E.Tests.Infrastructure.PriorityOrderer", "StrayPetsAdoption.E2E.Tests")]
public sealed class QaDocumentationTests(QaDocumentationFixture fx, ITestOutputHelper output)
    : IClassFixture<QaDocumentationFixture>
{
    private const string MemberPassword = "TestPass123!";

    private async Task<ReusableMemberAccount> GetExistingMemberAsync()
    {
        var member = await fx.Helper.FindReusableVerifiedMemberAsync("Adopter")
            ?? await fx.Helper.FindReusableVerifiedMemberAsync("Rescuer")
            ?? throw new InvalidOperationException(
                "No existing verified non-suspended test member account found in database.");
        return member;
    }

    [Fact, TestPriority(1)]
    public async Task TC01_Login_With_Valid_Credentials()
    {
        var member = await GetExistingMemberAsync();
        output.WriteLine($"Using existing verified {member.Role} account: {member.Email} ({member.GivenName} {member.Surname})");

        fx.Browser.ClearSession();
        fx.Browser.GoTo("/Account/Login");
        fx.Browser.WaitVisible(By.Id("Email"));
        fx.Pause(2500);

        fx.Browser.Type(By.Id("Email"), member.Email);
        fx.Pause(1500);
        fx.Browser.Type(By.Id("Password"), MemberPassword);
        fx.Pause(2500);

        var step1Shot = fx.SaveEvidenceScreenshot("TC-01_1_Login_Credentials_Entered.png");
        output.WriteLine($"Screenshot 1: {step1Shot}");

        fx.Browser.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        fx.Browser.WaitUntil(
            d => !d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            $"Expected redirect away from /Account/Login for {member.Email}");
        fx.Pause(3000);

        var nav = new NavBarComponent(fx.Browser);
        var accountLabel = nav.GetAccountButtonLabel();
        var badge = nav.GetWideBarVerifiedBadge();
        Assert.Contains(member.GivenName.Split(' ')[0], accountLabel, StringComparison.OrdinalIgnoreCase);

        var step2Shot = fx.SaveEvidenceScreenshot("TC-01_2_Logged_In_Landing.png");
        output.WriteLine($"Redirected URL: {fx.Browser.Driver.Url}");
        output.WriteLine($"Header account button: '{accountLabel}', Verified badge: '{badge ?? "none"}'");
        output.WriteLine($"Screenshot 2: {step2Shot}");

        // Clean sign-out before TC-02
        nav.Logout();
        fx.Pause(1500);
    }

    [Fact, TestPriority(2)]
    public async Task TC02_Login_With_Invalid_Credentials()
    {
        var member = await GetExistingMemberAsync();
        output.WriteLine($"Testing invalid password (single attempt) for existing account: {member.Email}");

        fx.Browser.ClearSession();
        fx.Browser.GoTo("/Account/Login");
        fx.Browser.WaitVisible(By.Id("Email"));
        fx.Pause(2500);

        fx.Browser.Type(By.Id("Email"), member.Email);
        fx.Pause(1500);
        fx.Browser.Type(By.Id("Password"), "InvalidPass999!");
        fx.Pause(2500);

        var step1Shot = fx.SaveEvidenceScreenshot("TC-02_1_Invalid_Credentials_Entered.png");
        output.WriteLine($"Screenshot 1: {step1Shot}");

        fx.Browser.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        var alert = fx.Browser.WaitVisible(By.CssSelector(".validation-summary-errors li, [role='alert']"));
        fx.Pause(3000);

        var errorMessage = alert.Text.Trim();
        Assert.Contains("/Account/Login", fx.Browser.Driver.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Invalid email or password.", errorMessage);

        var step2Shot = fx.SaveEvidenceScreenshot("TC-02_2_Invalid_Credentials_Error.png");
        output.WriteLine($"Current URL (access rejected): {fx.Browser.Driver.Url}");
        output.WriteLine($"Displayed error message: '{errorMessage}'");
        output.WriteLine($"Screenshot 2: {step2Shot}");
    }

    [Fact, TestPriority(3)]
    public void TC03_Access_User_List_Module_As_Administrator()
    {
        output.WriteLine($"Logging in as Administrator: {fx.Settings.AdminEmail}");

        fx.Browser.ClearSession();
        fx.Browser.GoTo("/Account/Login");
        fx.Browser.WaitVisible(By.Id("Email"));
        fx.Pause(2500);

        fx.Browser.Type(By.Id("Email"), fx.Settings.AdminEmail);
        fx.Pause(1500);
        fx.Browser.Type(By.Id("Password"), fx.Settings.AdminPassword);
        fx.Pause(2500);

        var step1Shot = fx.SaveEvidenceScreenshot("TC-03_1_Admin_Credentials_Entered.png");
        output.WriteLine($"Screenshot 1: {step1Shot}");

        fx.Browser.ClickAndWaitForReload(By.CssSelector("form button[type='submit']"));
        fx.Browser.WaitUntil(
            d => d.Url.Contains("/Admin/Dashboard", StringComparison.OrdinalIgnoreCase)
                || !d.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            "Expected Administrator redirect after login.");
        fx.Pause(3000);

        var step2Shot = fx.SaveEvidenceScreenshot("TC-03_2_Admin_Dashboard.png");
        output.WriteLine($"Admin landing URL: {fx.Browser.Driver.Url}");
        output.WriteLine($"Screenshot 2: {step2Shot}");

        // Navigate visibly to the Users module via the UI link.
        var usersLink = fx.Browser.Driver.FindElements(By.CssSelector("header a[href*='/Admin/Users'], main a[href*='/Admin/Users']"))
            .FirstOrDefault(e => e.Displayed);
        if (usersLink is not null)
        {
            fx.Browser.ScrollIntoView(usersLink);
            fx.Pause(1000);
            usersLink.Click();
        }
        else
        {
            var nav = new NavBarComponent(fx.Browser);
            nav.OpenAccountMenu();
            fx.Pause(1500);
            fx.Browser.Click(By.CssSelector("ul.account-menu a[href*='/Admin/Users']"));
        }

        fx.Browser.WaitVisible(By.XPath("//h1[normalize-space()='Users']"));
        fx.Pause(3000);

        var rows = fx.Browser.Driver.FindElements(By.CssSelector("table tbody tr"));
        Assert.NotEmpty(rows);

        var step3Shot = fx.SaveEvidenceScreenshot("TC-03_3_Admin_User_List.png");
        output.WriteLine($"User List URL: {fx.Browser.Driver.Url}");
        output.WriteLine($"Visible user rows on first page: {rows.Count}");
        output.WriteLine($"Screenshot 3: {step3Shot}");

        // Clean sign-out at end of session
        var navBar = new NavBarComponent(fx.Browser);
        navBar.Logout();
        fx.Pause(1500);
    }
}

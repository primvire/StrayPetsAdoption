using System.Text.Json;
using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests;

[Trait("Category", "Section17EmailQA")]
public sealed class Section17UrgentEmailQaTest : IDisposable
{
    private readonly E2ESettings _settings = E2ESettings.Load();
    private readonly BrowserSession _session;
    private readonly string _outDir;
    private readonly string _runId = DateTimeOffset.UtcNow.ToString("HHmmss");

    public Section17UrgentEmailQaTest()
    {
        _session = new BrowserSession(_settings);
        if (!_settings.Headless)
        {
            _session.Driver.Manage().Window.Position = new System.Drawing.Point(40, 40);
            _session.Driver.Manage().Window.Size = new System.Drawing.Size(1100, 900);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StrayPetsAdoption.slnx")))
        {
            dir = dir.Parent;
        }
        _outDir = Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "QA_Section17_Screenshots");
        Directory.CreateDirectory(_outDir);
    }

    [Fact]
    public void Urgent_stray_report_emails_all_verified_rescuers_and_shelters()
    {
        var logPath = _settings.AppLogPath ?? "/tmp/spap-qa17-email.log";
        var initialLen = File.Exists(logPath) ? new FileInfo(logPath).Length : 0L;

        _session.GoTo("/report-stray");
        var summary = $"Urgent Email QA {_runId}";
        _session.WaitVisible(By.Id("ConditionSummary")).SendKeys(summary);
        _session.WaitVisible(By.Id("Description")).SendKeys("Injured stray cat near corner store needing immediate rescue.");
        _session.WaitVisible(By.Id("City")).SendKeys("Quezon City");
        _session.WaitVisible(By.Id("Landmark")).SendKeys("Beside Philcoa footbridge");
        _session.WaitVisible(By.Id("ReporterName")).SendKeys("Alex");
        _session.WaitVisible(By.Id("GuardianContact")).SendKeys("09171234567");

        var submitBtn = _session.Driver.FindElement(By.CssSelector("form[action='/report-stray'] button[type='submit']"));
        ((IJavaScriptExecutor)_session.Driver).ExecuteScript("arguments[0].scrollIntoView({block:'center'}); arguments[0].click();", submitBtn);
        _session.WaitUntil(_ => _session.Driver.Url.Contains("/report-stray/sent/", StringComparison.OrdinalIgnoreCase));

        // Poll app log for the urgent emails sent to both verified rescuer & verified shelter.
        string newLog = string.Empty;
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(logPath))
            {
                using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                fs.Seek(Math.Min(initialLen, fs.Length), SeekOrigin.Begin);
                using var sr = new StreamReader(fs);
                newLog = sr.ReadToEnd();
                if (newLog.Contains("rescuer@test.local", StringComparison.OrdinalIgnoreCase)
                    && newLog.Contains("shelter@test.local", StringComparison.OrdinalIgnoreCase)
                    && newLog.Contains("[URGENT]", StringComparison.Ordinal))
                {
                    break;
                }
            }
            Thread.Sleep(250);
        }

        Assert.Contains("[URGENT]", newLog, StringComparison.Ordinal);
        Assert.Contains("rescuer@test.local", newLog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("shelter@test.local", newLog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(summary, newLog, StringComparison.Ordinal);
        Assert.DoesNotContain("adopter@test.local", newLog, StringComparison.OrdinalIgnoreCase);

        // Log in as verified rescuer and verify alert in /rescue-alerts.
        _session.GoTo("/login");
        _session.WaitVisible(By.Id("Email")).SendKeys("rescuer@test.local");
        _session.WaitVisible(By.Id("Password")).SendKeys("DevPass123!");
        var loginBtn = _session.Driver.FindElement(By.CssSelector("main form button[type='submit']"));
        ((IJavaScriptExecutor)_session.Driver).ExecuteScript("arguments[0].click();", loginBtn);
        _session.WaitUntil(_ => !_session.Driver.Url.Contains("/login", StringComparison.OrdinalIgnoreCase));

        _session.GoTo("/rescue-alerts");
        _session.WaitUntil(_ => _session.Driver.PageSource.Contains(summary, StringComparison.Ordinal));
        var shotPath = Path.Combine(_outDir, "S17-26_urgent-stray-email.png");
        ((ITakesScreenshot)_session.Driver).GetScreenshot().SaveAsFile(shotPath);

        var result = new
        {
            TestId = "S17-26",
            Feature = "Urgent Stray Report Email Notifications",
            Scenario = "Verify submitting a stray report dispatches an [URGENT] email to all Verified Rescuers and Verified Shelters while excluding Adopters.",
            Preconditions = "App running with console email logging; verified Rescuer (rescuer@test.local) and verified Shelter (shelter@test.local) exist.",
            Steps = "1. Open /report-stray logged out and submit an urgent stray cat alert.\n2. Inspect application email logs for [URGENT] notification dispatches.\n3. Log in as rescuer@test.local and open /rescue-alerts.",
            Expected = "Both verified Rescuer and verified Shelter receive [URGENT] emails with location/details; Adopter receives none; alert appears in /rescue-alerts.",
            Actual = $"Submitted '{summary}'; confirmed [URGENT] emails dispatched to rescuer@test.local and shelter@test.local (adopter@test.local excluded) and verified alert on /rescue-alerts.",
            Status = "PASS",
            ScreenshotFile = shotPath
        };
        File.WriteAllText(Path.Combine(_outDir, "s17-26-result.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }

    public void Dispose() => _session.Dispose();
}

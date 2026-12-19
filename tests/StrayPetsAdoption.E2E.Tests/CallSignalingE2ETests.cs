using OpenQA.Selenium;
using StrayPetsAdoption.E2E.Tests.Infrastructure;

namespace StrayPetsAdoption.E2E.Tests;

/// <summary>
/// Visible two-browser WebRTC E2E test verifying bidirectional Video Call, Voice Call,
/// and rapid follow-up calls without lingering "Busy / already on a call" errors.
/// </summary>
public sealed class CallSignalingE2ETests : IDisposable
{
    private readonly E2ESettings _settings = E2ESettings.Load();
    private readonly BrowserSession _rescuerSession;
    private readonly BrowserSession _adopterSession;

    public CallSignalingE2ETests()
    {
        _rescuerSession = new BrowserSession(_settings, enableFakeMedia: true);
        _adopterSession = new BrowserSession(_settings, enableFakeMedia: true);

        // Position side-by-side when running in visible Chrome so both callers can be watched live.
        if (!_settings.Headless)
        {
            _rescuerSession.Driver.Manage().Window.Position = new System.Drawing.Point(20, 40);
            _rescuerSession.Driver.Manage().Window.Size = new System.Drawing.Size(700, 900);
            _adopterSession.Driver.Manage().Window.Position = new System.Drawing.Point(730, 40);
            _adopterSession.Driver.Manage().Window.Size = new System.Drawing.Size(700, 900);
        }
    }

    [Fact]
    public void Bidirectional_video_and_voice_calls_connect_and_reset_cleanly()
    {
        LoginViaLowercaseRoute(_rescuerSession, "rescuer@test.local", "DevPass123!");
        LoginViaLowercaseRoute(_adopterSession, "adopter@test.local", "DevPass123!");

        // Open the first shared conversation between Rescuer and Adopter.
        _rescuerSession.GoTo("/messages");
        var rescuerThreads = _rescuerSession.Driver.FindElements(By.CssSelector("a[href^='/messages/']"))
            .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _adopterSession.GoTo("/messages");
        var conversationPath = _adopterSession.Driver.FindElements(By.CssSelector("a[href^='/messages/']"))
            .Select(a => new Uri(a.GetAttribute("href")!).AbsolutePath)
            .First(p => rescuerThreads.Contains(p));

        _adopterSession.GoTo(conversationPath);
        _adopterSession.WaitVisible(By.Id("btn-video-call"));

        _rescuerSession.GoTo(conversationPath);
        _rescuerSession.WaitVisible(By.Id("btn-video-call"));

        // 1. Rescuer initiates VIDEO call -> Adopter receives and accepts.
        _rescuerSession.WaitVisible(By.Id("btn-video-call")).Click();
        try
        {
            var incoming = _adopterSession.WaitVisible(By.Id("call-incoming"));
            Assert.Contains("Video call", incoming.Text);
        }
        catch (Exception ex)
        {
            var jsR = ((IJavaScriptExecutor)_rescuerSession.Driver).ExecuteScript(
                "return JSON.stringify({stageHidden: document.getElementById('call-stage')?.hidden, status: document.getElementById('call-status-label')?.textContent, err: document.getElementById('call-error')?.textContent, hasRemoteAudio: !!document.getElementById('call-remote-audio'), videoDisabled: document.getElementById('btn-video-call')?.disabled, gum: !!(navigator.mediaDevices && navigator.mediaDevices.getUserMedia)});");
            var jsA = ((IJavaScriptExecutor)_adopterSession.Driver).ExecuteScript(
                "return JSON.stringify({stageHidden: document.getElementById('call-stage')?.hidden, incomingHidden: document.getElementById('call-incoming')?.hidden, status: document.getElementById('call-status-label')?.textContent, err: document.getElementById('call-error')?.textContent});");
            throw new Exception($"Rescuer={jsR} | Adopter={jsA}", ex);
        }

        _adopterSession.WaitVisible(By.Id("btn-call-accept")).Click();
        WaitForCallConnected(_rescuerSession, "Video call connected");
        WaitForCallConnected(_adopterSession, "Video call connected");
        AssertNoCallError(_rescuerSession);
        AssertNoCallError(_adopterSession);

        _rescuerSession.SlowPause(1500);
        _rescuerSession.WaitVisible(By.Id("btn-call-end")).Click();
        WaitForCallIdle(_rescuerSession);
        WaitForCallIdle(_adopterSession);

        // 2. Adopter initiates VOICE call (reverse direction) -> Rescuer receives and accepts.
        _adopterSession.WaitVisible(By.Id("btn-voice-call")).Click();
        var voiceIncoming = _rescuerSession.WaitVisible(By.Id("call-incoming"));
        Assert.Contains("Voice call", voiceIncoming.Text);

        _rescuerSession.WaitVisible(By.Id("btn-call-accept")).Click();
        WaitForCallConnected(_adopterSession, "Voice call connected");
        WaitForCallConnected(_rescuerSession, "Voice call connected");
        AssertNoCallError(_adopterSession);
        AssertNoCallError(_rescuerSession);

        _adopterSession.SlowPause(1500);
        _adopterSession.WaitVisible(By.Id("btn-call-end")).Click();
        WaitForCallIdle(_adopterSession);
        WaitForCallIdle(_rescuerSession);

        // 3. Rapid follow-up call: Rescuer calls again right away -> no "already on a call / Busy" error.
        _rescuerSession.WaitVisible(By.Id("btn-video-call")).Click();
        var repeatIncoming = _adopterSession.WaitVisible(By.Id("call-incoming"));
        Assert.Contains("Video call", repeatIncoming.Text);
        AssertNoCallError(_rescuerSession);
        _adopterSession.WaitVisible(By.Id("btn-call-reject")).Click();
        WaitForCallIdle(_rescuerSession);
        WaitForCallIdle(_adopterSession);
    }

    private static void LoginViaLowercaseRoute(BrowserSession session, string email, string password)
    {
        session.ClearSession();
        session.GoTo("/login");
        var emailBox = session.WaitVisible(By.Id("Email"));
        emailBox.Clear();
        emailBox.SendKeys(email);
        var pwBox = session.WaitVisible(By.Id("Password"));
        pwBox.Clear();
        pwBox.SendKeys(password);
        session.WaitVisible(By.CssSelector("form button[type='submit']")).Click();
        session.WaitDocumentComplete();
        session.Wait.Until(d => !new Uri(d.Url).AbsolutePath.Equals("/login", StringComparison.OrdinalIgnoreCase));
    }

    private static void WaitForCallConnected(BrowserSession session, string expectedStatus)
    {
        var wait = new OpenQA.Selenium.Support.UI.WebDriverWait(session.Driver, TimeSpan.FromSeconds(20));
        wait.Until(d =>
        {
            var status = d.FindElement(By.Id("call-status-label")).Text.Trim();
            var timer = d.FindElement(By.Id("call-timer")).Text.Trim();
            return status.Contains(expectedStatus, StringComparison.Ordinal) && timer.Length >= 4;
        });
    }

    private static void WaitForCallIdle(BrowserSession session)
    {
        session.Wait.Until(d =>
        {
            var stageHidden = d.FindElement(By.Id("call-stage")).GetAttribute("hidden") is not null;
            var incomingHidden = d.FindElement(By.Id("call-incoming")).GetAttribute("hidden") is not null;
            return stageHidden && incomingHidden;
        });
    }

    private static void AssertNoCallError(BrowserSession session)
    {
        var err = session.Driver.FindElement(By.Id("call-error"));
        if (err.GetAttribute("hidden") is null && !string.IsNullOrWhiteSpace(err.Text))
        {
            Assert.Fail($"Unexpected call error: {err.Text}");
        }
    }

    public void Dispose()
    {
        _rescuerSession.Dispose();
        _adopterSession.Dispose();
    }
}

using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

/// <summary>
/// Manages a ChromeDriver session, explicit waits, viewport sizes, downloads, and failure screenshots.
/// </summary>
public sealed class BrowserSession : IDisposable
{
    public E2ESettings Settings { get; }
    public IWebDriver Driver { get; }
    public WebDriverWait Wait { get; }
    public string DownloadDirectory { get; }
    public bool SuppressSlowMode { get; set; }

    public BrowserSession(E2ESettings settings, bool disableJavaScript = false, bool enableFakeMedia = false)
    {
        Settings = settings;
        DownloadDirectory = Path.Combine(Path.GetTempPath(), $"spap-e2e-dl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(DownloadDirectory);

        var options = new ChromeOptions();
        if (settings.Headless)
        {
            options.AddArgument("--headless=new");
        }

        options.AddArgument("--window-size=1440,1000");
        // Date inputs take keystrokes in the browser's locale order; pinning it keeps TypeDate predictable.
        options.AddArgument("--lang=en-US");
        options.AddUserProfilePreference("intl.accept_languages", "en-US");
        options.AddArgument("--no-sandbox");
        options.AddArgument("--disable-dev-shm-usage");
        options.AddArgument("--disable-gpu");
        if (enableFakeMedia)
        {
            options.AddArgument("--use-fake-ui-for-media-stream");
            options.AddArgument("--use-fake-device-for-media-stream");
        }
        options.AddUserProfilePreference("download.default_directory", DownloadDirectory);
        options.AddUserProfilePreference("download.prompt_for_download", false);
        options.AddUserProfilePreference("plugins.always_open_pdf_externally", true);
        if (disableJavaScript)
        {
            options.AddUserProfilePreference("profile.managed_default_content_settings.javascript", 2);
        }

        Driver = new ChromeDriver(options);
        Driver.Manage().Timeouts().ImplicitWait = TimeSpan.Zero;
        Driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);
        Wait = new WebDriverWait(Driver, settings.DefaultTimeout);
        Wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException), typeof(NoSuchElementException));
    }

    public void GoTo(string relativeOrAbsoluteUrl)
    {
        var target = relativeOrAbsoluteUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? relativeOrAbsoluteUrl
            : $"{Settings.BaseUrl}{(relativeOrAbsoluteUrl.StartsWith('/') ? "" : "/")}{relativeOrAbsoluteUrl}";

        Driver.Navigate().GoToUrl(target);
        WaitDocumentComplete();
        SlowPause();
    }

    public void SlowPause(int? customMs = null)
    {
        if (SuppressSlowMode)
        {
            return;
        }

        var ms = customMs ?? Settings.StepDelayMs;
        if (ms > 0)
        {
            Thread.Sleep(ms);
        }
    }

    public void WaitDocumentComplete()
    {
        try
        {
            Wait.Until(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete");
        }
        catch
        {
            // Ignore transient document-ready polling errors on non-HTML/redirect frames.
        }
    }

    public void ClearSession()
    {
        Driver.Manage().Cookies.DeleteAllCookies();
    }

    public void SetWideViewport()
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Emulation.clearDeviceMetricsOverride", new Dictionary<string, object>());
        Driver.Manage().Window.Size = new System.Drawing.Size(1440, 1000);
    }

    public void SetMediumViewport()
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Emulation.clearDeviceMetricsOverride", new Dictionary<string, object>());
        Driver.Manage().Window.Size = new System.Drawing.Size(1100, 900);
    }

    public void SetNarrowViewport()
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Emulation.clearDeviceMetricsOverride", new Dictionary<string, object>());
        Driver.Manage().Window.Size = new System.Drawing.Size(600, 900);
    }

    public void SetMobileViewport()
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Emulation.setDeviceMetricsOverride", new Dictionary<string, object>
        {
            ["width"] = 390,
            ["height"] = 844,
            ["deviceScaleFactor"] = 2,
            ["mobile"] = true,
        });
    }

    public IWebElement WaitVisible(By by)
    {
        try
        {
            return Wait.Until(d =>
            {
                var elements = d.FindElements(by);
                var el = elements.FirstOrDefault(e => e.Displayed);
                return el;
            })!;
        }
        catch (WebDriverTimeoutException ex)
        {
            var count = Driver.FindElements(by).Count;
            throw new WebDriverTimeoutException(
                $"Timed out waiting for visible element '{by}' (found {count} in DOM; URL: {Driver.Url}; Title: {Driver.Title}).",
                ex);
        }
    }

    public IWebElement WaitExists(By by) => Wait.Until(d =>
    {
        var elements = d.FindElements(by);
        return elements.Count > 0 ? elements[0] : null;
    })!;

    public void WaitUntil(Func<IWebDriver, bool> condition, string? message = null)
    {
        try
        {
            Wait.Until(condition);
        }
        catch (WebDriverTimeoutException ex) when (message is not null)
        {
            throw new WebDriverTimeoutException($"{message} (Current URL: {Driver.Url})", ex);
        }
    }

    public void Click(By by)
    {
        var element = WaitVisible(by);
        ScrollIntoView(element);
        try
        {
            element.Click();
        }
        catch (ElementClickInterceptedException)
        {
            ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", element);
        }

        SlowPause();
    }

    /// <summary>
    /// Clicks a form submit / postback element and waits for the previous DOM document to become stale
    /// before waiting for the reloaded page's main container.
    /// </summary>
    public void ClickAndWaitForReload(By by)
    {
        var previousAnchor = CaptureReloadAnchor();
        Click(by);
        WaitForReloadAfter(previousAnchor);
    }

    public void ConfirmAndWaitForReload(By by)
    {
        ConfirmElementAndWaitForReload(WaitVisible(by));
    }

    public void ConfirmElementAndWaitForReload(IWebElement element)
    {
        var previousAnchor = CaptureReloadAnchor();
        ScrollIntoView(element);
        try
        {
            element.Click();
        }
        catch (ElementClickInterceptedException)
        {
            ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", element);
        }

        SlowPause();
        if (Equals(((IJavaScriptExecutor)Driver).ExecuteScript("return typeof bootstrap !== 'undefined';"), true))
        {
            Click(By.Id("confirm-action-submit"));
        }

        WaitForReloadAfter(previousAnchor);
    }

    private IWebElement CaptureReloadAnchor() =>
        Driver.FindElements(By.CssSelector("main")).FirstOrDefault()
        ?? Driver.FindElement(By.TagName("body"));

    private void WaitForReloadAfter(IWebElement previousAnchor)
    {
        WaitUntil(_ =>
        {
            try
            {
                return !previousAnchor.Displayed && false;
            }
            catch (StaleElementReferenceException)
            {
                return true;
            }
        }, "Timed out waiting for page reload after submit.");
        WaitUntil(d => ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState")?.ToString() == "complete",
            "Timed out waiting for document.readyState == complete after reload.");
        WaitVisible(By.CssSelector("main"));
    }

    public void Type(By by, string text)
    {
        var element = WaitVisible(by);
        ScrollIntoView(element);
        element.Clear();
        element.SendKeys(text);
        SlowPause(Settings.StepDelayMs > 0 ? Math.Min(Settings.StepDelayMs, 250) : 0);
    }

    /// <summary>Types a date into an <c>input type="date"</c> (month, day, year: the en-US order the session uses).</summary>
    public void TypeDate(By by, DateOnly date)
    {
        var element = WaitVisible(by);
        ScrollIntoView(element);
        element.SendKeys(date.ToString("MMddyyyy", System.Globalization.CultureInfo.InvariantCulture));
        SlowPause(Settings.StepDelayMs > 0 ? Math.Min(Settings.StepDelayMs, 250) : 0);
    }

    public void SelectByValue(By by, string value)
    {
        var element = WaitVisible(by);
        ScrollIntoView(element);
        new SelectElement(element).SelectByValue(value);
    }

    public void SelectByText(By by, string text)
    {
        var element = WaitVisible(by);
        ScrollIntoView(element);
        new SelectElement(element).SelectByText(text);
    }

    public void UploadFile(By by, string filePath)
    {
        var element = WaitExists(by);
        ScrollIntoView(element);
        element.SendKeys(Path.GetFullPath(filePath));
    }

    public void ScrollIntoView(IWebElement element)
    {
        ((IJavaScriptExecutor)Driver).ExecuteScript(
            "arguments[0].scrollIntoView({block: 'center', inline: 'nearest'});", element);
    }

    public string? GetStatusMessage()
    {
        var alerts = Driver.FindElements(By.CssSelector("main [role='status'].alert, main .alert[role='status']"));
        return alerts.FirstOrDefault(a => a.Displayed)?.Text.Trim();
    }

    public string WaitForDownloadedFile(string filePrefix, TimeSpan? timeout = null)
    {
        var wait = new WebDriverWait(Driver, timeout ?? Settings.DefaultTimeout);
        return wait.Until(_ =>
        {
            var files = Directory.GetFiles(DownloadDirectory)
                .Where(f => !f.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase)
                    && !f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                    && Path.GetFileName(f).StartsWith(filePrefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToList();

            if (files.Count == 0)
            {
                return null;
            }

            var path = files[0];
            return new FileInfo(path).Length > 0 ? path : null;
        })!;
    }

    public void ClearDownloads()
    {
        foreach (var file in Directory.GetFiles(DownloadDirectory))
        {
            File.Delete(file);
        }
    }

    public string CaptureScreenshot(string name)
    {
        Directory.CreateDirectory(Settings.ScreenshotDir);
        var safeName = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var path = Path.Combine(Settings.ScreenshotDir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{safeName}.png");
        ((ITakesScreenshot)Driver).GetScreenshot().SaveAsFile(path);
        return path;
    }

    public void GrantClipboardPermissions()
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Browser.grantPermissions", new Dictionary<string, object>
        {
            ["origin"] = Settings.BaseUrl,
            ["permissions"] = new[] { "clipboardReadWrite", "clipboardSanitizedWrite" },
        });
    }

    public string ReadClipboardText()
    {
        var result = ((IJavaScriptExecutor)Driver).ExecuteAsyncScript(
            "const done = arguments[arguments.length - 1]; navigator.clipboard.readText().then(done).catch(e => done('__CLIPBOARD_ERR__:' + e));");
        return result?.ToString() ?? string.Empty;
    }

    public void SetPrintMediaEmulation(bool enabled)
    {
        ((ChromeDriver)Driver).ExecuteCdpCommand("Emulation.setEmulatedMedia", new Dictionary<string, object>
        {
            ["media"] = enabled ? "print" : string.Empty,
        });
    }

    public void Dispose()
    {
        try
        {
            Driver.Quit();
            Driver.Dispose();
        }
        finally
        {
            if (Directory.Exists(DownloadDirectory))
            {
                try { Directory.Delete(DownloadDirectory, recursive: true); } catch { /* best-effort cleanup */ }
            }
        }
    }
}

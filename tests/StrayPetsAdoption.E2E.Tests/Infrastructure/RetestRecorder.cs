using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using OpenQA.Selenium;

namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

public sealed record RetestEntry(
    [property: JsonPropertyName("section")] int Section,
    [property: JsonPropertyName("testId")] string TestId,
    [property: JsonPropertyName("operatingSystem")] string OperatingSystem,
    [property: JsonPropertyName("expected")] string Expected,
    [property: JsonPropertyName("actual")] string Actual,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("screenshots")] IReadOnlyList<string> Screenshots,
    [property: JsonPropertyName("recordedAtUtc")] string RecordedAtUtc);

/// <summary>
/// Captures per-test-case Chrome screenshots and structured retest outcomes
/// into QA_Retest_Screenshots/ during visible Chrome retesting.
/// </summary>
public static partial class RetestRecorder
{
    public const string OperatingSystemLabel = "MacBook M1 (macOS)";

    private static readonly object Sync = new();
    private static readonly Lazy<Dictionary<string, string>> ExpectedByTestId = new(LoadExpectedFromQaGuide);

    public static string OutputDirectory
    {
        get
        {
            var dir = Path.Combine(FindRepoRoot(), "QA_Retest_Screenshots");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string ResultsFilePath => Path.Combine(OutputDirectory, "retest_results.jsonl");

    public static string GetExpected(string testId) =>
        ExpectedByTestId.Value.TryGetValue(testId, out var text)
            ? text
            : $"Expected behavior for {testId}";

    public static string Capture(BrowserSession session, int section, string testId, string description)
    {
        var safeDesc = SanitizeToken(description);
        var fileName = $"Section{section}_{testId}_{safeDesc}.png";
        var fullPath = Path.Combine(OutputDirectory, fileName);

        session.WaitDocumentComplete();
        ((ITakesScreenshot)session.Driver).GetScreenshot().SaveAsFile(fullPath);
        return fileName;
    }

    public static string CaptureUrlInNewTab(BrowserSession session, int section, string testId, string description, string url)
    {
        var safeDesc = SanitizeToken(description);
        var fileName = $"Section{section}_{testId}_{safeDesc}.png";
        var fullPath = Path.Combine(OutputDirectory, fileName);

        var driver = session.Driver;
        var origHandle = driver.CurrentWindowHandle;
        driver.SwitchTo().NewWindow(WindowType.Tab);
        try
        {
            driver.Navigate().GoToUrl(url);
            Thread.Sleep(600);
            ((ITakesScreenshot)driver).GetScreenshot().SaveAsFile(fullPath);
        }
        finally
        {
            driver.Close();
            driver.SwitchTo().Window(origHandle);
        }

        return fileName;
    }

    public static string CaptureTextInNewTab(
        BrowserSession session,
        int section,
        string testId,
        string description,
        string heading,
        string body)
    {
        var safeDesc = SanitizeToken(description);
        var fileName = $"Section{section}_{testId}_{safeDesc}.png";
        var fullPath = Path.Combine(OutputDirectory, fileName);

        var html = $$"""
            <!doctype html>
            <html><head><meta charset="utf-8"><title>{{System.Net.WebUtility.HtmlEncode(heading)}}</title>
            <style>body{font-family:-apple-system,BlinkMacSystemFont,sans-serif;background:#f9f8f3;color:#1d1d1b;padding:32px;max-width:960px;margin:auto}
            .box{background:#fff;border:2px solid #2f62a5;border-radius:12px;padding:24px}
            h2{margin-top:0;color:#2f62a5}
            pre{white-space:pre-wrap;font-family:ui-monospace,Menlo,monospace;font-size:13px;background:#f4f6f9;padding:16px;border-radius:8px;border:1px solid #d0d7de}</style>
            </head><body><div class="box"><h2>{{System.Net.WebUtility.HtmlEncode(heading)}}</h2>
            <pre>{{System.Net.WebUtility.HtmlEncode(body)}}</pre></div></body></html>
            """;

        var driver = session.Driver;
        var origHandle = driver.CurrentWindowHandle;
        driver.SwitchTo().NewWindow(WindowType.Tab);
        try
        {
            driver.Navigate().GoToUrl("data:text/html;charset=utf-8," + Uri.EscapeDataString(html));
            Thread.Sleep(450);
            ((ITakesScreenshot)driver).GetScreenshot().SaveAsFile(fullPath);
        }
        finally
        {
            driver.Close();
            driver.SwitchTo().Window(origHandle);
        }

        return fileName;
    }

    public static void RecordPassed(
        BrowserSession session,
        int section,
        string testId,
        string description,
        string actual,
        params string[] extraScreenshots)
    {
        var primary = Capture(session, section, testId, description);
        var shots = new[] { primary }.Concat(extraScreenshots).ToArray();
        Record(section, testId, GetExpected(testId), actual, "PASSED", shots);
    }

    public static void RecordFailed(
        BrowserSession session,
        int section,
        string testId,
        string description,
        string actual,
        params string[] extraScreenshots)
    {
        var primary = Capture(session, section, testId, description);
        var shots = new[] { primary }.Concat(extraScreenshots).ToArray();
        Record(section, testId, GetExpected(testId), actual, "FAILED", shots);
    }

    public static void RecordWithStatus(
        BrowserSession session,
        int section,
        string testId,
        string description,
        bool passed,
        string actual,
        params string[] extraScreenshots)
    {
        if (passed)
        {
            RecordPassed(session, section, testId, description, actual, extraScreenshots);
        }
        else
        {
            RecordFailed(session, section, testId, description, actual, extraScreenshots);
        }
    }

    public static void Record(
        int section,
        string testId,
        string expected,
        string actual,
        string status,
        params string[] screenshots)
    {
        var entry = new RetestEntry(
            section,
            testId,
            OperatingSystemLabel,
            expected,
            actual,
            status,
            screenshots,
            DateTimeOffset.UtcNow.ToString("O"));

        var json = JsonSerializer.Serialize(entry);
        lock (Sync)
        {
            File.AppendAllText(ResultsFilePath, json + Environment.NewLine);
        }
    }

    private static Dictionary<string, string> LoadExpectedFromQaGuide()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var qaPath = Path.Combine(FindRepoRoot(), "QA_TESTING.md");
        if (!File.Exists(qaPath))
        {
            return map;
        }

        foreach (var line in File.ReadLines(qaPath))
        {
            var m = QaItemRegex().Match(line);
            if (!m.Success)
            {
                continue;
            }

            var id = m.Groups["id"].Value.Trim();
            var raw = m.Groups["body"].Value.Trim();
            var cleaned = raw.Replace("**", string.Empty, StringComparison.Ordinal)
                .Replace("*", string.Empty, StringComparison.Ordinal)
                .Replace("&bull;", "•", StringComparison.Ordinal)
                .Replace("&#9825;", "♡", StringComparison.Ordinal)
                .Replace("&#9829;", "♥", StringComparison.Ordinal)
                .Trim();
            map[id] = cleaned;
        }

        return map;
    }

    private static string SanitizeToken(string value)
    {
        var chars = value.Trim().Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray();
        var collapsed = new string(chars);
        while (collapsed.Contains("__", StringComparison.Ordinal))
        {
            collapsed = collapsed.Replace("__", "_", StringComparison.Ordinal);
        }

        return collapsed.Trim('_');
    }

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

    [GeneratedRegex(@"^-\s*\[.\]\s*\*\*(?<id>[A-Z]+-\d+)\*\*\s*(?<body>.+)$")]
    private static partial Regex QaItemRegex();
}

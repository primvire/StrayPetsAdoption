using Microsoft.Extensions.Configuration;

namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

/// <summary>
/// Runtime settings for Selenium E2E tests. Reads E2E_* environment variables first,
/// then falls back to the web app's User Secrets (AdminSeed, Storage:Root, ConnectionStrings).
/// </summary>
public sealed class E2ESettings
{
    public string BaseUrl { get; }
    public bool Headless { get; }
    public string AdminEmail { get; }
    public string AdminPassword { get; }
    public string? StorageRoot { get; }
    public string? AppLogPath { get; }
    public string? ConnectionString { get; }
    public TimeSpan DefaultTimeout { get; }
    public string ScreenshotDir { get; }
    public int StepDelayMs { get; }

    private E2ESettings(IConfiguration config)
    {
        var rawBaseUrl = FirstNonEmpty(config["E2E_BASE_URL"], config["Site:BaseUrl"], "http://localhost:5172");
        BaseUrl = rawBaseUrl.TrimEnd('/');

        var headlessRaw = FirstNonEmpty(config["E2E_HEADLESS"], "true");
        Headless = !string.Equals(headlessRaw, "false", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(headlessRaw, "0", StringComparison.OrdinalIgnoreCase);

        AdminEmail = FirstNonEmpty(config["E2E_ADMIN_EMAIL"], config["AdminSeed:Email"], string.Empty);
        AdminPassword = FirstNonEmpty(config["E2E_ADMIN_PASSWORD"], config["AdminSeed:Password"], string.Empty);
        StorageRoot = NullIfEmpty(FirstNonEmpty(config["E2E_STORAGE_ROOT"], config["Storage:Root"]));
        AppLogPath = NullIfEmpty(config["E2E_APP_LOG"]);
        ConnectionString = NullIfEmpty(FirstNonEmpty(config["E2E_CONNECTION_STRING"], config["ConnectionStrings:DefaultConnection"]));

        var timeoutSeconds = int.TryParse(config["E2E_TIMEOUT_SECONDS"], out var parsed) && parsed > 0 ? parsed : 15;
        DefaultTimeout = TimeSpan.FromSeconds(timeoutSeconds);

        ScreenshotDir = FirstNonEmpty(
            config["E2E_SCREENSHOT_DIR"],
            Path.Combine(AppContext.BaseDirectory, "TestResults", "screenshots"));

        StepDelayMs = int.TryParse(config["E2E_STEP_DELAY_MS"], out var delayMs) && delayMs >= 0
            ? delayMs
            : (Headless ? 0 : 400);
    }

    public static E2ESettings Load()
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<E2ESettings>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        return new E2ESettings(config);
    }

    public void EnsureAdminCredentials()
    {
        if (string.IsNullOrWhiteSpace(AdminEmail) || string.IsNullOrWhiteSpace(AdminPassword))
        {
            throw new InvalidOperationException(
                "Admin credentials are required. Set E2E_ADMIN_EMAIL and E2E_ADMIN_PASSWORD or configure AdminSeed:Email / AdminSeed:Password in user secrets.");
        }
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? string.Empty;

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

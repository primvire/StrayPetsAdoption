# StrayPetsAdoption Selenium E2E Tests

Automated end-to-end browser test suite built with **xUnit**, **Selenium.WebDriver**, and **Google Chrome** (ChromeDriver is resolved automatically by Selenium Manager).

Currently covers:
- **Identity & Shelter Verification (`VER-01` to `VER-22`)** and **Verified Badges (`BDG-01` to `BDG-05`)** in `VerificationAndBadgesTests`
- **Pet Listings (`PET-01` to `PET-35`)**, **Ownership (`OWN-01` to `OWN-04`)**, and **Browse/Search/Filters (`BRW-01` to `BRW-27`)** in `PetListingsAndBrowseTests`
- **Adoption Applications & Pet Status (`APP-01` to `APP-23`)** in `AdoptionApplicationsTests`
- **Application Emails (`EML-01` to `EML-06`), User & Listing Moderation (`MOD-01` to `MOD-28`), and Audit History (`AUD-01` to `AUD-04`)** in `EmailsAndModerationTests`
- **Password Reset (`PWD-01` to `PWD-12`)** in `PasswordResetTests`
- **Error Pages & Safeguards (`SAF-01` to `SAF-07`)** in `SafeguardsTests`
- **Public Profiles (`PRF-01` to `PRF-16`)** in `PublicProfilesTests`
- **Navigation (`NAV-01` to `NAV-08`)** in `NavigationTests`
- **Post-Adoption Chat (`CHT-01` to `CHT-15`)** in `PostAdoptionChatTests`
- **Guides & Dashboards (`ADM-01` to `ADM-02`, `GDE-01` to `GDE-03`, `DSH-01` to `DSH-02`)** in `GuidesAndDashboardsTests`
- **Saved Pets (`SAV-01` to `SAV-26`)** in `SavedPetsTests`
- **Audit Log, History & Demo Data (`ALG-01` to `ALG-04`, `HIS-01` to `HIS-02`, `DEV-01` to `DEV-03`)** in `AuditHistoryAndDemoDataTests`
- **Look & Layout (`UI-01` to `UI-04`)** in `LookAndLayoutTests`

from [QA_TESTING.md](../../QA_TESTING.md).

Run a single suite with `--filter`:

```bash
dotnet test tests/StrayPetsAdoption.E2E.Tests --filter FullyQualifiedName~PetListingsAndBrowseTests
```

## Prerequisites

1. **Google Chrome** installed locally.
2. **StrayPetsAdoption.Web** running (e.g. `http://localhost:5172`) with `AdminSeed:Email`, `AdminSeed:Password`, `Storage:Root`, and `ConnectionStrings:DefaultConnection` configured via User Secrets (this test project shares the same `UserSecretsId`).

## Running the E2E Tests

### Option A: With real email OTP verification (recommended)

Start the web app in one terminal and tee its output to a log file so the tests can read each 6-digit OTP code and logged email (add `-- --Smtp:Host=` if Gmail SMTP is configured in User Secrets so emails print to the terminal instead of sending via Gmail):

```bash
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http -- --Smtp:Host= 2>&1 | tee /tmp/spap-e2e.log
```

Then run the Selenium suite in another terminal:

```bash
E2E_APP_LOG=/tmp/spap-e2e.log dotnet test tests/StrayPetsAdoption.E2E.Tests
```

### Option B: Against an already-running app (SQL Server email confirmation fallback)

If the app is already running without log capture, the helper falls back to confirming registered test emails via `ConnectionStrings:DefaultConnection` (unless `E2E_APP_LOG` is provided):

```bash
dotnet test tests/StrayPetsAdoption.E2E.Tests
```

### Visible browser mode (non-headless)

Headless Chrome is enabled by default. To watch the browser interact with the app:

```bash
E2E_HEADLESS=false E2E_APP_LOG=/tmp/spap-e2e.log dotnet test tests/StrayPetsAdoption.E2E.Tests
```

## Configuration Reference

All settings are optional if already configured in `StrayPetsAdoption.Web` User Secrets:

| Environment Variable | Default / Fallback | Description |
|---|---|---|
| `E2E_BASE_URL` | `http://localhost:5172` | Base URL of the running web application |
| `E2E_HEADLESS` | `true` | Set `false` or `0` to run with a visible Chrome window |
| `E2E_ADMIN_EMAIL` | `AdminSeed:Email` (User Secrets) | Administrator email |
| `E2E_ADMIN_PASSWORD` | `AdminSeed:Password` (User Secrets) | Administrator password |
| `E2E_STORAGE_ROOT` | `Storage:Root` (User Secrets) | Used by `VER-10` to assert `.enc` files are encrypted |
| `E2E_APP_LOG` | *(unset)* | Path to running app console log for reading 6-digit OTP codes |
| `E2E_CONNECTION_STRING` | `ConnectionStrings:DefaultConnection` | SQL Server fallback for confirming test emails |
| `E2E_TIMEOUT_SECONDS` | `15` | Explicit Selenium wait timeout |
| `E2E_SCREENSHOT_DIR` | `<bin>/TestResults/screenshots` | Directory for failure screenshots |

> **Note:** Each run registers timestamped `@test.local` accounts so the suite can be executed repeatedly without email collisions. Keep `tests/StrayPetsAdoption.E2E.Tests` separate from `dotnet test` at the repo root so unit tests continue to run without requiring a live web server.

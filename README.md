# Stray Pets Adoption Platform

A web app where rescuers and shelters list stray pets and adopters apply to adopt them.

Built with ASP.NET Core MVC (.NET 10), Entity Framework Core (Code-First) and Microsoft SQL Server.

## Features

- Registration as Adopter, Rescuer or Shelter, with a valid government ID and a 6-digit email code
- Password reset by email code
- Pet listings with photos, search and filters
- Adoption applications with automatic pet status (Available, Pending, Adopted)
- Admin review of IDs and shelter certificates, account suspension, listing moderation and an audit log
- "Verified" badges for adopters, rescuers and shelters

## Prerequisites

| Tool | Notes |
|---|---|
| [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0.401 or a later 10.0 SDK (see `global.json`) |
| SQL Server LocalDB or Express | LocalDB can be installed with Visual Studio or SQL Server Express |
| SSMS (optional) | To look at the tables |

The app is developed and tested on Windows.

## Setup

Run these commands in PowerShell from the repository root (the folder with `StrayPetsAdoption.slnx`).

### 1. Restore the tools and build

```powershell
dotnet tool restore
dotnet build
```

### 2. Choose the database server

The default connection uses LocalDB and needs no change:

```
Server=(localdb)\MSSQLLocalDB;Database=StrayPetsAdoptionDb;Trusted_Connection=True;TrustServerCertificate=True;
```

To use another server, such as SQL Server Express, override it without editing any file:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=StrayPetsAdoptionDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src/StrayPetsAdoption.Web
```

### 3. Create the database

```powershell
dotnet ef database update --project src/StrayPetsAdoption.Web
```

### 4. Set the administrator account

The administrator is created when the app starts. Choose your own email and a password with at least 8 characters, including an uppercase letter, a lowercase letter, a digit and a symbol.

```powershell
dotnet user-secrets set "AdminSeed:Email" "admin@example.com" --project src/StrayPetsAdoption.Web
dotnet user-secrets set "AdminSeed:Password" "<your-admin-password>" --project src/StrayPetsAdoption.Web
```

Changing these values later does not change the password of an existing administrator.

### 5. Optional: send real emails

Skip this step to test without email: **codes are then printed in the console** under `EMAIL NOT SENT`.

Example for Gmail, which needs an [App Password](https://myaccount.google.com/apppasswords) (2-Step Verification must be on):

```powershell
$proj = "src/StrayPetsAdoption.Web"
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com" --project $proj
dotnet user-secrets set "Smtp:Port" "587" --project $proj
dotnet user-secrets set "Smtp:Username" "<your-address>@gmail.com" --project $proj
dotnet user-secrets set "Smtp:FromAddress" "<your-address>@gmail.com" --project $proj

# Prompts for the App Password so it stays out of the command history
$secure = Read-Host "App Password" -AsSecureString
$plain = [System.Net.NetworkCredential]::new("", $secure).Password -replace "\s", ""
dotnet user-secrets set "Smtp:Password" $plain --project $proj
Remove-Variable secure, plain
```

To go back to console codes, run `dotnet user-secrets remove "Smtp:Host" --project $proj` and restart the app.

Never put passwords in `appsettings.json`. User secrets are stored outside the repository and load only in Development.

### 6. Run

```powershell
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
```

Open <http://localhost:5172>. Press Ctrl+C to stop.

## Test walkthrough

Use sample images, not real IDs. Separate browsers or private windows let you stay logged in as several people.

1. **Register** a Rescuer and an Adopter with any JPEG, PNG or WebP image as the ID. Enter each 6-digit code from the email or console.
2. **Log in as both.** The Rescuer cannot list pets and the Adopter cannot apply until their IDs are approved.
3. **Log in as the administrator**, open **Verifications** and approve both IDs. Badges appear on their next page.
4. **As the Rescuer**, open **My pets** and list a pet with a photo.
5. **As the Adopter**, open **Browse pets** and apply. The pet becomes Pending.
6. **As the Rescuer**, open **My pets**, then **Applications**, and approve. The pet becomes Adopted.
7. **Shelter upgrade:** as the Rescuer, submit a shelter name and a PDF in **My profile** (click your email in the top bar), then approve it as the administrator.
8. **Moderation:** as the administrator, remove a listing in **Listings** or suspend an account in **Users**.
9. **Password reset:** use **Forgot password?** on the login page.

## Checking the data in SSMS

Connect to `(localdb)\MSSQLLocalDB` with Windows Authentication and open `StrayPetsAdoptionDb`.

| Table | Contents |
|---|---|
| `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` | Accounts, verification status, roles |
| `EmailVerificationCodes` | Hashed email and password reset codes |
| `Pets` | Listings |
| `AdoptionApplications` | Applications |
| `ModerationLogs` | Admin actions with reason and time |

## Files created while running

These are ignored by Git and must never be committed:

| Folder (under `src/StrayPetsAdoption.Web`) | Contents |
|---|---|
| `wwwroot/uploads/` | Pet photos, public |
| `App_Data/VerificationDocs/` | IDs and shelter certificates, readable only by administrators through the app |

## Troubleshooting

| Problem | Fix |
|---|---|
| `Invalid object name 'AspNetRoles'` or `Cannot open database` at startup | Run step 3 |
| `Admin seeding skipped` in the console | Run step 4 and restart |
| Build error: file is locked by `StrayPetsAdoption.Web` | Stop the running app with Ctrl+C |
| No email arrives | Check spam, then look for `could not be delivered` in the console. `535` means the username or App Password is wrong |
| LocalDB does not start and its error log mentions `misaligned log IOs` | The drive reports sectors larger than 4 KB. See [Microsoft's guide](https://learn.microsoft.com/troubleshoot/sql/database-engine/database-file-operations/troubleshoot-os-4kb-disk-sector-size) |

## Branches

`main` is stable, `develop` is for integration, and work happens on `feature/*` branches cut from `develop`.

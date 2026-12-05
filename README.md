# Stray Pets Adoption Platform

A web platform that connects stray pets in the Philippines with adopters. Individual rescuers and registered shelters list pets, adopters apply to adopt them, and administrators verify identities and moderate content.

## Overview

Finding a home for a stray pet depends on trust: adopters need to know who is listing a pet, and rescuers need to know who is applying. The platform addresses this with verified accounts, a structured application process and an administrator audit trail.

1. Members register, confirm their email with a 6-digit code and submit a valid government ID.
2. An administrator reviews the ID. Approved members receive a **Verified** badge.
3. Verified rescuers and shelters list pets, and verified adopters apply.
4. The rescuer or shelter approves one application. The pet becomes adopted and competing applications are closed automatically.

The interface follows the project's Canva design: a blue header with butter-yellow links, cream pages, IBM Plex Sans, light-blue rounded fields and a scalloped yellow footer.

## Features by role

### Everyone
- Search from the header by name, breed, city or species; species words in English or Filipino ("dogs", "puppy", "aso", "pusa", "kuting") find every pet of that species
- Browse pets as a grid of cards (photo, name, species and breed, age, status, up to three traits, the lister's Verified tag, **View details** and **Adopt**), with quick filters for All pets, Dogs, Cats, Urgent fosters, Saved and Near me (the province on the member's profile), and full filters for species, age, size, sex, status, spayed/neutered and location, chosen from Region > Province > City or municipality lists (older listings with a typed location are found too)
- On wide screens, a community rail beside Browse with pets that urgently need a foster, featured verified rescuers and shelters, and two care tips that change daily
- On Home, a hero with the newest pets, How it works, a Browse Pets search and a carousel of recent listings
- See each pet's photos in a stacked gallery (previous/next, a counter and thumbnails), story, personality and health checklist, and whether it was posted by a Verified Rescuer or Verified Shelter
- View members' public profiles, including a rescuer's open pets and how often members saved them
- Register with the name in parts, as on the valid ID: **Name** (given names, e.g. Juan or Maria Clara), **Surname** (e.g. Dela Cruz or Santos) and an optional **Suffix** (Jr., Sr., II, III, IV or V); agree to the Terms of Service and Privacy Policy (the version and time are recorded), and confirm the email with a 6-digit code sent at once
- Log in with email and password; an unverified account gets a new code, and an email with no account is offered registration
- Show or hide what they type in every password field (Log in, Register, Reset password) with the eye button
- Reset a forgotten password with an emailed code

### All members
- See their first name at the top right; its menu's **My profile** always opens their own public profile (the same page as clicking any member's name), which leads on to **Edit profile** and **Account and verification**
- Keep a public profile with a photo, bio, service area and social links shown with their icons (Facebook, Instagram, TikTok, website); it shows only the city and province, never the email address
- Save a private address and contact number, which fill in adoption applications and new listings
- Chat privately after an adoption is approved, adopter with rescuer or shelter: text and photos, quick replies, "Seen", new messages without reloading, and one email per batch of unread messages
- See unread messages in the menu, and every chat in a **Messages** inbox with search and an unread filter
- Save pets with the heart on any card or pet page (up to 50), and keep them on a **Saved pets** page with private tags and notes, status badges, "Same City as You", search, filters, sorting, Undo, side-by-side comparison, a copyable summary and a print layout
- Read the **How to adopt** guide, with an "Am I ready to adopt?" checklist and care tips for the Philippines, and the **About** page

### Adopter
- Apply for a pet with a reason, living situation, other pets, contact number and home address, chosen from Region > Province > City/Municipality > Barangay lists and pre-filled from the profile or the last application
- Save the address to the profile from the application form; only the city and province are public
- Get an email when an application is approved, with a link to the adoption chat, or a polite one when it is not
- Track every application in **My applications**
- Cancel a pending application, and apply again later if the pet is still open

### Rescuer
- Start a listing from the **List a pet** box above Browse: the story and tags typed there (Urgent foster, Kitten or Puppy, Vaccinated) fill in the form, and nothing is posted until it is saved
- Create, edit, and delete or archive own listings on a two-column form: the pet's details on the left; location and photos on the right
- Add up to 8 photos at once, preview them, choose the cover and drop any before saving (JPG, PNG or WebP, up to 5 MB each); on Edit, make another photo the main one, delete photos and add more, and add captions on the Photos page
- Pick personality traits as toggle pills that start with the saved ones selected
- Describe personality, spayed/neutered status, vaccinations, FIV/FeLV and medical notes, and ask for a foster home
- Choose each pet's location from the same lists, starting with the profile's location, so browsing by location matches
- Get an email with the full application whenever someone applies
- Review applications, see which applicants are verified, and approve or reject them
- See pending applications, unread messages and available pets at the top of **My pets**, with a reminder banner when something is waiting
- See how many people saved each pet ("Saved by N people": any member who is not suspended, never the owner), the total across all their pets and the most saved one
- Apply for an upgrade to Shelter with official documents

### Shelter
- All rescuer features, under the shelter's name
- Verified with an ID and a certificate, such as SEC/DTI registration, a Mayor's/Business Permit or a BAI Animal Facility Registration

### Admin
- Review IDs and shelter certificates in a verification queue
- Suspend and reinstate accounts, which hides and restores an owner's listings
- Inspect a listing on a two-column page: name, owner with the Verified tag, status, visibility and the photo gallery on the left with **Remove listing** (a separate form, with a reason shown to the owner) and the start of **Edit listing**; the rest of the fields on the right
- Edit, remove and restore listings
- See the history of every action with administrator, time and reason
- Read an adoption chat for safety, without sending or marking messages as read
- See pending verifications, pending applications, suspended users and active listings on the **Admin dashboard**
- Search and filter every moderation action on the read-only **Audit log**

## Pet status

| Status | Meaning |
|---|---|
| Available | No pending applications |
| Needs foster | No pending applications, and the rescuer is also looking for a foster home |
| Pending | At least one pending application; others may still apply |
| Adopted | An application was approved; final |
| Reunited | Returned to its owner; final |

Withdrawing or rejecting the last pending application returns the pet to Available, or to Needs foster if the rescuer asked for a foster home.

## Tech stack

| Area | Technology |
|---|---|
| Framework | ASP.NET Core MVC, .NET 10 (C#) |
| Data | Entity Framework Core 10 (Code-First), Microsoft SQL Server |
| Accounts | ASP.NET Core Identity, cookie authentication, role-based authorization |
| Email | Resend's HTTPS API in production; MailKit over SMTP with TLS for local QA; codes are printed in the terminal when neither is configured |
| Images | SkiaSharp |
| Interface | Razor views, Bootstrap 5 with the project theme (`wwwroot/css/theme.css`), IBM Plex Sans served from the app (SIL Open Font License) |
| Testing | xUnit, EF Core with in-memory SQLite; Node.js for the page scripts |

## Run it locally

You need the **.NET 10 SDK** and **SQL Server**: LocalDB (installed with Visual Studio) or SQL Server Express on Windows, or a SQL Server Docker container on a Mac. Node.js is needed only for the script tests.

### 1. Get the code

```text
git clone https://github.com/primvire/StrayPetsAdoption.git
cd StrayPetsAdoption
git checkout develop
```

With **Visual Studio 2022 or later**, open `StrayPetsAdoption.slnx` and set `StrayPetsAdoption.Web` as the startup project, with the `http` launch profile.

### 2. Keep secrets out of the repository

Settings that are secret go in **User Secrets**, never in `appsettings.json`. In Visual Studio, right-click the web project and choose **Manage User Secrets**; from a terminal, use `dotnet user-secrets`. The values below are placeholders: choose your own.

```text
dotnet user-secrets set "AdminSeed:Email" "admin@example.com" --project src/StrayPetsAdoption.Web
dotnet user-secrets set "AdminSeed:Password" "<a strong password>" --project src/StrayPetsAdoption.Web
dotnet user-secrets set "Storage:Root" "<a folder outside the repository>" --project src/StrayPetsAdoption.Web
dotnet user-secrets set "Storage:EncryptionKey" "<32 random bytes in Base64>" --project src/StrayPetsAdoption.Web
```

`appsettings.json` holds only placeholders. The `http` and `qa` profiles use the LocalDB connection string in `appsettings.Development.json` and `appsettings.Staging.json` (`Server=(localdb)\MSSQLLocalDB;Database=StrayPetsAdoptionDb;...`). For SQL Server Express or Docker, set your own in user secrets, which take precedence:

```text
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=<server>;Database=StrayPetsAdoptionDb;<authentication>;TrustServerCertificate=True;" --project src/StrayPetsAdoption.Web
```

Without Resend or SMTP settings, email codes are printed in the terminal. To send real email locally, set `RESEND_API_KEY` and `Resend:FromAddress` in user secrets (`dotnet user-secrets set "Resend:ApiKey" "<key>"` also works), or use the Gmail SMTP setup. The [QA testing guide](QA_TESTING.md) has the exact commands for Windows and macOS, how to create the encryption key, Gmail setup and troubleshooting.

### 3. Create the database

The app applies any pending migrations when it starts. To create or update the database yourself first:

```text
dotnet tool restore
dotnet ef database update --project src/StrayPetsAdoption.Web
```

To look at the data, connect **SQL Server Management Studio (SSMS)** to `(localdb)\MSSQLLocalDB` (or your server) with Windows Authentication and open `StrayPetsAdoptionDb`. After changing an entity, add a migration with `dotnet ef migrations add <Name> --project src/StrayPetsAdoption.Web --output-dir Data/Migrations`.

### 4. Run

Press **F5** in Visual Studio, or:

```text
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
```

Then open http://localhost:5172.

### Demo data (Development only)

When the app runs in Development (the `http` profile) and the database has nothing but the administrator, it adds demo data once. A database that already has other accounts is never touched, and the `qa` profile and Production never seed.

| Account | Email | Password |
|---|---|---|
| Adopter (verified, lives in City of Dasmariñas) | `adopter@test.local` | `DevPass123!` |
| Rescuer (verified) | `rescuer@test.local` | `DevPass123!` |
| Shelter "Pasig Paws Rescue Shelter" (verified) | `shelter@test.local` | `DevPass123!` |

It also lists five Puspin cats with generated placeholder photos, in City of Dasmariñas, Cavite and Quezon City (Available, Needs foster, and Pending with one application from the demo adopter). These are development-only credentials; the administrator still comes from `AdminSeed` in user secrets. The demo accounts' ID documents were never uploaded, so they cannot be opened.

## Automated tests

Run both suites before pushing:

```text
dotnet test
```

```text
for f in tests/js/*.test.js; do node "$f"; done
```

On Windows PowerShell: `Get-ChildItem tests/js/*.test.js | ForEach-Object { node $_.FullName }`.

The xUnit project in `tests/StrayPetsAdoption.Tests` needs no database server: each test gets its own in-memory SQLite database built from the app's model, including its filtered unique indexes and check constraints. Its 327 tests cover:

- **Adoption lifecycle:** Available, Pending, Withdrawn and back to Available; approval rejecting every competing application; no new applications for an adopted pet; applying again after a rejection or withdrawal; only the applicant withdrawing, only while pending; decided applications staying decided; Needs foster returning when applications end; who may apply
- **Accounts:** registration with Name, Surname and Suffix (joining, suffix spelling, required parts, column lengths, the stored parts and full name, older accounts keeping their full name, the first name in the header), the terms agreement, email and reset codes, login verification
- **Suspension and moderation:** a suspension ending sessions that are already open (through the admin action, and through the sign-in check on its own), reinstating, listing removal and restore taking a listing off search, the home carousel and both feed rails, no applications for removed listings, suspended owners' listings hidden, admin edits, optimistic concurrency, the audit log and history
- **Browse and the feed:** search by species words and places, the location filter, the quick filters for visitors, members and administrators (including Near me), the List a pet box only pre-filling the form for verified rescuers and shelters, featured rescuers, the foster rail and daily tips
- **Listings:** creating with several photos (cover choice, all or nothing when one is refused, 1 to 8 photos), adding photos later, editing traits, photos and captions, pet locations, application emails
- **Everything else:** profiles and their links, photo storage, the address lists, the adoption chat, dashboards, the Development demo data, the Resend email sender and which sender each environment uses, and saved pets (including the exact JSON the page's script exchanges with the server)

The scripts in `wwwroot/js` have checks that need only Node.js: the address dropdowns, chat, readiness checklist, saved pets, the photo picker (file types, the 5 MB limit, the photo limit, cover choice), the show/hide password button and the photo gallery's stack.

Row locks are SQL Server only, so concurrent requests are not covered by these tests.

## Deployment

Production runs on **Railway** from the `Dockerfile`, with email through **Resend** and the custom domain on **Cloudflare**. [DEPLOYMENT.md](DEPLOYMENT.md) covers it step by step. Settings come only from environment variables:

| Variable | Purpose |
|---|---|
| `ConnectionStrings__DefaultConnection` | SQL Server connection string (required) |
| `RESEND_API_KEY`, `Resend__FromAddress` | Email over HTTPS (required in Production; SMTP ports are blocked on Railway) |
| `Storage__EncryptionKey` | Key for stored ID documents (required) |
| `Site__BaseUrl` | Public address used in email links |
| `AdminSeed__Email`, `AdminSeed__Password` | Creates the administrator on first start |
| `ASPNETCORE_ENVIRONMENT=Production`, `Storage__Root=/data` | Set by the Dockerfile |

Uploaded photos and documents are written to `Storage__Root`, not into the app, so the web service needs a persistent volume at `/data`, backed up together with the database.

## Branches and releases

| Branch | Purpose |
|---|---|
| `main` | Released code. Changes arrive only as a merge from `develop` (`merge: develop into main`). |
| `develop` | Integration branch; everything is tested here before a release. |
| `feature/*`, `docs/*` | One change each, branched from `develop`. |

1. Branch from an up-to-date `develop`: `git switch develop`, `git pull`, `git switch -c feature/<short-name>`.
2. Commit with a type prefix, such as `feat:`, `fix:`, `test:` or `docs:`, and run both test suites.
3. Merge back with a merge commit: `git switch develop`, `git merge --no-ff feature/<short-name> -m "merge: feature/<short-name> into develop"`, then `git push origin develop`.
4. To release: `git switch main`, `git pull`, `git merge --no-ff develop -m "merge: develop into main"`, `git push origin main`.

Never force-push `main` or `develop`, and never commit secrets: they belong in user secrets or environment variables.

## Address data

The adoption form's address lists come from the **Philippine Standard Geographic Code (PSGC)** of the Philippine Statistics Authority: 17 regions, 81 provinces, the 4 NCR districts, 1,634 cities and municipalities, and 42,046 barangays. Isabela City and Cotabato City, which belong to no province, appear at the province level of their region. They are stored in `src/StrayPetsAdoption.Web/Data/Psgc/psgc.json`, about 600 KB, read once at startup.

To update them after a new PSGC release, download the JSON files listed in `tools/psgc/build_psgc.py` from the community API at https://psgc.gitlab.io/api/ and run the script. Postal codes are not part of the PSGC, so applicants type them.

## Security highlights

- **Email and reset codes** are cryptographically random, stored as salted hashes, single use, limited to 5 attempts and valid for 10 minutes.
- **Uploads are identified by content, not file name.** Images are rebuilt from their pixels, which removes EXIF and GPS data.
- **IDs and certificates** are encrypted with AES-256-GCM, stored outside the app folder and can be opened only by administrators. Each view is logged.
- **Suspension takes effect immediately**, because every signed-in request checks the account again, and suspending also changes the account's security stamp.
- **Photo uploads** are checked in the browser and again on the server: JPG, PNG or WebP only, up to 5 MB each and 8 per listing, each rebuilt from its pixels; if one is refused, none is kept.
- **Ownership checks** stop members from changing another member's listings or viewing the applications for them.
- **Account privacy:** password reset and code requests respond the same way whether or not an account exists. The login page does say when no account uses an email, so it can offer registration; its rate limit slows anyone checking many addresses.
- **Request protection:** antiforgery validation on every form submission, HttpOnly cookies, login lockout and open-redirect checks.
- **Rate limiting:** login, email code and password reset forms accept 20 submissions a minute per address and form.
- **Profile links** must be `https://` addresses, and social links must point to Facebook, Instagram or TikTok. They open with `rel="nofollow noopener noreferrer ugc"`. Suspended accounts have no public profile.
- **Emails are HTML-encoded:** every value a member typed is encoded in the HTML part, and subjects are kept on one line. Links use the configured `Site:BaseUrl`, never the request's Host header.
- **Private chats:** only the adopter and rescuer of an approved adoption can read and send; administrators can only read. Messages are encoded everywhere, and only `https://` addresses become links. Chat photos are stored outside the public folder and served only to the chat's participants and administrators. Sending is rate-limited, and a retried send is stored once.
- **Private saved pets:** saves, tags and notes are visible only to the member; rescuers see only counts. Saving is rate-limited, idempotent and capped at 50, checked inside a transaction so quick taps cannot pass the limit. Owners, administrators and suspended members cannot save, and saves of removed listings are hidden by the same global query filter as the listings.
- **Friendly error pages** for 400, 403, 404, 413, 429 and unexpected errors, without technical details.
- **Database constraints** back up the rules in code, such as one approved application per pet.

## Architecture highlights

- **Thin controllers** delegate to services behind interfaces, so email, photo storage and document storage can be replaced independently.
- **Encapsulated domain model:** statuses change only through methods that enforce the valid transitions.
- **Safe under concurrency:** changes to a pet and its applications run in a transaction that locks the pet's row, so simultaneous approvals or withdrawals cannot conflict. A `rowversion` column also stops an edit form opened earlier from overwriting a newer change.
- **Removed listings are filtered globally:** an EF Core query filter hides them from every query. Only administrators, and owners and adopters viewing their own records, opt out by name.
- **One visibility rule** decides which listings the public can see, shared by browsing and applying.
- **Automatic audit data:** an EF Core interceptor stamps creation and update times, and moderation actions are stored in a log.
- **Structured names:** `ApplicationUser` stores `GivenName`, `Surname` and `Suffix` (migration `AddUserNameParts`), and builds `FullName` from them for display, search and emails. Accounts created before the change keep their `FullName`, with the parts left empty.
- **One gallery and one card everywhere:** the pet page and admin Inspect share `_PhotoGallery`; Browse and profiles share `_PetCard`; the listing forms are built from `_PetFormName`, `_PetFormBasics`, `_PetFormLocation` and `_PetFormMore`, so both wireframes reuse the same fields.

```
src/StrayPetsAdoption.Web
├── Areas/Admin      Dashboard, verification queue, users and listings
├── Controllers      Public and member pages
├── Data             DbContext, entity configuration, migrations, seeding
├── Data/Psgc        Philippine address list (PSGC)
├── Identity         Sign-in rules, first-name and badge claims
├── Models           Entities, enums and shared base types
├── Services         Accounts, addresses, applications, chat, dashboards, documents, email,
│                    guides, moderation, notifications, pets, photos, profiles,
│                    saved pets, verification
├── Validation       Form rules, such as the terms box and profile links
├── ViewComponents   The menu's Messages and Saved links, a rescuer's pets on profiles, and the
│                    Browse quick filters and community rail
├── ViewModels       Form and page models
├── Views            Razor pages
├── wwwroot/css      theme.css (the Canva design) and feed.css (the Browse frame)
├── wwwroot/js       Address dropdowns, chat, readiness checklist, saved pets, photo picker,
│                    password toggle, and the carousel and gallery (feed.js)
└── wwwroot/lib      Bootstrap, jQuery validation and the IBM Plex Sans font

tests
├── StrayPetsAdoption.Tests   xUnit tests on in-memory SQLite, with a test clock and fakes
└── js                        Node.js checks of the page scripts

tools/psgc           Rebuilds the address list from a new PSGC release
```

## Project status

In local QA testing. It is not yet intended for real personal documents: there is no retention policy or automatic deletion.

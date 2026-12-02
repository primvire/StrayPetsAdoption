# Stray Pets Adoption Platform

A web platform that connects stray pets in the Philippines with adopters. Individual rescuers and registered shelters list pets, adopters apply to adopt them, and administrators verify identities and moderate content.

## Overview

Finding a home for a stray pet depends on trust: adopters need to know who is listing a pet, and rescuers need to know who is applying. The platform addresses this with verified accounts, a structured application process and an administrator audit trail.

1. Members register, confirm their email with a 6-digit code and submit a valid government ID.
2. An administrator reviews the ID. Approved members receive a **Verified** badge.
3. Verified rescuers and shelters list pets, and verified adopters apply.
4. The rescuer or shelter approves one application. The pet becomes adopted and competing applications are closed automatically.

## Features by role

### Everyone
- Browse pets with search and filters for species, age, size, sex, status, spayed/neutered and location, chosen from Region > Province > City or municipality lists (older listings with a typed location are found too)
- See each pet's photos, story, personality and health checklist, and whether it was posted by a Verified Rescuer or Verified Shelter
- View members' public profiles, including a rescuer's open pets and how often members saved them
- Register, agreeing to the Terms of Service and Privacy Policy (the version and time are recorded), and confirm the email with a 6-digit code sent at once
- Log in; an unverified account gets a new code, and an email with no account is offered registration
- Reset a forgotten password with an emailed code

### All members
- See their first name at the top right; it opens their own public profile, which leads on to **Edit profile** and **Account and verification**
- Keep a public profile with a photo, bio, service area and social links; it shows only the city and province, never the email address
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
- Create, edit, and delete or archive own listings, with up to 8 captioned photos and a main photo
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
| Email | MailKit over SMTP with TLS; codes are printed in the terminal when SMTP is not configured |
| Images | SkiaSharp |
| Interface | Razor views, Bootstrap |
| Testing | xUnit, EF Core with in-memory SQLite |

## Run it locally

You need the .NET 10 SDK and SQL Server: LocalDB or Express on Windows, or a Docker container on a Mac.

1. Install the prerequisites and clone the repository.
2. Store the administrator and encryption key with `dotnet user-secrets`, and the database connection if you do not use LocalDB. Never put real passwords or keys in `appsettings.json`.
3. Start the app and open http://localhost:5172:

   ```text
   dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
   ```

The [QA testing guide](QA_TESTING.md) has the exact commands for each step, troubleshooting and the test checklist.

### Demo data (Development only)

When the app runs in Development (the `http` profile) and the database has nothing but the administrator, it adds demo data once. A database that already has other accounts is never touched, and the `qa` profile and Production never seed.

| Account | Email | Password |
|---|---|---|
| Adopter (verified, lives in City of Dasmariñas) | `adopter@test.local` | `DevPass123!` |
| Rescuer (verified) | `rescuer@test.local` | `DevPass123!` |
| Shelter "Pasig Paws Rescue Shelter" (verified) | `shelter@test.local` | `DevPass123!` |

It also lists five Puspin cats with generated placeholder photos, in City of Dasmariñas, Cavite and Quezon City (Available, Needs foster, and Pending with one application from the demo adopter). These are development-only credentials; the administrator still comes from `AdminSeed` in user secrets. The demo accounts' ID documents were never uploaded, so they cannot be opened.

## Automated tests

```text
dotnet test
```

The xUnit project in `tests/StrayPetsAdoption.Tests` needs no database server: each test gets its own in-memory SQLite database built from the app's model, including its filtered unique indexes and check constraints. Its 231 tests cover pet status changes, who may apply, optimistic concurrency, the removed-listing filter, password reset codes, the codes sent on registration and login, the terms agreement, profiles and their links, photo storage, pet photos and profile fields, the address list, the address shared between profiles and applications, pet locations, application emails, the first name in the navbar, the adoption chat (access, sending, duplicates, photos, reading, emails, the inbox and safe text), the dashboards and guide, the audit log, the Development demo data, history that stays reachable after a listing is removed or archived, the Browse location filter, and saved pets (saving and unsaving, the 50-pet limit, who may save, hidden listings, tags and notes, Undo, comparing, badges, filters, the rescuer counts, and the exact JSON the page's script exchanges with the server).

The address dropdown, chat, readiness and saved-pets scripts have their own checks, which need only Node.js:

```text
node tests/js/address-cascade.test.js
node tests/js/chat.test.js
node tests/js/readiness.test.js
node tests/js/saved-pets.test.js
```

Row locks are SQL Server only, so concurrent requests are not covered by these tests.

## Address data

The adoption form's address lists come from the **Philippine Standard Geographic Code (PSGC)** of the Philippine Statistics Authority: 17 regions, 81 provinces, the 4 NCR districts, 1,634 cities and municipalities, and 42,046 barangays. Isabela City and Cotabato City, which belong to no province, appear at the province level of their region. They are stored in `src/StrayPetsAdoption.Web/Data/Psgc/psgc.json`, about 600 KB, read once at startup.

To update them after a new PSGC release, download the JSON files listed in `tools/psgc/build_psgc.py` from the community API at https://psgc.gitlab.io/api/ and run the script. Postal codes are not part of the PSGC, so applicants type them.

## Security highlights

- **Email and reset codes** are cryptographically random, stored as salted hashes, single use, limited to 5 attempts and valid for 10 minutes.
- **Uploads are identified by content, not file name.** Images are rebuilt from their pixels, which removes EXIF and GPS data.
- **IDs and certificates** are encrypted with AES-256-GCM, stored outside the app folder and can be opened only by administrators. Each view is logged.
- **Suspension takes effect immediately**, because every signed-in request checks the account again.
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
├── ViewComponents   The menu's Messages and Saved links, and a rescuer's pets on profiles
├── ViewModels       Form and page models
├── Views            Razor pages
└── wwwroot/js       Address dropdowns, chat, readiness checklist and saved pets

tests
├── StrayPetsAdoption.Tests   xUnit tests on in-memory SQLite, with a test clock and fakes
└── js                        Node.js checks of the address dropdown, chat, readiness and saved-pets scripts

tools/psgc           Rebuilds the address list from a new PSGC release
```

## Project status

In local QA testing. It is not yet intended for real personal documents: there is no retention policy or automatic deletion.

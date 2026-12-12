# QA testing guide

- [What changed in this update](#what-changed-in-this-update)
- [Part 1: Local setup (Windows and Mac)](#part-1-local-setup-windows-and-mac)
- [Part 2: Test case checklist](#part-2-test-case-checklist)

> **Use sample images only.** Never upload a real government ID, a real certificate or anyone's personal details. Draw a picture with the word SAMPLE on it instead.

Each tester runs the app on their own computer, with their own SQL Server database, administrator and uploads. Verification and reset codes are printed in the terminal unless you configure SMTP.

## What changed in this update

Already set up? [Get updates](#5-get-updates), then follow [How to re-test this update](#how-to-re-test-this-update). Every check marked *new* or *changed* below is in Part 2. Your database is updated automatically when the app starts: this update adds **Name**, **Surname** and **Suffix** columns to accounts.

| Area | What testers see | Checks |
|---|---|---|
| Look | A new design from the project's Canva file: blue header with yellow links, cream pages, the IBM Plex Sans font, light-blue rounded fields, yellow buttons for saving and a wavy yellow footer | UI-01 to UI-04 *new* |
| Header | Search box (name, breed, city or species), heart and message icons with counts, and an account menu under your first name with **My profile**, **Account and verification** and **Log out**; on wide screens, your Verified tag and **Log out** sit in the bar | NAV-01 to NAV-04, NAV-07, NAV-08 *changed* or *new* |
| Registration | **Name**, **Surname** and an optional **Suffix** (None, Jr., Sr., II, III, IV, V) instead of one Full name field, with examples | REG-15 to REG-19 *new* |
| Passwords | An eye button in every password box (Log in, Register, Reset password) shows or hides what you typed | PWT-01 to PWT-04 *new* |
| Home | A banner with the newest pets, How it works, a Browse Pets search and a carousel of recent listings on a wavy yellow band; saved pets in a row of up to 8 | SAV-20 *changed*, UI-02 *new* |
| Browse | A grid of pet cards (photo, name, species and breed, age, status, traits, **View details**, **Adopt**), quick filters (All pets, Dogs, Cats, Urgent fosters, Saved, Near me) and, on very wide screens, a column with urgent fosters, featured rescuers and tips; search also matches cities and species words such as `dogs` or `pusa` | BRW-20 to BRW-27 *new* |
| Listings | **List a Pet** and **Edit listing** in two columns. Choose several photos at once, preview them, pick the cover and remove any before saving; on Edit, make a photo the main one, delete it, or add more | PET-01 to PET-04, PET-07, PET-08 *changed*, PET-21 to PET-29 *new* |
| Listings | Personality traits are pills that start with the saved ones selected; "Lap cat" is now "Lap pet" | PET-13 *changed*, PET-30 *new* |
| Listings | A **List a pet** box above Browse for rescuers and shelters, which fills in the listing form | PET-31, PET-32 *new* |
| Pet page | Photos in a stacked gallery with arrows, a "1 / 3" counter and thumbnails | PET-33 to PET-35 *new* |
| Profiles | **My profile** always opens your public page, redesigned with a cover and your photo; social links show their icons | PRF-08 *changed*, PRF-15, PRF-16 *new* |
| Admin | **Inspect** listing in two columns: name, owner, status, photos, **Remove Listing** and the start of **Edit Listing** on the left, the rest of the fields on the right | MOD-11 *changed*, MOD-27, MOD-28 *new* |

### How to re-test this update

1. **Update and start.** Stop the app, run `git pull origin main`, then `dotnet test` (must end with `Failed: 0`) and, if Node.js is installed, the seven script checks in [Run the automated tests](#6-run-the-automated-tests-optional). Start the app with the `http` profile.
2. **Look and header** (UI-01 to UI-04, NAV-01 to NAV-08). Open Home, Browse and a pet signed out, then as a member and as Admin, on a wide window and a narrow one.
3. **Accounts** (REG-15 to REG-19, PWT-01 to PWT-04). Register one new account with a suffix, and try the eye button on each password box.
4. **Browse** (BRW-20 to BRW-27). Use the quick filters, the header search with `dogs`, `pusa` and a city, and the **Adopt** button on a card.
5. **Listings and photos** (PET-21 to PET-35). As **Rescuer 1**, list a pet with three photos, choosing the second as the cover; edit it, add and delete photos, and change its traits. Open its page and use the gallery.
6. **Profiles and Inspect** (PRF-15, PRF-16, MOD-27, MOD-28).

**Expected after updating, not bugs:**
- **Accounts created before this update** keep their full name; the new Name, Surname and Suffix fields stay empty for them.
- **Log in still asks only for email and password**, not your name.
- **The Edit page's Make main and Delete buttons act at once**, so save other changes on the form first.

### Previous update (audit log, history and demo data)

| Area | What testers see | Checks |
|---|---|---|
| Admin | An **Audit log** page (menu and dashboard) listing every moderation action, newest first, 25 a page, with an action filter and search | ALG-01 to ALG-04 *new* |
| Admin | Two more dashboard cards: **Pending verifications** and **Pending applications** | ADM-01 *changed*, ADM-02 *new* |
| Demo data | With the `http` profile, a new, empty database gets three demo accounts and five Puspin listings with photos; existing databases are never touched | DEV-01 to DEV-03 *new* |
| History | Applications and adoption chats stay open after their listing is removed by an administrator or archived by its owner | HIS-01, HIS-02 *new* |
| Saved counts | "Saved by N people" counts every member who saved the pet (adopters, rescuers and shelters), still leaving out suspended members and the owner | SAV-21, SAV-22 *changed* |
| Rescuers | **My pets** counts every species: **Available pets**, **Total saves across your pets** and **Most saved pet** | DSH-01, SAV-21 *changed* |
| Browse | Choosing only a **Region** also finds older listings whose typed location names a province or city in that region | BRW-19 *new* |

How to re-test it:

1. **Update and start** as above.
2. **Admin pages** (ADM-01, ADM-02, ALG-01 to ALG-04). As Admin, open **Dashboard**, then **Audit log**: page through, filter by an action and search.
3. **History** (HIS-01, HIS-02). Using an approved adoption, remove its listing as Admin, then archive another one as its rescuer, and open the application and chat as each member.
4. **Demo data** (DEV-01 to DEV-03). Only on a database you can throw away: follow DEV-01 with an empty database, restart, then try the `qa` profile.
5. **Counts** (DSH-01, SAV-21, SAV-22). Save one of Rescuer 1's pets as Adopter 1 and as **Rescuer 2**, list a dog as Rescuer 1, then look at **My pets**, the pet's page and Rescuer 1's profile.
6. **Older listings by region** (BRW-19). Only if your database has listings from before locations were chosen from lists.

Expected, not bugs:
- **Your existing database gets no demo accounts.** Demo data is added only when the database has nothing but the administrator.
- **Demo accounts' ID documents cannot be opened.** They were never uploaded; the accounts are marked verified so they can be used straight away.

### Earlier update (saved pets, Browse locations, Happy Tails removed)

| Area | What testers see | Checks |
|---|---|---|
| Saved pets | A heart (&#9825; / &#9829;) on every pet card (Home, Browse, rescuer profiles) and on the pet's page; it saves the pet at once, without reloading | SAV-01 to SAV-05 *new* |
| Saved pets | A **&#9829; Saved** link in the menu with a live count, and a **Saved pets** page: tags, private notes, status badges, Same City as You, Apply, Copy Pet Link, and Remove with **Undo** | SAV-06 to SAV-12 *new* |
| Saved pets | Search, tag filters, **Available only**, sorting, **Remove selected**, **Clear Adopted Pets**, side-by-side **Compare**, **Copy Summary Text** and printing | SAV-13 to SAV-19 *new* |
| Browse | A **My saved only (&#9829;)** box for signed-in members | BRW-16 *new* |
| Home | **Recently listed** pets, and **Continue reviewing your saved cats** for members with saved pets | SAV-20 *new* |
| Rescuers | "Saved by N adopters" on **My pets** and on the pet's page, total saves and the most saved cat on **My pets**, and total saves on the public profile, which now also lists the rescuer's pets | SAV-21, SAV-22 *new* |
| Safety | Owners, administrators and suspended members cannot save; removed listings disappear from saved pets and come back when restored | SAV-23 to SAV-25 *new* |
| Saved pets | With nothing saved, the page offers **Explore All Pets**, which opens Browse | SAV-26 *new* |
| Browse | The location filter is now **Region > Province > City or municipality** dropdowns from the same lists as listings, instead of a text box | BRW-03, BRW-12, PET-20 *changed*, BRW-17, BRW-18 *new* |
| Removed | **Happy Tails** is gone: the gallery and story pages, **Share a Happy Tail** buttons, the admin **Stories** page and dashboard card, story emails and the 30-day reminder. Stories saved before are deleted when the database updates | RMV-01 to RMV-03 *new*, ADM-01, NAV-06, GDE-03 *changed* |

### Earlier update (guides and dashboards)

| Area | What testers see | Checks |
|---|---|---|
| Admin | An **Admin dashboard** with counters | ADM-01 *new* |
| Guides | **How to adopt** (steps, an "Am I ready to adopt?" checklist and care tips for the Philippines) and **About** pages, in the menu and the footer | GDE-01 to GDE-03 *new* |
| Rescuers | **My pets** shows counters for pending applications, unread messages and available cats, and a banner when something is waiting | DSH-01, DSH-02 *new* |
| Navigation | **How to adopt** in the menu; **Privacy** moved to the footer; administrators get **Dashboard** | NAV-06 *new* |

### Earlier update (post-adoption chat)

| Area | What testers see | Checks |
|---|---|---|
| Chat | Approving an application opens a private chat between the adopter and the rescuer or shelter, with a welcome message | CHT-01, CHT-02 *new* |
| Chat | **Open chat** on approved applications in **My applications** and on the owner's **Applications** page; the approval email links to the chat | CHT-01 *new*, EML-04 *changed* |
| Chat | Text and photos, quick replies, Enter to send, "Seen", a safe-handover tip, and new messages appearing without reloading | CHT-03 to CHT-11 *new* |
| Chat | One email when a new message arrives, until you read it | CHT-08 *new* |
| Messages | A **Messages** link with an unread count in the menu, and an inbox with search and an **All / Unread** switch | CHT-12, NAV-05 *new* |
| Safety | Messaging pauses when the other member is suspended; administrators can read a chat but not send or mark it read | CHT-13 to CHT-15, MOD-26 *new* |

### Earlier update (profiles, cat profiles, addresses and emails)

| Area | What testers see | Checks |
|---|---|---|
| Registration | A required **I agree to the Terms of Service and Privacy Policy** box, with links to both pages; a **Terms** link in the footer | REG-13, REG-14 *new* |
| Navigation | Your first name at the top right, instead of your email, opens your public profile. Only your own profile has **Edit profile** and **Account and verification** | NAV-01 to NAV-04 *new* |
| Profiles | **Edit profile**: photo, bio, address (region to barangay, street, postal code), contact number, service area (rescuers and shelters) and social links. The public page shows only the city and province | PRF-01 to PRF-14 *new* |
| Listings | Personality, spayed/neutered, vaccinations, FIV/FeLV and medical notes | PET-13, PET-14 *new* |
| Listings | Up to 8 photos per pet, with captions and a main photo, on a new **Photos** page; **Edit** no longer changes photos | PET-07, PET-08 *changed*, PET-15 to PET-17 *new* |
| Listings | **Also looking for a foster home** shows the pet as **Needs foster** | PET-18 *new* |
| Listings | The pet's location is chosen from Region > Province > City/Municipality lists, starting with your profile's location | PET-19, PET-20 *new* |
| Browse | A **Spayed or neutered** filter and a **Needs foster** status | BRW-14, BRW-15 *new* |
| Applications | Home address from Region > Province > City/Municipality > Barangay lists, pre-filled from your profile or last application, with **Save this address to my profile** | APP-04 *changed*, APP-16 to APP-23 *new* |
| Emails | The rescuer gets an email for each new application; the adopter gets one when approved, and a polite one when rejected or when the pet goes to someone else | EML-01 to EML-06 *new* |
| Moderation | Admins tick the photos to delete | MOD-13 *changed* |

### Earlier update (login and safeguards)

| Area | What testers see | Checks |
|---|---|---|
| Login | An email with no account opens an "Account does not exist" popup with a **Register** button | LOG-01 *changed*, LOG-04 *new* |
| Login | Logging in to an unverified account with the right password sends a new code and opens the code page | OTP-01 *changed*, OTP-11 and OTP-12 *new* |
| Login | There is no **Verify email** link; the code page opens after registering or logging in | LOG-05 *new* |
| Listings | Saving an edit form after someone else changed the listing is refused with a message | SAF-04, SAF-05 *new* |
| Listings | Photos also need a `.jpg`, `.jpeg`, `.png` or `.webp` file name | PET-03 *changed*, SAF-06 *new* |
| Security | Login, code and password reset forms accept 20 submissions a minute each | SAF-03 *new* |
| Errors | Friendly "Page not found", "Access denied" and "Too many attempts" pages | SAF-01, SAF-02 *new* |
| Moderation | A removed listing stays visible to its owner and in the adopter's applications | SAF-07 *new* |
| Setup | Automated tests: `dotnet test` | [Step 6](#6-run-the-automated-tests-optional) |

## Part 1: Local setup (Windows and Mac)

Follow the part of each step for your computer. Use PowerShell on Windows and Terminal on a Mac.

### 1. Install the prerequisites

#### Windows

| Tool | Notes |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Version 10.0.401 or a later 10.0 release |
| [SQL Server Express or LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb) | LocalDB is the default |
| [Git for Windows](https://git-scm.com/download/win) | |

Open a **new** PowerShell window and check them:

```powershell
dotnet --list-sdks     # must list 10.0.401 or a later 10.0 release
git --version
sqllocaldb info        # must list MSSQLLocalDB (skip if you use SQL Server Express)
```

#### Mac

| Tool | Notes |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Version 10.0.401 or a later 10.0 release. Choose Arm64 for Apple silicon or x64 for Intel |
| [Docker Desktop](https://docs.docker.com/desktop/setup/install/mac-install/) | Runs SQL Server, which has no Mac version |
| Git | `xcode-select --install` |

**Apple silicon only:** in Docker Desktop, open Settings > General, choose *Apple Virtualization framework*, turn on *Use Rosetta for x86_64/amd64 emulation on Apple Silicon* and restart Docker. SQL Server has no Apple silicon version, so it runs through emulation.

Open a **new** Terminal window and check them. The first command must list 10.0.401 or a later 10.0 release:

```bash
dotnet --list-sdks
git --version
docker version
```

Start SQL Server once. Replace the sample password with your own, using the same rules as in step 3 but without a semicolon or quote, and keep the single quotes:

```bash
docker run --platform linux/amd64 --name spap-sql -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=Replace-Me-456!' -p 127.0.0.1:1433:1433 -v spap-sql:/var/opt/mssql -d mcr.microsoft.com/mssql/server:2022-latest
```

`ACCEPT_EULA=Y` accepts Microsoft's SQL Server license terms. Wait about a minute, then repeat this until it prints a line:

```bash
docker logs spap-sql 2>&1 | grep "SQL Server is now ready for client connections"
```

After restarting the Mac, open Docker Desktop and run `docker start spap-sql`. Do not repeat `docker run`.

### 2. Clone the repository

Windows and Mac:

```text
git clone https://github.com/primvire/StrayPetsAdoption.git
cd StrayPetsAdoption
```

Run every later command from this folder. Clone only once, and not inside another copy of the project.

### 3. Configure user secrets (once)

User secrets stay in your user profile and are never committed. Replace the sample email and password first. The password needs at least 8 characters, with an uppercase letter, a lowercase letter, a digit and a symbol. Keep the single quotes.

#### Windows

```powershell
$web = "src/StrayPetsAdoption.Web"

# Administrator account, created the first time the app starts
dotnet user-secrets set "AdminSeed:Email" 'admin@example.com' --project $web
dotnet user-secrets set "AdminSeed:Password" 'Replace-Me-123!' --project $web

# Folder for uploaded files; it must be outside the cloned folder
dotnet user-secrets set "Storage:Root" "$env:LOCALAPPDATA\StrayPetsAdoption-QA" --project $web

# Random 32-byte key, in Base64, that encrypts uploaded IDs and certificates; an existing key is kept
if (-not (dotnet user-secrets list --project $web | Select-String '^Storage:EncryptionKey = .')) {
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    dotnet user-secrets set "Storage:EncryptionKey" ([Convert]::ToBase64String($bytes)) --project $web
}
```

**SQL Server Express only:** point the app to your instance. Skip this if you use LocalDB.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" 'Server=.\SQLEXPRESS;Database=StrayPetsAdoptionDb;Trusted_Connection=True;TrustServerCertificate=True;' --project $web
```

#### Mac

These set the administrator, a folder for uploaded files outside the cloned folder, a random 32-byte encryption key, and the connection to the SQL Server container. In the last line, use the password from step 1.

```bash
web=src/StrayPetsAdoption.Web
dotnet user-secrets set "AdminSeed:Email" 'admin@example.com' --project $web
dotnet user-secrets set "AdminSeed:Password" 'Replace-Me-123!' --project $web
dotnet user-secrets set "Storage:Root" "$HOME/StrayPetsAdoption-QA" --project $web
dotnet user-secrets list --project $web | grep -q '^Storage:EncryptionKey = .' || dotnet user-secrets set "Storage:EncryptionKey" "$(openssl rand -base64 32)" --project $web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" 'Server=127.0.0.1,1433;Database=StrayPetsAdoptionDb;User Id=sa;Password=Replace-Me-456!;TrustServerCertificate=True;' --project $web
```

#### Windows and Mac

- **Keep the same encryption key.** The app refuses to start if the key no longer matches the files in `Storage:Root`. Every clone on your computer shares the same secrets, so do not create a new key for a new clone. Keep a copy of the key in a password manager.
- **The administrator's email must not be used to register a test account.** Changing `AdminSeed:Password` later does not change an existing account's password.
- Do not share your secrets or paste the output of `dotnet user-secrets list` into a bug report.

#### How codes are delivered

By default, every 6-digit verification and reset code is **printed in the terminal** that runs the app, even for a real email address, and nothing is emailed:

```text
===== EMAIL NOT SENT (dev fallback) =====
To: adopter1@example.com
Subject: Verify your email address
Your verification code is 123456. It expires in 10 minutes. ...
=========================================
```

If you have already set up Gmail, as described next, you can still switch back to the terminal.

#### Send codes through Gmail (optional)

The server settings are already in `appsettings.json` (`smtp.gmail.com`, port 587, always encrypted). You add only the sending account. The app uses SMTP only when the host, username, password and sender address are all set; otherwise it prints the codes.

**1. Create an app password.** Use a Gmail account made for testing. The app cannot use its normal password.

- Turn on [2-Step Verification](https://myaccount.google.com/signinoptions/two-step-verification) for that account.
- Open [App passwords](https://myaccount.google.com/apppasswords), create one named `Stray Pets QA` and copy its 16 characters **without the spaces**. Google shows it only once.
- If the page is not available, the account is probably a work or school account, uses Advanced Protection, or has only security keys for 2-Step Verification. Use another account.

**2. Save the account on your computer.** Replace all three sample values and keep the single quotes. The sender address must be the same Gmail address. The commands are the same on Windows and Mac:

```text
dotnet user-secrets set "Smtp:Username" 'your-test-account@example.com' --project src/StrayPetsAdoption.Web
dotnet user-secrets set "Smtp:Password" 'your-16-character-app-password' --project src/StrayPetsAdoption.Web
dotnet user-secrets set "Smtp:FromAddress" 'your-test-account@example.com' --project src/StrayPetsAdoption.Web
```

Or use environment variables, which last until you close that terminal and win over user secrets.

Windows (PowerShell):

```powershell
$env:Smtp__Username = 'your-test-account@example.com'
$env:Smtp__Password = 'your-16-character-app-password'
$env:Smtp__FromAddress = 'your-test-account@example.com'
```

Mac:

```bash
export Smtp__Username='your-test-account@example.com'
export Smtp__Password='your-16-character-app-password'
export Smtp__FromAddress='your-test-account@example.com'
```

**3. Restart the app and register with an address whose inbox you can open.** The code arrives by email and is not printed. Check the spam folder too.

- **Never put the account or app password in `appsettings.json` or any other file in the clone.**
- Changing the Google account's password cancels its app passwords; create a new one.
- Gmail limits a personal account to about 500 emails a day.
- Delete the app password on the Google page when testing ends.

#### Print codes in the terminal instead

For one run, blank the host. Your saved account is kept:

```text
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http -- --Smtp:Host=
```

This works with the `qa` profile too. To stop using Gmail for good, remove the saved account and close any terminal where you set the environment variables:

```text
dotnet user-secrets remove "Smtp:Username" --project src/StrayPetsAdoption.Web
dotnet user-secrets remove "Smtp:Password" --project src/StrayPetsAdoption.Web
dotnet user-secrets remove "Smtp:FromAddress" --project src/StrayPetsAdoption.Web
```

### 4. Start the app

Windows and Mac:

```text
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
```

or

```text
dotnet run --project src/StrayPetsAdoption.Web --launch-profile qa
```

| Profile | Use it for |
|---|---|
| `http` | Everyday testing, with detailed error pages |
| `qa` | Production-style error pages and the sample-image warning banner |

Open **http://localhost:5172** in Edge, Chrome or Firefox. Do not use Safari with the `qa` profile, because it may refuse the secure login cookie on `http://`. The database is created and updated automatically. Press **Ctrl+C** in the terminal to stop the app.

If the app stops with an encryption key error, see [Fix a changed encryption key](#fix-a-changed-encryption-key). For any other error, see [Troubleshooting](#troubleshooting).

### 5. Get updates

Stop the app first, then, on Windows or Mac:

```text
git pull origin main
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
```

Your secrets, accounts and uploads are kept. Database changes, such as new columns, are applied automatically when the app starts. Reopen any form that was open before the update.

### 6. Run the automated tests (optional)

Windows and Mac, from the cloned folder:

```text
dotnet test
```

The last line must say `Failed: 0`. The tests use their own in-memory databases; your accounts and uploads are not touched.

If Node.js is installed, also check the page scripts (address dropdowns, chat, readiness checklist, saved pets, photo picker, password eye button and photo gallery). Each must end with `all passed`.

Windows (PowerShell):

```text
Get-ChildItem tests/js/*.test.js | ForEach-Object { node $_.FullName }
```

Mac (Terminal):

```text
for f in tests/js/*.test.js; do node "$f"; done
```

### Troubleshooting

| Problem | Fix |
|---|---|
| `Storage:EncryptionKey is missing or invalid` | Run step 3 |
| `Storage:EncryptionKey does not match the key used for the documents`, or `AuthenticationTagMismatchException` at startup | See [Fix a changed encryption key](#fix-a-changed-encryption-key). Do not create another key, unless you [start fresh](#start-fresh-delete-the-qa-storage-data) |
| `Storage:Root must be outside the app folder` | Choose a folder outside the clone |
| The database cannot be reached (Windows) | **LocalDB:** run `sqllocaldb start MSSQLLocalDB`. If the Express command in step 3 was run by mistake, also run `dotnet user-secrets remove "ConnectionStrings:DefaultConnection" --project src/StrayPetsAdoption.Web`. **Express:** check its service and connection string |
| The database cannot be reached (Mac) | Open Docker Desktop, run `docker start spap-sql`, wait a minute and start the app again |
| Login failed for user 'sa' (Mac) | The password in the connection string must match the one used in `docker run` |
| The SQL Server container stops or never becomes ready (Mac) | Run `docker logs spap-sql`. A weak password stops it. On Apple silicon, also check the Rosetta setting in step 1, update Docker Desktop and keep the 2022 image |
| LocalDB does not start on a newer SSD | See Microsoft's [disk sector size fix](https://learn.microsoft.com/troubleshoot/sql/database-engine/database-file-operations/troubleshoot-os-4kb-disk-sector-size) |
| `Keyword not supported: 'host'` | Your saved connection string is for PostgreSQL. On Windows with LocalDB, run `dotnet user-secrets remove "ConnectionStrings:DefaultConnection" --project src/StrayPetsAdoption.Web`; otherwise set it again as in step 3 |
| Port 5172 is in use | Stop the other copy of the app |
| "Too many attempts" | Wait a minute. Each login, code and password reset form accepts 20 submissions a minute from one computer |
| "This listing changed after you opened it" | Someone, or an application, changed the listing after you opened the form. Check the values shown and save again |
| No code received | Wait a minute, then resend. If Gmail is set up, check your inbox and spam folder, then the terminal for an error; otherwise check the terminal |
| Codes are still printed after setting up Gmail | One of the three `Smtp` values is missing, `--Smtp:Host=` is in the command, or an older `Smtp:Host` secret is empty. Restart the app after every change |
| `535`, "Username and Password not accepted" or "unexpectedly disconnected" in the terminal | Use an app password without spaces, not the normal password, and check the username. If the Google password changed, create a new app password |
| The email could not be sent through SMTP | Read the cause below it in the terminal. If your network blocks port 587, run `dotnet user-secrets set "Smtp:Port" 465 --project src/StrayPetsAdoption.Web`, or print codes instead |
| Administrator cannot log in | Check `AdminSeed` for typing errors; a weak password stops the app with an error at startup |

#### Fix a changed encryption key

The app stops every time you start it, with this message near the top of a long error:

```text
Storage:EncryptionKey does not match the key used for the documents in Storage:Root. Restore the original key.
```

The saved key was replaced after documents had been encrypted with an earlier one, usually by running an older copy of step 3 again. **Pulling, cloning again, rebuilding or only creating another key does not fix it.** Choose A or B, and run the commands from the folder you cloned. If you do not need your earlier uploads, you can [start fresh](#start-fresh-delete-the-qa-storage-data) instead.

**A. You have the original key.** Put it back; nothing is lost. Then start the app.

```text
dotnet user-secrets set "Storage:EncryptionKey" 'your-original-key' --project src/StrayPetsAdoption.Web
```

**B. You do not have it.** Set the old documents aside and continue with the current key. Accounts, listings and pet photos are kept. IDs and certificates uploaded earlier cannot be opened without the original key.

1. Stop the app with **Ctrl+C**.
2. Rename the documents folder. Paste the whole block; it finds the folder from your saved `Storage:Root`.

   Windows (PowerShell):

   ```powershell
   $line = dotnet user-secrets list --project src/StrayPetsAdoption.Web | Select-String '^Storage:Root = (.+)$'
   if ($line) {
       $docs = Join-Path $line.Matches[0].Groups[1].Value.Trim() 'VerificationDocs'
       Rename-Item $docs "VerificationDocs-old-$(Get-Date -Format yyyyMMdd-HHmmss)" -PassThru
   } else { 'Storage:Root is not set. Run step 3 first.' }
   ```

   Mac (Terminal):

   ```bash
   root="$(dotnet user-secrets list --project src/StrayPetsAdoption.Web | sed -n 's/^Storage:Root = //p')"
   if [ -n "$root" ]; then
     mv "$root/VerificationDocs" "$root/VerificationDocs-old-$(date +%Y%m%d-%H%M%S)" && ls "$root"
   else
     echo 'Storage:Root is not set. Run step 3 first.'
   fi
   ```

   The output must show a folder named `VerificationDocs-old-` and the date. If it says the folder does not exist or is in use, check that the app is stopped and that you are in the cloned folder.
3. Start the app. It creates a new `VerificationDocs` folder:

   ```text
   dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
   ```

4. **Save the current key in a password manager.** It is on the `Storage:EncryptionKey` line of `dotnet user-secrets list --project src/StrayPetsAdoption.Web`. Do not share that output.

Test document viewing with newly registered accounts, because the older accounts' documents no longer open. Keep the renamed folder in case you find the original key.

#### Start fresh: delete the QA storage data

Use this when you do not need your earlier uploads. It also clears an encryption key error.

> **This cannot be undone.** It permanently deletes every uploaded ID, certificate and pet photo in the QA folders, and all saved secrets, including the encryption key, administrator and Gmail app password. To keep your listings and photos, use [Fix a changed encryption key](#fix-a-changed-encryption-key) instead.

Stop the app with **Ctrl+C**, then run these from the folder you cloned.

**1. Delete the QA storage folders.** This includes variants such as `StrayPetsAdoption-QA-v2` and `StrayPetsAdoption-QA-clean`.

Windows:

```powershell
Remove-Item "$env:LOCALAPPDATA\StrayPetsAdoption-QA*" -Recurse -Force -ErrorAction SilentlyContinue
```

Mac:

```bash
rm -rf "$HOME"/StrayPetsAdoption-QA*
```

*Check:* `Get-ChildItem "$env:LOCALAPPDATA\StrayPetsAdoption-QA*"` (Windows) or `ls -d "$HOME"/StrayPetsAdoption-QA*` (Mac) finds nothing.

**2. Clear the user secrets, then set a clean storage folder and a new key.**

Windows:

```powershell
$web = "src/StrayPetsAdoption.Web"
dotnet user-secrets clear --project $web

$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)

dotnet user-secrets set "Storage:Root" "$env:LOCALAPPDATA\StrayPetsAdoption-QA" --project $web
dotnet user-secrets set "Storage:EncryptionKey" $key --project $web
```

Mac:

```bash
web=src/StrayPetsAdoption.Web
dotnet user-secrets clear --project $web
dotnet user-secrets set "Storage:Root" "$HOME/StrayPetsAdoption-QA" --project $web
dotnet user-secrets set "Storage:EncryptionKey" "$(openssl rand -base64 32)" --project $web
```

*Check:* `dotnet user-secrets list --project $web` shows `Storage:Root` and `Storage:EncryptionKey`. Save the key in a password manager and do not share that output.

**3. Add the other secrets you need.** Use the commands in step 3 of the setup:

| Secret | Needed |
|---|---|
| `AdminSeed:Email`, `AdminSeed:Password` | If you reset the database, or have no administrator account yet |
| `ConnectionStrings:DefaultConnection` | SQL Server Express and Mac only. LocalDB needs none |
| `Smtp:*` | Only to send codes through Gmail; otherwise they are printed in the terminal |

**4. Reset the database (optional).** Without this, the old accounts and listings stay, but their documents and photos no longer open. This permanently deletes every account, listing and application in the database your secrets point to:

```text
dotnet tool restore
dotnet ef database drop --project src/StrayPetsAdoption.Web
```

Check the database name it shows, then answer `y`. The app creates the database again when it starts.

**5. Start the app:**

```text
dotnet run --project src/StrayPetsAdoption.Web --launch-profile http
```

*Check:* it starts without `AuthenticationTagMismatchException` and creates a new `StrayPetsAdoption-QA` folder.

## Part 2: Test case checklist

### Before you start

- Use a separate browser profile or private window for each account, so several accounts stay signed in at once. Private windows of one browser share a session.
- Choose email addresses by how the app sends its codes:
  - **SMTP configured:** use real addresses whose inbox you can open. Codes arrive by email; check the spam folder too. Do not use made-up addresses, because their emails bounce.
  - **SMTP not configured (the setup in Part 1):** use any address, real or made up, such as `adopter1@example.com`. Codes appear in the terminal and nothing is emailed.
- Each account needs its own address. With Gmail, one inbox is enough: `yourname+adopter1@gmail.com` and `yourname+rescuer1@gmail.com` count as different accounts here, but both deliver to `yourname@gmail.com`.
- In the test cases, a code is *sent* when it arrives by email or appears in the terminal.
- Tick the **Terms of Service and Privacy Policy** box in every registration unless a check says otherwise.
- **Account and verification** is the page with your ID status and upload forms: click your first name at the top right, then **Account and verification**. **My profile**, in the same menu, is your public page.
- Register every account with its **Name** and **Surname** in separate boxes, for example Name `Juan`, Surname `Dela Cruz`, Suffix **None**.
- There is no **Verify email** link. To reach the code page, register, or log in to the unverified account with its password.
- Login, code and password reset forms accept 20 submissions a minute each from one computer. If you see "Too many attempts", wait a minute; only SAF-03 needs it on purpose.
- The checklist is cumulative. Run the sections in order.

**Accounts**

| Name used below | Account type |
|---|---|
| Admin | Your `AdminSeed` account |
| Adopter 1, Adopter 2 | Adopter |
| Rescuer 1, Rescuer 2 | Rescuer |
| Shelter 1 | Shelter |

**Sample files**

| File | Windows | Mac |
|---|---|---|
| `id.png`, `pet.jpg` | Draw SAMPLE in Paint and save | Type SAMPLE in TextEdit and take a screenshot with Shift+Command+4; use Preview > File > Export to save the JPEG |
| `pet2.jpg`, `pet3.png`, `tall.jpg` | Draw SAMPLE 2 and SAMPLE 3 in two colours; for `tall.jpg`, make the picture much taller than it is wide | The same, with two more screenshots; crop one to a tall shape |
| `cert.pdf` | In Notepad, type SAMPLE and print to *Microsoft Print to PDF* | In TextEdit, type SAMPLE and choose File > Export as PDF |
| `fake.jpg` | In Notepad, type any text and save as `fake.jpg` with type *All files* | `echo sample > fake.jpg` |
| `big6.jpg` | `fsutil file createnew big6.jpg 6291456` | `mkfile 6m big6.jpg` |
| `big11.jpg` | `fsutil file createnew big11.jpg 11534336` | `mkfile 11m big11.jpg` |

Mark a box only when the result matches exactly.

### 1. Registration and email OTP

- [ ] **REG-01** Register **Adopter 1** with `id.png`. *The Verify email page opens and a 6-digit code is sent.*
- [ ] **REG-02** Register **Rescuer 1** with `id.png`. *Same result; the shelter fields are hidden.*
- [ ] **REG-03** Register **Shelter 1** with a shelter name, `id.png` and `cert.pdf`. *Same result.*
- [ ] **REG-04** Register another Shelter with an image as its certificate. *Accepted.*
- [ ] **REG-05** Register a Shelter without a name or certificate. *Refused: "Enter the shelter name." and "Upload the shelter certificate."*
- [ ] **REG-06** Register without an ID. *Refused: "Upload a valid government ID."*
- [ ] **REG-07** Use `fake.jpg` as the ID, then `cert.pdf` as the ID (choose *All files* in the file picker; on a Mac, choose *Show Options* first). *Both refused: "The ID must be a valid JPEG, PNG or WebP image."*
- [ ] **REG-08** Use `fake.jpg` as a shelter certificate. *Refused: "The certificate must be a PDF or a valid JPEG, PNG or WebP image."*
- [ ] **REG-09** Use `big11.jpg` as the ID. *Refused: "The document must not be empty or larger than 10 MB."*
- [ ] **REG-10** Register with an email already in use. *Refused: "An account with this email already exists."*
- [ ] **REG-11** Try mismatched passwords, a password of 7 characters, and `password`. *Each is refused with an explanation.*
- [ ] **REG-12** The account type list. *Offers Adopter, Rescuer and Shelter only; never Admin.*
- [ ] **REG-13** Fill in a valid registration but leave the terms box unticked. *Refused: "You must agree to the Terms of Service and Privacy Policy." No account is created and no code is sent.*
- [ ] **REG-14** Open the **Terms of Service** and **Privacy Policy** links on the registration page and in the footer. *Both pages open and show version v1.0.*
- [ ] **REG-15** *New.* Look at the top of the registration form. *Three boxes under **Your name**: **Name** (example "Juan", with "e.g. Juan or Maria Clara" below), **Surname** (example "Dela Cruz", with "e.g. Dela Cruz or Santos") and **Suffix (optional)**, a list with None, Jr., Sr., II, III, IV and V, set to None. A line says to write the name as it appears on the valid ID.*
- [ ] **REG-16** *New.* Leave Name empty, then Surname empty. *Refused: "Enter your name." and "Enter your surname."*
- [ ] **REG-17** *New.* Register **Adopter 2** with Name `Maria Clara`, Surname `Santos`, Suffix **None**. *Accepted. After verifying, the top right shows `Maria`.*
- [ ] **REG-18** *New.* Register **Rescuer 2** with Name `Jose`, Surname `Reyes`, Suffix **Jr.** *Accepted. As Admin, **Users** shows "Jose Reyes Jr.", and searching `Reyes` finds it.*
- [ ] **REG-19** *New.* Type two spaces between the words of a name, or spaces before it. *The saved name has single spaces and none at the ends.*
- [ ] **PWT-01** *New.* On **Register**, type a password, then click the eye button inside the box. *The password becomes readable and the icon changes to a crossed-out eye. A screen reader announces "Hide password", pressed. Click again: hidden, "Show password".*
- [ ] **PWT-02** *New.* Do the same in **Confirm password**. *Each box has its own eye button and works on its own.*
- [ ] **PWT-03** *New.* On **Log in**, show the password, then log in. *Login works. If the browser offers to save the password, it saves it as a password.*
- [ ] **PWT-04** *New.* On **Choose a new password** (after a reset code, section 6), try both boxes; then turn off JavaScript and reload. *The eye buttons work. Without JavaScript they are not shown and the boxes are ordinary password boxes.*
- [ ] **OTP-01** Within a minute of registering, log in as **Adopter 1** with the correct password. *Not signed in; the Verify email page opens with "Your email is not verified yet. Use the latest code we sent you." No new code is sent, and the code from registration still works.*
- [ ] **OTP-02** Enter a wrong 6-digit code. *"The code is invalid or has expired."*
- [ ] **OTP-03** Enter the correct code. *"Your email is verified." and login works.*
- [ ] **OTP-04** Submit the same code again. *Refused; a code works once.*
- [ ] **OTP-05** With a new unverified account, choose **Resend code** within a minute of registering. *The usual message appears, but no new code is sent.*
- [ ] **OTP-06** Wait a minute and resend. *A new code is sent; the old one is refused.*
- [ ] **OTP-07** Enter 5 wrong codes, then the correct one. *The correct code is refused too. A new code works.*
- [ ] **OTP-08** Wait more than 10 minutes before entering a code. *Refused as expired.*
- [ ] **OTP-09** Request codes until 5 were issued within an hour, counting the one from registration. *No sixth code is sent.*
- [ ] **OTP-10** Resend for an email that is not registered. *Same message; no code is sent.*
- [ ] **OTP-11** With another unverified account, wait a minute after its last code, then log in with the correct password. *"Your email is not verified yet. We sent a new 6-digit verification code to your email." The earlier code is refused; the new one works.*
- [ ] **OTP-12** Log in to an unverified account with a wrong password. *"Invalid email or password." No code is sent.*
- [ ] **LOG-01** Log in with a wrong password. *"Invalid email or password."*
- [ ] **LOG-02** Enter a wrong password 5 times, then the correct one. *"Too many failed attempts. Try again later." Login works after 5 minutes.*
- [ ] **LOG-03** Log out, then open `/Profile`. *The login page opens; after login you return to **Account and verification**.*
- [ ] **LOG-04** Log in with an email that has no account. *A popup: "Account does not exist". **Close** returns to the login page; **Register** opens registration with that email filled in.*
- [ ] **LOG-05** Look for a **Verify email** link on the login page, the registration page and the menu. *There is none; the code page opens only after registering or logging in to an unverified account.*

Verify the email of every account in the table, and register **Adopter 2** and **Rescuer 2**, before continuing.

### 2. Identity and shelter verification

#### Pending restrictions

- [ ] **VER-01** **Adopter 1**: open **Account and verification**. *Valid ID is "Pending review" and there is no upload form.*
- [ ] **VER-02** **Rescuer 1** and **Shelter 1**: choose **List a pet**. *Sent to **Account and verification**: "Your account must be verified before you can create or edit listings."*
- [ ] **VER-03** Unapproved members. *No Verified badge in the navbar.*
- [ ] **VER-04** **Adopter 1** (repeat after a pet exists, before approving Adopter 1): choose **Apply to Adopt**. *Sent to **Account and verification**: "Your ID must be approved before you can apply to adopt."*

#### Admin review

- [ ] **VER-05** **Admin**: open **Verifications**. *Verified-email accounts with waiting documents are listed, oldest first. Accounts with unverified emails are not.*
- [ ] **VER-06** Open **Review** for an adopter. *The ID image is previewed, and opens in a new tab.*
- [ ] **VER-07** Open **Review** for **Shelter 1**. *ID preview and an **Open PDF** link, each with its own decision.*
- [ ] **VER-08** **Download** an ID and a certificate. *Both files open correctly.*
- [ ] **VER-09** Copy a document's address. Open it signed out, then as **Adopter 1**. *Signed out: login page. Adopter: access denied.*
- [ ] **VER-10** Open the `VerificationDocs` folder in `Storage:Root` and try to open a file. *Names end in `.enc` and the content is unreadable.*
- [ ] **VER-11** Reject **Adopter 2**'s ID without a reason, then with one. *Without: refused. With: "Document rejected."*
- [ ] **VER-12** Approve **Rescuer 1**, **Rescuer 2** and **Shelter 1**'s ID only. *"Document approved." Shelter 1 still cannot list pets and has no badge.*
- [ ] **VER-13** Approve **Shelter 1**'s certificate. *Shelter 1 can list pets.*
- [ ] **VER-14** Open the same review in two tabs, approve in one, then reject in the other. *The second is refused with a message.*

#### Re-upload

- [ ] **VER-15** **Adopter 2**: open **Account and verification**. *Rejected, with the reason and an upload form.*
- [ ] **VER-16** Upload a new ID. *"Your ID was submitted for review." The status is pending and the account is back in the queue.*
- [ ] **VER-17** **Admin**: approve it. *Adopter 2 is verified without logging in again.*
- [ ] **VER-18** Reject the certificate of the shelter from REG-04; that shelter submits a new one. *The reason is shown, and the new one can be approved.*

#### Rescuer to Shelter upgrade

- [ ] **VER-19** Register one more rescuer, verify its email and, without approving it, open **Account and verification**. *No upgrade form is shown.*
- [ ] **VER-20** **Rescuer 2** (approved): submit a shelter name and certificate. *Status Pending; the account stays a Verified Rescuer and can still list pets.*
- [ ] **VER-21** **Admin**: reject it. *Still a Verified Rescuer; the reason is shown.*
- [ ] **VER-22** Submit again and approve. *The account type becomes Shelter, the badge becomes **Verified Shelter**, the shelter name is shown, and existing listings are kept.*

#### Verified badges

Check each place once the matching account is verified. Finish these after sections 3 and 4.

- [ ] **BDG-01** Header of Adopter, Rescuer and Shelter: **Verified Adopter**, **Verified Rescuer**, **Verified Shelter**, next to **Log out** on a wide window, and in the account menu under your first name on any window.
- [ ] **BDG-02** Pet cards in Browse pets ("By [name]" with the tag).
- [ ] **BDG-03** Pet details, beside *Listed by*. A verified shelter appears under its shelter name.
- [ ] **BDG-04** The applicant's name on the owner's Applications page.
- [ ] **BDG-05** A rejected, pending or suspended account. *No badge anywhere.*

### 3. Pet listings and public gallery

#### Create, edit, delete

- [ ] **PET-01** *Changed.* **Rescuer 1**: list a pet with `pet.jpg`. *"Pet listed." The pet is Available, and visible when signed out.*
- [ ] **PET-02** *Changed.* Submit an empty form, then one without a photo. *Refused; required fields are named, and "Choose at least one photo."*
- [ ] **PET-03** *Changed.* Choose `cert.pdf` as a photo; then choose `fake.jpg` and save. *`cert.pdf` is refused at once below the box: "cert.pdf is not a JPG, PNG or WebP photo." `fake.jpg` passes the box (its name ends in .jpg) but saving is refused: "fake.jpg: The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels." Nothing is listed.*
- [ ] **PET-04** *Changed.* Choose `big6.jpg`. *Refused at once: "big6.jpg is larger than 5 MB." With JavaScript off, saving is refused: "big6.jpg: The photo must be 5 MB or smaller."*
- [ ] **PET-05** Enter an age of -1, then 361. *Both refused.*
- [ ] **PET-06** Enter `<script>alert(1)</script>` as the story. *Shown as plain text; nothing runs.*
- [ ] **PET-07** *Changed.* Edit a pet's details and save. *Text changes; the photos stay. The Edit page shows the listing's photos on the right, with **Make main** and **Delete** under each, and a box to add more.*
- [ ] **PET-08** *Changed.* On **Edit listing**, choose **Make main** under the second photo. *"Main photo changed." The page reloads with that photo first and marked **Main photo**; the Browse card and the pet page show it.*
- [ ] **PET-09** Upload a phone photo that contains GPS data, then download it from the site and check *Properties > Details* (Windows) or Preview's *Tools > Show Inspector* (Mac). *No GPS or camera data. Use a photo you do not mind uploading.*
- [ ] **PET-10** Delete a pet that never had applications or moderation. *"Listing deleted." It disappears.*
- [ ] **PET-11** Delete a pet with a pending application (during section 4). *Refused: "This pet has pending applications. Resolve them before deleting the listing."*
- [ ] **PET-12** Delete a pet whose applications are all resolved. *"Listing archived to preserve its history." It is hidden from the public and marked Archived in My pets.*
- [ ] **PET-13** *Changed.* List a cat with personality traits (tap the pills; chosen ones turn blue with a ✓), spayed/neutered, vaccinations **Up to date**, FIV/FeLV **Negative** and medical notes. *The pet page shows the traits and a health checklist with each value.*
- [ ] **PET-14** List a dog with an FIV/FeLV value. *The dog's page has no FIV/FeLV line.*
- [ ] **PET-15** On **Edit listing** (or **Photos**), add photos until there are 8. *The add box is replaced by "This listing has the maximum of 8 photos. Delete one to add another."*
- [ ] **PET-16** Add a caption to a photo, then delete the main photo. *The caption shows under the photo on the pet page. After deleting, the next photo becomes the main one.*
- [ ] **PET-17** Delete photos until one is left, on **Edit listing** and on **Photos**. *The last photo has no Delete button on either page.*
- [ ] **PET-18** Tick **Also looking for a foster home** and save. *The pet shows **Needs foster** and a foster notice. After an application is made and withdrawn, it shows Needs foster again.*
- [ ] **PET-19** Open **List a pet** after saving a city on your profile. *Region, province and city are already chosen. Choosing `Laguna` with `Dasmariñas` is refused: "Choose the region, province and city or municipality where the pet is."*
- [ ] **PET-20** Save a pet in City of Dasmariñas, Cavite, then on **Browse** choose CALABARZON > Cavite > City of Dasmariñas. *The pet is found; its location reads "City of Dasmariñas, Cavite".*

- [ ] **PET-21** *New.* Open **List a Pet** on a wide window. *Two columns: on the left Name; Species and Breed; Age (months), Sex and Size; Health summary; Story and details; then **Save** and **Cancel**. On the right Location (Region, Province, City or municipality, one under another) and **Photos (JPG, PNG, or WebP, up to 5 MB each)**, then Personality, Health details and the foster box. On a phone-width window everything is in one column with Save at the end.*
- [ ] **PET-22** *New.* Choose `pet.jpg`, `pet2.jpg` and `pet3.png` at once. *Three thumbnails appear; the first is marked **Cover**. Each has **Remove**, and the others have **Make cover**.*
- [ ] **PET-23** *New.* Choose **Make cover** on the second, **Remove** the third, then choose `pet3.png` again in the same box. *The second becomes the cover; the third disappears ("pet3.png removed.") and comes back when chosen again. The box says "3 files".*
- [ ] **PET-24** *New.* Save the listing. *"Pet listed." On the pet's page and its Browse card, the photo you chose as the cover is the main photo; the other two follow in order.*
- [ ] **PET-25** *New.* Choose 9 photos at once (copy `pet.jpg` under different names). *The first 8 are kept; the ninth is refused: "... was not added: up to 8 photos."*
- [ ] **PET-26** *New.* With JavaScript off, choose `pet.jpg` and `big6.jpg` together and save. *Refused: "big6.jpg: The photo must be 5 MB or smaller." No listing is created and no photo is kept.*
- [ ] **PET-27** *New.* On **Edit listing** for a pet with 3 photos, add two more and save. *"Listing and photos updated." The new photos come after the old ones; the main photo is unchanged. The add box says "5 more allowed" before and "3 more allowed" after.*
- [ ] **PET-28** *New.* On **Edit listing**, change the story without saving, then choose **Delete** under a photo. *The photo is deleted at once and the page reloads, without the unsaved story change, as the note under the photos says.*
- [ ] **PET-29** *New.* On **Edit listing**, add `fake.jpg` with JavaScript off and save. *"Your changes were saved, but the new photos were not added. fake.jpg: ..." The other changes are kept.*
- [ ] **PET-30** *New.* Edit a pet with traits. *Its saved traits are already blue with a ✓. Tap one to remove it and another to add it, then save: the pet page shows the new set. Tap every blue pill off and save: the pet page shows no Personality section. The trait formerly called "Lap cat" is **Lap pet**.*
- [ ] **PET-31** *New.* As **Rescuer 1**, open **Browse**. *A **List a pet** box above the pets: "Found a stray, [first name]? Tell their story…", pills **Urgent foster**, **Kitten / cat**, **Puppy / dog** and **Vaccinated**, a **Photo** button and **List a pet**.*
- [ ] **PET-32** *New.* Type a story, tick **Urgent foster**, **Kitten / cat** and **Vaccinated**, and choose **List a pet**. *The List a Pet form opens with the story, Species Cat, Vaccinations **Up to date** and **Also looking for a foster home** ticked. Nothing is listed until you add a photo and save. Signed out, as **Adopter 1** and as Admin, the box is not shown.*
- [ ] **PET-33** *New.* Open the page of the pet from PET-24. *The photos are on a stack of cards: the front one has a blue outline and shadow, and one or two turned cards peek out behind it (light blue and yellow). The counter says "1 / 3". With a single photo there is no stack.*
- [ ] **PET-34** *New.* Use the right arrow, then the left arrow, then click the third thumbnail. *The photo changes each time, the counter follows, the thumbnail on show has a blue outline and the cards behind show a sliver of the next photos. The arrows sit at the middle of the photo's sides and react when you point at them.*
- [ ] **PET-35** *New.* Look at `tall.jpg` in a gallery, and the gallery on a phone-width window. *The whole picture is shown, not cropped or stretched, with a light background beside it. On a phone the stack is smaller, still inside the screen, and the thumbnails are below it.*

#### Ownership

Note the number of one of Rescuer 1's pets in its address, for example `/Pets/Details/5`.

- [ ] **OWN-01** **Rescuer 2**: open `/MyPets/Edit/5`, `/MyPets/Delete/5` and `/ApplicationReviews?petId=5`. *404 each time.*
- [ ] **OWN-02** **Adopter 1**: open `/MyPets`. *Access denied.*
- [ ] **OWN-03** Signed out: open `/MyPets`. *Login page.*
- [ ] **OWN-04** A pet number that does not exist. *404.*

#### Search, filters and pagination

Create at least 13 pets with varied details.

- [ ] **BRW-01** Search by part of a name, a breed and a description. *Only matching pets.*
- [ ] **BRW-02** Filter by species, size, sex and status, one at a time. *Only matching pets.*
- [ ] **BRW-03** Choose a **Region**, then a **Province**, then a **City or municipality**, searching after each. *The lists fill one after another from the region chosen, each starting with "Any ...". Each level narrows the results to pets listed there.*
- [ ] **BRW-04** Filter by minimum age, maximum age, and both. *The limits are included.*
- [ ] **BRW-05** Set a minimum age above the maximum. *"Minimum age cannot be greater than maximum age."*
- [ ] **BRW-06** Combine search with several filters. *Pets match all of them, and the count is right.*
- [ ] **BRW-07** Search for text that matches nothing. *"0 pets found".*
- [ ] **BRW-08** **Clear**. *Every pet is listed again.*
- [ ] **BRW-09** Pagination. *12 pets per page, newest first; Previous and Next work.*
- [ ] **BRW-10** Filter to more than 12 results and choose **Next**. *The filters are kept.*
- [ ] **BRW-11** Open `/Pets?PageNumber=999`. *The last page opens without an error.*
- [ ] **BRW-12** Search in lowercase and uppercase. *The same pets both times.*
- [ ] **BRW-13** Search for `%` and for `_`. *Only pets whose text contains that character.*
- [ ] **BRW-14** Tick **Spayed or neutered**. *Only spayed or neutered pets are listed, and their cards show a "Spayed/neutered" badge.*
- [ ] **BRW-15** Filter by status **Needs foster**. *Only pets looking for a foster home.*
- [ ] **BRW-16** As a member with saved pets, tick **My saved only (&#9829;)** and search. *Only your saved pets that match. The box keeps its tick on the next page. Signed out, the box is not shown.*
- [ ] **BRW-17** Filter by a city with more than 12 pets (or any location), then choose **Next** or reload. *The chosen region, province and city stay selected. **Clear** resets them to "Any ...".*
- [ ] **BRW-18** Turn off JavaScript and type `calabarzon`, `cavite` and `dasmarinas` in the three boxes; then type `CALABARZON`, `Laguna`, `Dasmariñas`. *The first finds pets in City of Dasmariñas. The second says "Choose the region, province and city or municipality from the lists, in that order." and finds nothing.*
- [ ] **BRW-19** If an older listing has a typed location such as "Near the market, Dasmariñas, Cavite" (from before the lists), choose only **Region IV-A (CALABARZON)**. *It is listed, as it is for Cavite and for City of Dasmariñas. A typed "Quezon City" is listed under NCR, never under the province of Quezon; a name that exists in several regions with nothing else to tell them apart, such as "Calamba" alone, is not listed under any region.*
- [ ] **BRW-20** *New.* Open **Browse** on a wide window. *Pets in a grid of cards, three across. Each card has the photo (all the same shape), the name, a status badge, species and breed, age, sex, size and city, up to three trait pills (and "+N more"), "By [name]" with the Verified tag, **View details** and **Adopt**. A heart sits on the photo.*
- [ ] **BRW-21** *New.* Make the window narrower, then phone-width. *Two cards across, then one. The quick filters become a row of buttons you can scroll sideways.*
- [ ] **BRW-22** *New.* Signed out, choose **Adopt** on a card; as **Rescuer 1**, look at your own pet's card and another owner's. *Signed out: the login page, then the application form. Own pet: **Edit** instead of Adopt. Another owner's pet: only **View details**. An adopted pet never shows Adopt.*
- [ ] **BRW-23** *New.* Use the quick filters on the left: **Dogs**, **Cats**, **Urgent fosters**. *Only that group is listed, the heading changes ("Dogs", "Cats", "Urgent fosters") and the chosen filter is highlighted. **All pets** lists everything again.*
- [ ] **BRW-24** *New.* Signed out, look at **Saved** and **Near me**; then as **Adopter 1** with no address, and again after saving a city on your profile. *Signed out: both say to log in and open the login page. With no address: **Near me** says "Add your address to your profile" and opens Edit profile. With an address: it shows your province and lists pets in it. As Admin, neither is shown.*
- [ ] **BRW-25** *New.* In the header search, type `dogs`, then `pusa`, then a city such as `Imus`. *All dogs; all cats; the pets in that city. "N pets found for “…”" appears under the heading.*
- [ ] **BRW-26** *New.* On a very wide window (1400 pixels or more), look at the right of Browse. *A column with **Needs a foster now** (up to 3 pets), **Featured rescuers and shelters** (verified ones with the most open pets) and two **Adoption tips** that change each day. Narrower windows hide it. A removed listing, or a suspended rescuer's pets, never appear there.*
- [ ] **BRW-27** *New.* Choose **Filters** under the heading. *The full filter form opens (age, size, sex, status, location and more). It is already open when a filter from it is in use.*

### 4. Adoption applications and pet status

- [ ] **APP-01** Signed out: choose **Apply to Adopt**. *Login page.*
- [ ] **APP-02** **Rescuer 1** or **Shelter 1**: open another owner's pet. *No Apply button.*
- [ ] **APP-03** Complete VER-04, then have **Admin** approve **Adopter 1**.
- [ ] **APP-04** **Adopter 1**: submit an empty form, then one with the contact number `abc`, then one with postal code `41`. *Refused with messages, including for each address field.*
- [ ] **APP-05** Submit a valid application. *"Your application was submitted." The pet changes from Available to **Pending**.*
- [ ] **APP-06** Apply again for the same pet. *"You already have a pending application for this pet."*
- [ ] **APP-07** **Adopter 2**: apply for the same pet. *Accepted; two applications are pending.*
- [ ] **APP-08** **Adopter 1**: choose **Cancel application**. *Withdrawn; the pet stays **Pending** because of Adopter 2.*
- [ ] **APP-09** Owner: reject **Adopter 2**. *Rejected; the pet returns to **Available**.*
- [ ] **APP-10** **Adopter 1**: apply again, then cancel. *Pending, then **Available**.*
- [ ] **APP-11** Both adopters apply again. Owner: approve **Adopter 1**. *Approved; the pet is **Adopted**; Adopter 2 is **Rejected** automatically.*
- [ ] **APP-12** The adopted pet. *No Apply button; opening the old application form says it was adopted.*
- [ ] **APP-13** Owner's Applications page. *No decision buttons remain, and reasons, living situation, other pets and contact number are shown.*
- [ ] **APP-14** **Adopter 1** and **Adopter 2**: My applications. *Each sees only their own, with the right status.*
- [ ] **APP-15** Open the owner's page for one pending application in two tabs; reject in one, approve in the other. *The second says it is no longer pending.*
- [ ] **APP-16** On the application form, choose a region, then a province, a city or municipality and a barangay, for example CALABARZON > Cavite > City of Dasmariñas > Burol I. *Each list fills after the one above it. Changing the region empties the lists below it.*
- [ ] **APP-17** Choose NCR. *The second list shows First to Fourth District. City of Manila's barangays show their district, such as "Barangay 1 (Tondo I/ii)".*
- [ ] **APP-18** Turn off JavaScript in the browser and open the form again. *Four text boxes instead of lists. Typing `CALABARZON`, `Cavite`, `Dasmarinas`, `Burol I` is accepted; `Laguna` as the province is refused: "do not belong together".*
- [ ] **APP-19** With an empty profile address, apply for a second pet as the same adopter. *The contact number and full address are filled in from the last application, and **Save this address to my profile** is ticked.*
- [ ] **APP-20** As the owner, open the applications. *Each application shows the full address.*
- [ ] **APP-21** Apply with **Save this address to my profile** ticked. *Edit public profile now shows that address, and the contact number if your profile had none.*
- [ ] **APP-22** Change the address on your profile, then open a new application form. *It shows the profile's address and contact number, and the save box is unticked.*
- [ ] **APP-23** Apply with a different address and the box unticked. *The application keeps that address; your profile keeps its own.*

### 4a. Application emails

Codes and these emails appear in the terminal unless Gmail is set up (Part 1, step 3).

- [ ] **EML-01** **Adopter 1** applies for a pet of **Rescuer 1**. *One email to Rescuer 1: "New adoption application for [pet]", with the listing number, the applicant's name, email, contact number, full address, living situation, other pets, reason and a link to review it.*
- [ ] **EML-02** Apply with `<b>bold</b>` in the reason (Gmail set up). *The email shows the text `<b>bold</b>`; nothing is bold.*
- [ ] **EML-03** **Rescuer 1** approves the application. *One email to Adopter 1: "Your application to adopt [pet] was approved", with next steps and a link. Other applicants get no approval email.*
- [ ] **EML-04** The link in either email. *Opens the site at http://localhost:5172. The rescuer's link opens the applications; the adopter's link opens the adoption chat.*
- [ ] **EML-05** **Rescuer 1** rejects an application. *One email to that adopter: "Update on your application for [pet]", saying the rescuer decided not to go ahead, thanking them, with a link to browse pets.*
- [ ] **EML-06** Approve one of several pending applications. *Each other applicant gets "Update on your application for [pet]" saying the pet was adopted by another applicant.*


- [ ] **MOD-01** **Admin > Users**: search by name and email, and use *Suspended only*. *Correct results.*
- [ ] **MOD-02** Suspend without a reason. *Refused.*
- [ ] **MOD-03** With **Rescuer 1** signed in elsewhere, suspend Rescuer 1 with a reason. *Rescuer 1's next click ends the session.*
- [ ] **MOD-04** Log in as the suspended account. *"This account is suspended. Contact an administrator."*
- [ ] **MOD-05** Signed out: look for Rescuer 1's pets, and open one by address. *Missing from the gallery; 404.*
- [ ] **MOD-06** **Admin > Listings**. *The pets show "Hidden (owner suspended)".*
- [ ] **MOD-07** Reinstate Rescuer 1. *Login works, listings return with the same status, and so does the badge.*
- [ ] **MOD-08** Open the Admin's own account in Users. *No Suspend form.*
- [ ] **MOD-09** Open `/Admin/Users`, `/Admin/Listings` and `/Admin/Verifications` as a member. *Access denied.*

#### Listings

- [ ] **MOD-10** **Admin > Listings**: search, and use *Removed only*. *Correct results.*
- [ ] **MOD-11** *Changed.* **Inspect** a listing, change its text, enter a **Reason (audit log)** and choose **Save Changes**. *"Listing updated." The public page changes.*
- [ ] **MOD-12** Save without a reason. *Refused: "Enter a reason."*
- [ ] **MOD-13** Tick **Delete** under one photo and save with a reason. *That photo is gone; if it was the main photo, the next one becomes main. Admins may delete every photo.*
- [ ] **MOD-14** **Remove listing** with a reason. *Hidden from the gallery and 404 for the public. The owner sees "Removed by admin" and the reason.*
- [ ] **MOD-15** Remove a listing that has a pending application. *The owner can reject the application but not approve it.*
- [ ] **MOD-16** **Restore listing** with a reason. *Public again with the same status.*
- [ ] **MOD-17** Inspect a public listing. *The note field is labeled "Moderation note (the owner sees it only while the listing is removed)", with help text below it.*
- [ ] **MOD-18** Save a moderation note on a public listing. *The owner does not see it in My pets.*
- [ ] **MOD-19** Remove that listing with a different reason. *The removal reason replaces the note, and the owner sees it.*
- [ ] **MOD-20** Edit the note while the listing is removed, then restore the listing. *The owner sees the edited note while it is removed; after restoring, the note is empty.*

#### Applications from suspended adopters

Use a new Available pet, with pending applications from Adopter 1 and Adopter 2. Keep the owner signed in.

- [ ] **MOD-21** Suspend **Adopter 2**, then open the owner's Applications page. *Adopter 2's application shows that the account is suspended, with Reject but no Approve button and no badge. Adopter 1's still has both buttons.*
- [ ] **MOD-22** Reinstate Adopter 2, open the owner's page, then suspend Adopter 2 again and choose **Approve** on the page that is still open. *Refused: "This applicant's account is suspended, so the application cannot be approved. You can still reject it." The pet stays Pending and nothing is rejected.*
- [ ] **MOD-23** Reinstate Adopter 2 and refresh the owner's page. *The Approve button is back.*
- [ ] **MOD-24** Suspend Adopter 2 and reject the application. *Rejected; the pet stays Pending because of Adopter 1.*
- [ ] **MOD-25** Reinstate Adopter 2, who applies again. Suspend Adopter 2, then approve **Adopter 1**. *Adopter 1 is approved, Adopter 2 is rejected automatically, and the pet is Adopted. Reinstate Adopter 2.*
- [ ] **MOD-26** **Listings > Inspect** an adopted pet and choose **View the adoption chat (read-only)**. *The chat opens with "Read-only administrator view" and no message box. The other members' unread counts do not change.*
- [ ] **MOD-27** *New.* **Inspect** a listing with several photos on a wide window. *Left column: the pet's name in large type; "Owner: [name] ([email])" with the Verified tag; "Status: … Visibility: …"; the photo gallery; **Remove Listing** with "Reason (also shown to the owner)" and a red button; then **Edit Listing** with the Name. Right column: Species and Breed; Age, Sex and Size; Health summary; Story and details; Location; then traits, health details, **Delete photos**, the moderation note, the audit reason and **Save Changes**.*
- [ ] **MOD-28** *New.* Type a removal reason, then change the Name and choose **Save Changes** without a Reason (audit log). Then clear the Name, type a removal reason and choose **Remove Listing**. *Save is refused with "Enter a reason." and the listing is not removed. Remove works ("Listing removed from public view.") even though the Name box was empty: the two forms never send each other's fields.*

- [ ] **AUD-01** Account (Users > View): *UserSuspended, UserReinstated, ValidIdApproved, ValidIdRejected, ShelterApproved and ShelterRejected entries match what you did.*
- [ ] **AUD-02** Listing (Listings > Inspect): *ListingEdited, ListingRemoved and ListingRestored entries match what you did.*
- [ ] **AUD-03** Refused actions, such as suspending without a reason. *Not logged as actions.*
- [ ] **AUD-04** Open an ID as Admin and look at the terminal (local setup only). *A line says which administrator opened which document.*

### 6. Password reset

- [ ] **PWD-01** Sign in as **Adopter 1** in a second browser and leave it open. In the first, choose **Forgot password?** and enter the email. *A reset code is sent.*
- [ ] **PWD-02** Repeat for an unknown email and an unverified account. *Same message; no code is sent.*
- [ ] **PWD-03** Enter a wrong code. *"The code is invalid or has expired."*
- [ ] **PWD-04** Open `/Password/Reset` in a fresh private window. *Sent back to Forgot password.*
- [ ] **PWD-05** Enter the correct code, then try a weak password and mismatched ones. *Both refused.*
- [ ] **PWD-06** Choose a valid new password. *"Your password was changed. You can now log in."*
- [ ] **PWD-07** Click anything in the second browser. *The old session has ended.*
- [ ] **PWD-08** Log in with the old password, then the new one. *Old: "Invalid email or password." New: works.*
- [ ] **PWD-09** Use the same reset code again. *Refused.*
- [ ] **PWD-10** Lock an account with 5 wrong passwords, then reset its password. *Login works immediately.*
- [ ] **PWD-11** Resend cooldown, 5 wrong attempts, 10-minute expiry and 5 codes per hour. *Same limits as OTP-05 to OTP-09.*
- [ ] **PWD-12** Request a reset for a suspended account. *Same message; no code is sent.*

### 7. Error pages and safeguards

- [ ] **SAF-01** Open `/no-such-page` and `/Pets/Details/999999`. *A "Page not found" page with a link home, not a technical error.*
- [ ] **SAF-02** Signed in as **Adopter 1**, open `/Admin/Users`. *An access denied page.*
- [ ] **SAF-03** On the login page, submit a wrong password 21 times within a minute. *From the 21st attempt: "Too many attempts". After a minute, logging in works again.*
- [ ] **SAF-04** As **Rescuer 1**, open the same listing's **Edit** page in two tabs. Save a change in the first tab, then in the second. *Second tab: "This listing changed after you opened it, so your changes were not saved." The form shows the first tab's values.*
- [ ] **SAF-05** While Adopter 1 applies to a pet, keep its **Edit** page open as the owner, then save. *The same message; the pet's status is unchanged.*
- [ ] **SAF-06** Copy `pet.jpg` to `pet.gif` and use it as a listing photo. *Refused: "The photo must be a .jpg, .jpeg, .png or .webp file."*
- [ ] **SAF-07** As Admin, remove a listing that **Adopter 1** has applied to. *The public gets "Page not found"; the owner still sees it in My pets; Adopter 1 still sees the application in My applications.*

### 8. Public profiles

Use **Rescuer 1** unless a check says otherwise. Click your first name at the top right, choose **My profile**, then **Edit profile**.

- [ ] **PRF-01** Add a photo (`pet.jpg`), a bio, a region, province and city from the lists, and a service area, then save. *"Your profile was saved." The photo appears.*
- [ ] **PRF-02** As **Adopter 1**, open **Edit public profile**. *There is no service area field.*
- [ ] **PRF-03** Enter `http://www.facebook.com/test` as Facebook. *Refused: it must be an https:// address on facebook.com. Nothing is saved.*
- [ ] **PRF-04** Enter `https://www.instagram.com/test` as Facebook, then `javascript:alert(1)` as Website. *Both refused.*
- [ ] **PRF-05** Use `fake.jpg`, then a copy of `pet.jpg` named `pet.gif`, as the photo. *Both refused, with the same messages as PET-03 and SAF-06.*
- [ ] **PRF-06** Tick **Remove my profile photo** and save. *The photo is gone.*
- [ ] **PRF-07** Signed out, open a Rescuer 1 listing and click the name under **Listed by**. *The public profile opens with the name, Verified badge, city, service area, bio and links. The email address is not shown anywhere.*
- [ ] **PRF-08** *Changed.* Add Facebook, Instagram, TikTok and Website links, then open your public profile and click one. *Each shows as a rounded button with its own icon and name. It opens in a new tab. The Edit profile form shows the same icons beside the four link boxes.*
- [ ] **PRF-09** As **Rescuer 1**, open the applications for a pet and click an applicant's name. *The adopter's public profile opens.*
- [ ] **PRF-10** As Admin, suspend **Rescuer 2**, then open their public profile. *"Page not found". Reinstate them afterwards.*
- [ ] **PRF-11** Add a barangay, street, postal code and contact number, save, and open your public profile. *It shows "City of …, Province" only; the barangay, street, postal code and number are not shown.*
- [ ] **PRF-12** Choose Laguna and then a Cavite city with JavaScript off, by typing. *Refused: the places do not belong together. Nothing is saved.*
- [ ] **PRF-13** Enter a street address without a barangay. *Refused: "Choose your barangay before adding a street address or postal code."*
- [ ] **PRF-14** Clear the region and save. *The whole address is removed.*
- [ ] **PRF-15** *New.* Open your public profile. *A card with a light-blue cover and a wavy edge, your photo (or initials) in a yellow ring overlapping it, your name, Verified tag, role and "member since", your city, and **Edit profile** and **Account and verification** buttons. Below: **About** and, for rescuers and shelters, **Pets looking for a home** as Browse cards.*
- [ ] **PRF-16** *New.* As a member with no bio, links or city, open your own profile, then another such member's. *Yours offers **Add profile details**; theirs says "This member has not added profile details yet."*

### 9. Navigation

- [ ] **NAV-01** *Changed.* Sign in as **Adopter 1** (Name `Juan`, Surname `Dela Cruz`). *The top right shows `Juan` with your initials, not the email address. Hovering shows the email.*
- [ ] **NAV-02** *Changed.* Click the first name, then **My profile**. *A menu opens with your name, email and Verified tag, then **My profile**, **Account and verification** and, on narrower windows, **Log out**. **My profile** opens your public page, the same page as clicking your name under a pet's **Listed by**. The **Account and verification** page is titled that way and has a **View my profile** button.*
- [ ] **NAV-03** Open another member's public profile. *No **Edit profile** or **Account and verification** buttons.*
- [ ] **NAV-04** *Changed.* Sign in as **Admin** and open the account menu. *No **My profile** or **Account and verification**; instead **Verifications**, **Users**, **Listings** and **Audit log**. Administrators have no public profile.*
- [ ] **NAV-05** As a member with an adoption chat, look at the menu. *A **Messages** link, with a red count when messages are unread. Administrators have no Messages link.*
- [ ] **NAV-06** Look at the menu signed out, then as **Admin**. *Everyone sees **Home**, **Browse Pets** and **How to adopt**; **Privacy** is in the footer, not the menu. Admin also sees **Dashboard**, and the home page button says **Admin dashboard**.*
- [ ] **NAV-07** *New.* On a phone-width window, choose the menu button at the top left. *A side menu slides in with Home, Browse Pets, How to adopt and your role's pages (My Pets, My Applications or the admin pages), plus **List a pet** for rescuers and **My profile** for members. The search box, heart and message icons stay in the header.*
- [ ] **NAV-08** *New.* As **Rescuer 1** on a wide window. *The header shows **My Pets**, the heart (Saved) and message icons with counts, the account button, your **Verified Rescuer** tag and **Log out**. The account menu also has **List a pet**.*

### 10. Post-adoption chat

Use **Adopter 1** and **Rescuer 1** in two browsers, with a pet of Rescuer 1 that Adopter 1 applied for.

- [ ] **CHT-01** Rescuer 1 approves the application. *Adopter 1's approval email says "Open the chat" and links to it. **Open chat** appears on the approved row in My applications and on the owner's Applications page. Both open the same chat.*
- [ ] **CHT-02** Look at a pending, rejected or withdrawn application, then open the chat's address as **Adopter 2**. *No **Open chat** button; Adopter 2 gets "Page not found".*
- [ ] **CHT-03** Open the chat. *A card at the top shows the pet's photo and name and the other member's name, which opens their profile. The welcome message and a **Safe handover** tip are shown. After closing the tip and reloading, it stays closed.*
- [ ] **CHT-04** Click each of the three quick replies, then type in the box. *Each fills the box; the counter shows up to 1000 characters.*
- [ ] **CHT-05** Press Enter, then type two lines with Shift+Enter and send. *Enter sends; Shift+Enter starts a new line, and the message keeps both lines.*
- [ ] **CHT-06** Send `<b>bold</b> https://example.org and http://example.org`. *The text shows exactly as typed, nothing is bold, only the https:// address is a link, and it opens in a new tab.*
- [ ] **CHT-07** Watch the other browser without reloading. *The message appears within about 5 seconds; the **Messages** count goes up and clears when the chat is opened. The sender then sees **Seen** under their last message.*
- [ ] **CHT-08** Send two messages before the other member reads them, then read and send again. *One "New message about [pet]" email for the first two, without the message text; another after the read.*
- [ ] **CHT-09** Choose a photo, check the preview, remove it, choose it again and send. Then try `fake.jpg` and `big6.jpg`. *The photo appears in the chat; the other two are refused with the usual photo messages.*
- [ ] **CHT-10** Copy the address of a chat photo and open it signed out, then as **Adopter 2**. *Signed out: login page. Adopter 2: "Page not found".*
- [ ] **CHT-11** Send more than 30 messages within a minute. *"You're sending messages too quickly. Wait a moment." Sending works again after a minute.*
- [ ] **CHT-12** Open **Messages**. *Chats are listed newest first, with the pet's photo, the other member, the last message (or "Photo") and an unread count. **Unread** shows only chats with unread messages; search finds a chat by pet or member name.*
- [ ] **CHT-13** As Admin, suspend Rescuer 1; Adopter 1 opens the chat. *"Messaging is paused because the other member's account is suspended." Earlier messages stay; there is no message box. Reinstate Rescuer 1: sending works again.*
- [ ] **CHT-14** Turn off JavaScript and send a message. *The page reloads with the message.*
- [ ] **CHT-15** After updating, open the chat of an adoption approved before this update. *It exists, with only the welcome message.*

### 11. Guides and dashboards

- [ ] **ADM-01** As Admin, open **Dashboard**. *Four cards: Pending verifications, Pending applications, Suspended users and Active listings. Pending verifications opens the verification queue, Suspended users opens Users with Suspended only ticked, Active listings opens Listings; Pending applications is a count only. Buttons below lead to every admin page, including **Audit log**.*
- [ ] **ADM-02** Note the counts; then register a new member and upload an ID, and have **Adopter 1** apply for an open pet. *Pending verifications and Pending applications each go up by 1. After the ID is reviewed and the application decided, they go back down.*
- [ ] **GDE-01** Open **How to adopt**. *Six numbered steps, an **Am I ready to adopt?** checklist with eight statements and why each matters, and care tips for the Philippines including kapon, vaccinations and indoor safety.*
- [ ] **GDE-02** Tick the checklist's boxes one by one. *The message below changes from "Tick each statement..." to "... Take some time to prepare", "Almost there: N to go" and, with all ticked, "You look ready to adopt". Nothing is saved after reloading.*
- [ ] **GDE-03** Open **About** and the footer links. *About shows the mission, what the platform does and where it works. The footer links About, How to adopt, Terms and Privacy.*
- [ ] **DSH-01** As Rescuer 1, open **My pets**. *Cards for Pending applications, Unread messages and Available pets (pets of any species that are Available or Needs foster). Clicking Unread messages opens the unread chats.*
- [ ] **DSH-02** With an application pending or a message unread, open **My pets**, dismiss the yellow **Waiting for you** banner and reload. *The banner names what is waiting and stays closed for this browser session until something new arrives.*

### 12. Saved pets

Use **Adopter 1**, and **Rescuer 1** with at least three cats listed. Some checks need **Admin**.

- [ ] **SAV-01** Signed out, tap the &#9825; on a pet card. *The login page opens; after logging in you are back on the same page.*
- [ ] **SAV-02** As Adopter 1, tap &#9825; on a card in **Browse**. *It turns into a red &#9829; at once, without reloading, and the count on the header's heart icon goes up by 1. Tap again: back to &#9825; and the count goes down.*
- [ ] **SAV-03** Tap a heart four times quickly, then reload. *The heart ends in the same state you left it, and the count matches; only the final choice is saved.*
- [ ] **SAV-04** Open a saved pet's page and the home page. *The heart is already red on both. A screen reader announces "Remove [pet] from saved pets", pressed.*
- [ ] **SAV-05** Turn off JavaScript and tap a heart. *The page reloads with "Saved to your saved pets." and the heart is red.*
- [ ] **SAV-06** Open the header's heart icon (**Saved pets**). *Saved pets, newest first, each with a photo, a status badge, "Saved today", and a summary such as "Spayed/neutered &bull; Vaccinations up to date &bull; Healthy". The page says "N of 50 saved".*
- [ ] **SAV-07** With no city on your profile, look at the top; then add your city on **Edit profile** and reload. *First a note suggests adding your city; afterwards pets in your city show **Same City as You**.*
- [ ] **SAV-08** Tap **Top Choice** on one pet and **Backup** on another, then tap **Top Choice** again. *The pill turns yellow at once; tapping the active pill clears it. Reload: the tags stay.*
- [ ] **SAV-09** Write `<b>call Friday</b>` as a note and **Save note**; then paste 301 characters. *"Note saved." and after reloading the note shows exactly as typed, not bold. 301 characters: the box stops at 300.*
- [ ] **SAV-10** Apply for one saved pet, and have **Rescuer 1** approve another adopter for a second one. *Badges **Application submitted** and **Already adopted**; neither has an **Apply to Adopt** button. Open pets do.*
- [ ] **SAV-11** **Copy Pet Link** and paste it in a new tab. *"Pet link copied."; it opens the pet's page.*
- [ ] **SAV-12** **Remove** a pet with a tag and a note, then press **Undo Remove** within 5 seconds. Remove another and wait. *The first comes back with its tag, note and "Saved ..." time. The second stays removed once the message disappears. The menu count follows both.*
- [ ] **SAV-13** Search for part of a name, a breed, a city and a word from a note. *Only matching pets each time.*
- [ ] **SAV-14** Use the **All / Top Choice / Backup** pills and the **Available only** switch. *Only matching pets; the switch hides Pending and adopted pets.*
- [ ] **SAV-15** Sort by **Recently saved**, **Available first** and **Youngest first**. *The order changes accordingly and the filters stay.*
- [ ] **SAV-16** Tick 2 pets and choose **Compare selected**; then try with 1 and with 4. *2 or 3: a table side by side with age, sex, size, spayed/neutered, vaccination, location (and "same city as you"), your tag and note. 1 or 4: "Choose 2 or 3 pets to compare."*
- [ ] **SAV-17** Tick 2 pets and **Remove selected**, then **Undo Remove**; then **Clear Adopted Pets**. *Both disappear and come back with Undo. Clear removes only adopted pets.*
- [ ] **SAV-18** **Copy Summary Text** and paste it into a chat. *A plain list of your saved pets open for adoption, each with species, age, sex, location and a link.*
- [ ] **SAV-19** **Print or save as PDF** on the saved pets page and on a comparison. *The preview shows only the pets (with notes and links), without the menu, filters or buttons.*
- [ ] **SAV-20** *Changed.* As a member with saved pets, open **Home**. *"Continue reviewing your saved pets" shows up to 8 saved pets in a row and "See all N saved". The newest open pets (up to 10) are in the carousel on the yellow band, with hearts. Without saved pets, the row does not appear.*
- [ ] **SAV-21** As **Rescuer 1**, open **My pets** after **Adopter 1** and **Rescuer 2** saved some of your pets (include a dog). *A card with "Total saves across your pets" and "Most saved pet", counting every species; each saved pet shows "Saved by N people", counting both savers. The pet's own page shows "Saved by N people" to everyone. Suspend Rescuer 2: the counts drop by one.*
- [ ] **SAV-22** Open Rescuer 1's public profile signed out. *"Members saved this member's pets N times" and **Pets looking for a home** with hearts.*
- [ ] **SAV-23** As Rescuer 1, open your own pet's page; as Admin, open any pet. *No heart on your own pet; administrators see no hearts and no heart icon in the header.*
- [ ] **SAV-24** As Admin, remove a listing Adopter 1 saved, then restore it. *While removed, it disappears from Adopter 1's saved pets and count; restored, it comes back with its note.*
- [ ] **SAV-25** Save 50 pets, then try a 51st (use a test database). *"You can save up to 50 pets. Remove some to save more." The heart turns back.*
- [ ] **SAV-26** Remove every saved pet and reload **&#9829; Saved**. *"You haven't saved any pets yet." with an **Explore All Pets** button that opens **Browse** with no filters.*

### 13. Removed: Happy Tails

- [ ] **RMV-01** Look at the menu, footer, How to adopt, About, **My applications** (approved row) and an adoption chat. *No Happy Tails anywhere: no menu or footer link, no **Share a Happy Tail** or **Edit Happy Tail** button, no "Read Happy Tails" button.*
- [ ] **RMV-02** Open `http://localhost:5172/HappyTails` and `/HappyTails/Share/1`; as Admin, `/Admin/HappyTails`. *"Page not found" each time. The admin menu has no **Stories** link.*
- [ ] **RMV-03** Approve an application and read the approval email. *Next steps and **Open the chat**, but no "share a Happy Tail" reminder.*

### 14. Audit log, history and demo data

- [ ] **ALG-01** As Admin, open **Audit log** from the menu. *Every moderation action (suspensions, ID and shelter reviews, listing edits, removals and restores), newest first, with time, administrator, action, member, listing and reason. 25 a page, with Previous and Next. There is no way to edit or delete an entry.*
- [ ] **ALG-02** Choose an action, such as **ListingRemoved**, and **Filter**; then go to the next page if there is one. *Only that action is listed, the dropdown keeps it, and paging keeps the filter. **Clear** shows everything again.*
- [ ] **ALG-03** Search for part of a reason, a member's email, an administrator's email and a pet's name, including a removed listing. *Each finds the matching entries. A removed listing is still shown by name. A reason containing `<b>bold</b>` shows as plain text.*
- [ ] **ALG-04** Open `http://localhost:5172/Admin/AuditLogs` as **Adopter 1**. *Access denied.*
- [ ] **HIS-01** With an approved adoption between **Adopter 1** and **Rescuer 1**, remove the listing as **Admin**. *The listing disappears from Browse, but Adopter 1 still sees the application and **Open chat** in **My applications**, the chat still opens for both, it stays in **Messages**, and Rescuer 1 can still open the pet's **Applications** page.*
- [ ] **HIS-02** Restore it, then as **Rescuer 1** choose **Delete** on a listing with an application (it is archived instead). *The same: applications and the chat stay reachable for both members, while the public cannot see the listing.*
- [ ] **DEV-01** **Throw-away database only.** Point the app at a new database (or delete yours), keep **AdminSeed** set, and start with `--launch-profile http`. *Three demo accounts appear, all verified: `adopter@test.local` (Adopter), `rescuer@test.local` (Rescuer) and `shelter@test.local` (Shelter "Pasig Paws Rescue Shelter"), each with the password `DevPass123!`. Browse shows five Puspin cats with coloured placeholder photos: three in City of Dasmariñas, Cavite (Available, Needs foster, and Pending with an application from the demo adopter) and two in Quezon City (Available). No emails are sent.*
- [ ] **DEV-02** Stop and start the app again; then start it on your normal database. *Nothing is added a second time. A database that already has any account besides the administrator gets no demo data.*
- [ ] **DEV-03** Start a new, empty database with `--launch-profile qa`. *No demo accounts or listings: demo data is for the `http` (Development) profile only.*

### 15. Look and layout

- [ ] **UI-01** *New.* Open any page. *Blue header with the paw logo and "FurEver" in yellow (also on phones), yellow menu links (the current page underlined), cream page, the IBM Plex Sans font, light-blue rounded form boxes, and a wavy yellow footer with About, How to adopt, Terms and Privacy. Text is easy to read everywhere. The browser tab reads "[page] - FurEver", and the footer "© 2026 FurEver".*
- [ ] **UI-02** *New.* Open **Home** signed out. *A light-blue banner "Give a stray pet a home" with up to three of the newest pets' photos, **Browse pets** and **Create an account**; **How it works** with three numbered cards (blue outline and shadow); **Browse Pets** with a big rounded search box and a species list; then the newest pets on a yellow band with wavy edges. The arrows and dots move the carousel; **See every pet looking for a home** opens Browse.*
- [ ] **UI-03** *New.* Delete a pet's photo file from `Storage:Root` (a test listing only) and open Home, Browse and the pet's page. *A light-blue box with a paw appears instead of a broken image.*
- [ ] **UI-04** *New.* Press **Tab** through the header, a Browse card, the gallery and the listing form. *Every link, button and box shows a clear outline when it has focus, in the order you see them.*

### Reporting a problem

Open an issue with the test ID, profile (`http` or `qa`), operating system, browser, output of `git rev-parse --short HEAD`, steps, expected result, actual result and a screenshot. Remove codes, passwords, keys and personal details first.

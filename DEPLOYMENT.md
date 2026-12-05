# Deploying to Railway with Resend and Cloudflare

The app runs on [Railway](https://railway.com) from the repository's `Dockerfile`, sends email through [Resend](https://resend.com)'s HTTPS API, and is served at a custom domain whose DNS is on [Cloudflare](https://cloudflare.com). Replace `example.com` with your domain throughout.

| File | Purpose |
|---|---|
| `Dockerfile` | Builds and runs the app (.NET 10, Production, storage at `/data`) |
| `docker-entrypoint.sh` | Listens on Railway's `PORT`, takes ownership of the volume, runs the app as a non-root user |
| `railway.json` | Tells Railway to use the Dockerfile, check `/healthz` and restart on failure |
| `.dockerignore` | Keeps tests, docs, uploads and secrets out of the image |

## Why Resend and not SMTP

Railway blocks outbound SMTP ports (25, 465 and 587) on most plans, so the Gmail SMTP setup used for local QA cannot work there. In Production the app sends only through Resend's API over HTTPS (port 443), and **refuses to start without `RESEND_API_KEY` and `Resend__FromAddress`**. It does not fall back to SMTP, or to writing messages to the log, where sign-in codes would leak.

| Environment | Email goes through |
|---|---|
| Any, with `RESEND_API_KEY` and `Resend__FromAddress` set | Resend |
| Production without them | Nothing: startup stops with a message naming the variables |
| Development / Staging (local QA) without them | SMTP if fully configured, otherwise the codes are printed in the terminal |

## Environment variables

Set these on the web service in Railway (**Variables** tab). A double underscore `__` stands for `:` in setting names. Never put any of them in `appsettings.json`, which holds only empty placeholders.

| Variable | Required | Value |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Yes | SQL Server connection string, see [SQL Server](#sql-server-on-railway) |
| `RESEND_API_KEY` | Yes | A Resend API key with **Sending access** (starts with `re_`) |
| `Resend__FromAddress` | Yes | An address on your verified domain, e.g. `no-reply@example.com` |
| `Resend__FromName` | No | Sender name; default `Stray Pets Adoption Platform` |
| `Storage__EncryptionKey` | Yes | Base64 of 32 random bytes: `openssl rand -base64 32` (Git Bash has `openssl`). Save it in a password manager |
| `Site__BaseUrl` | Yes | `https://example.com`, used for links in emails |
| `AdminSeed__Email`, `AdminSeed__Password` | First deploy | Creates the administrator. Remove the password afterwards; the account keeps it |
| `ReverseProxy__ForwardLimit` | With Cloudflare proxy | `2`, so rate limits see the visitor's address rather than Cloudflare's |
| `ASPNETCORE_ENVIRONMENT` | Set by the Dockerfile | `Production` |
| `Storage__Root` | Set by the Dockerfile | `/data`, where the volume is mounted |
| `ReverseProxy__TrustAllProxies` | Set by the Dockerfile | `true`: only Railway's proxy can reach the container |
| `PORT` | Set by Railway | The entrypoint passes it to the app |
| `Database__MigrateOnStartup` | No | Default `true` |
| `Database__StartupRetrySeconds` | No | Default `60`: how long startup waits for SQL Server |

`AllowedHosts` can stay `*`. If you restrict it, include `healthcheck.railway.app`, the host name Railway's healthcheck uses.

The app checks its settings when it starts. A missing connection string, encryption key or Resend setting stops the deployment with a message naming the variable, instead of failing later on a visitor's request.

## SQL Server on Railway

Railway has no managed SQL Server, and the app uses EF Core's SQL Server provider, so choose one of these.

### Option A: SQL Server container in the same project

1. **New > Docker Image**: `mcr.microsoft.com/mssql/server:2022-latest`. Name the service `mssql`.
2. Variables on `mssql`:
   - `ACCEPT_EULA=Y`
   - `MSSQL_PID=Express` (free; or your licensed edition)
   - `MSSQL_SA_PASSWORD`: a strong password (at least 8 characters with upper case, lower case, digits and symbols)
   - `RAILWAY_RUN_UID=0`, so SQL Server can write to the volume Railway mounts as root
3. Attach a **volume** at `/var/opt/mssql`. Without it, the database is lost on every redeploy.
4. SQL Server needs at least 2 GB of memory. Check your plan's limits.
5. On the web service, reference it over the private network:

   ```text
   ConnectionStrings__DefaultConnection=Server=${{mssql.RAILWAY_PRIVATE_DOMAIN}},1433;Database=StrayPetsAdoptionDb;User Id=sa;Password=${{mssql.MSSQL_SA_PASSWORD}};Encrypt=True;TrustServerCertificate=True;
   ```

   `TrustServerCertificate=True` accepts the container's self-signed certificate. That is acceptable only because traffic stays on Railway's private network. Do not add a public TCP proxy to `mssql` unless you need SSMS access; if you do, remove it again afterwards.

The app creates `StrayPetsAdoptionDb` and its tables on first start. For less privilege than `sa`, create a login with `db_owner` on that database only, as described in Microsoft's documentation, and use it in the connection string.

If the app logs that it cannot reach `mssql.railway.internal`, check that both services are in the same project and environment. As a fallback, connect through the service's TCP proxy (`${{mssql.RAILWAY_TCP_PROXY_DOMAIN}},${{mssql.RAILWAY_TCP_PROXY_PORT}}`).

### Option B: An external managed SQL Server

Use Azure SQL Database, Amazon RDS for SQL Server or another provider. Set the provider's connection string with `Encrypt=True` and **without** `TrustServerCertificate`. Railway's outbound addresses are not fixed on every plan, so the provider's firewall must allow them. Use static outbound IPs if your plan has them; otherwise allow all addresses and rely on a strong password.

### Migrations

On every start the app applies pending EF Core migrations and logs `Database is up to date.` when there are none, so redeploys and restarts are safe. If SQL Server is still starting (common right after both services deploy), the app retries every 5 seconds for `Database__StartupRetrySeconds` (60 by default) before giving up. Railway then restarts it (`restartPolicyType: ON_FAILURE`), and the healthcheck keeps the previous deployment serving until the new one answers.

Seeding is also safe to repeat. Roles are created only if missing, and the administrator only if the account does not exist; an existing password is never changed. Demo data is never added in Production.

To review migrations before they run, set `Database__MigrateOnStartup=false` and apply an idempotent script yourself, for example through a temporary TCP proxy:

```text
dotnet tool restore
dotnet ef migrations script --idempotent --project src/StrayPetsAdoption.Web -o migrate.sql
sqlcmd -S <proxy-host>,<proxy-port> -U sa -C -d StrayPetsAdoptionDb -i migrate.sql
```

## Uploaded files: attach a volume

A Railway container's filesystem is **ephemeral**: it is replaced on every deploy and restart. Nothing users upload is kept in the image or in `wwwroot/uploads/pets` (an old location the app migrates away from on startup). Everything is written under `Storage__Root` (`/data`):

| Folder | Contents |
|---|---|
| `uploads/pets`, other `uploads/` folders | Listing and profile photos, served publicly at `/uploads/...` |
| `ChatPhotos` | Adoption chat photos, served only to the chat's members and administrators |
| `VerificationDocs` | IDs and shelter certificates, AES-256-GCM encrypted |
| `DataProtectionKeys` | Keys behind login cookies and form tokens |

On the web service, attach a **volume mounted at `/data`**. Without one, the entrypoint prints a warning, and every deploy deletes all photos and documents and signs everyone out.

- **One replica only.** A Railway volume attaches to a single instance, so keep the web service at one replica. Redeploys have a few seconds of downtime while the volume moves to the new deployment.
- **Back up both volumes together**, the web service's `/data` and SQL Server's `/var/opt/mssql`, using Railway's volume backups where your plan has them, or periodic exports. The database stores photo addresses, so restoring only one of them leaves broken images or orphaned files.
- **Keep `Storage__EncryptionKey` outside Railway as well.** Without it the documents can never be decrypted. With a different key, the app refuses to start rather than mixing keys.

## Deploy

1. In Railway: **New Project > Deploy from GitHub repo** and pick this repository. Under **Settings**, choose the branch to deploy (normally `main`). Railway reads `railway.json` and builds the `Dockerfile`.
2. Add SQL Server (Option A or B above).
3. Attach the `/data` volume to the web service.
4. Set the variables from the table above, then deploy.
5. Watch **Deployments > Logs** for `Applying N database migrations`, `Administrator account created.` and `Now listening on: http://[::]:<port>`. Railway marks the deployment healthy once `/healthz` answers.
6. Open the generated `*.up.railway.app` address and log in as the administrator. Then remove `AdminSeed__Password`.

## Resend: verify the sending domain

1. In Resend, go to **Domains > Add domain**. Using a subdomain such as `send.example.com`, or the root domain with Resend's default `send` records, keeps these records separate from any mailbox provider's records.
2. Resend lists the DNS records to create. Copy their exact names and values from the dashboard. They look like this:

   | Type | Name | Value | Purpose |
   |---|---|---|---|
   | `TXT` | `resend._domainkey` | `p=MIGfMA0GCS...` (long key) | DKIM signature |
   | `MX` | `send` | `feedback-smtp.<region>.amazonses.com`, priority `10` | Bounce and complaint handling |
   | `TXT` | `send` | `v=spf1 include:amazonses.com ~all` | SPF |
   | `TXT` | `_dmarc` (recommended) | `v=DMARC1; p=none;` | DMARC policy |

3. Add each one in Cloudflare (**DNS > Records**) with **Proxy status: DNS only (grey cloud)**. TXT and MX records cannot be proxied, and email records must never point at Cloudflare's proxy.
4. Back in Resend, choose **Verify**. Then create an API key with **Sending access**, restricted to this domain, and set it as `RESEND_API_KEY` on Railway.
5. Set `Resend__FromAddress` to an address on that verified domain. Resend refuses other senders with a 403, which the app logs.

## Cloudflare: custom domain

1. In Railway, on the web service: **Settings > Networking > Custom Domain**, enter `example.com` (and again for `www.example.com` if wanted). Railway shows a **CNAME target** (`<something>.up.railway.app`) and a **TXT verification record** (`_railway-verify...`).
2. In Cloudflare **DNS > Records**:

   | Type | Name | Target / value | Proxy status |
   |---|---|---|---|
   | `CNAME` | `@` (or `www`) | the Railway CNAME target | **Proxied (orange cloud)** |
   | `TXT` | as Railway shows (`_railway-verify...`) | as Railway shows | DNS only (TXT is never proxied) |

   Cloudflare flattens a CNAME at the root (`@`) automatically.
3. **SSL/TLS > Overview**: set the encryption mode to **Full (strict)** once Railway shows the domain's certificate as issued; use **Full** until then. **Never use Flexible.** It sends traffic to Railway over plain HTTP, which causes redirect loops, and the app's Secure-only cookies would not be honoured.
4. **SSL/TLS > Edge Certificates**: turn on **Always Use HTTPS**.
5. Keep Cloudflare's default caching. Do **not** add a "Cache Everything" rule: pages show signed-in members' own data. Turn **Rocket Loader** off, because it rewrites the page scripts.
6. Set `Site__BaseUrl=https://example.com` and `ReverseProxy__ForwardLimit=2` on Railway, and redeploy.

Cloudflare's free plan accepts uploads up to 100 MB, above the app's 45 MB limit for a listing with 8 photos.

## Check the deployment

- [ ] `https://example.com` loads with a valid certificate; `http://` redirects to HTTPS
- [ ] Register a test account: the code arrives, and Resend's **Emails** page shows it delivered
- [ ] Reset a password: the reset code arrives
- [ ] Log in as the administrator and open the Admin dashboard
- [ ] Create a listing with photos, then **redeploy**: the photos are still there and you are still logged in
- [ ] The deploy logs show `Database is up to date.` on the second start
- [ ] `https://example.com/healthz` answers `Healthy`

## Troubleshooting

| Log message or symptom | Fix |
|---|---|
| `Email is not configured. In Production set RESEND_API_KEY and Resend__FromAddress` | Set both variables on the web service |
| `RESEND_API_KEY is set but Resend:FromAddress is not` | Set `Resend__FromAddress` |
| `Resend refused an email with 403` | The sender's domain is not verified in Resend, or the key is restricted to another domain |
| `Resend refused an email with 401` | The API key is wrong or was revoked |
| `Resend refused an email with 429` | Resend's rate or daily limit was reached |
| `Connection string 'DefaultConnection' is not configured` | Set `ConnectionStrings__DefaultConnection` |
| `Database not reachable yet (attempt N)` repeated, then a crash | Check the `mssql` service is running, its password, and the private domain in the connection string |
| `Storage:EncryptionKey is missing or invalid` | Set it to the output of `openssl rand -base64 32` |
| `Storage:EncryptionKey does not match ...` | Restore the original key |
| `WARNING: no volume is mounted at /data` | Attach a volume at `/data` to the web service |
| Too many redirects | Cloudflare SSL/TLS mode is Flexible; set it to Full (strict) |
| Healthcheck fails while the app is running | `AllowedHosts` is restricted without `healthcheck.railway.app` |
| Everyone shares one login rate limit | Set `ReverseProxy__ForwardLimit=2` when the domain is proxied by Cloudflare |

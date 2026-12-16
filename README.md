# WealthFlow

WealthFlow is a demonstration banking portal. Use synthetic customer profiles, tickets, and KYC files.

See the [project guide](PROJECT_GUIDE.md) for the architecture, configuration, debugging and isolated integration test instructions.

## Run the reviewer demo

Install Docker with Compose, the .NET 10 SDK, and Node.js 22.12 or newer. Docker supplies PostgreSQL 18. The API and frontend run on the host.

Configure [email, Turnstile and OTP verification](PROJECT_GUIDE.md#configuration-and-secrets) before starting the API. From the repository root in PowerShell, start the existing local demonstration database. Compose publishes PostgreSQL on loopback. Its bundled credentials are for synthetic local testing only. Keep existing volumes intact. If an initialized volume uses different credentials, use those original credentials for the API.

```powershell
docker compose up -d --wait postgres
$dbUser = docker compose exec -T postgres printenv POSTGRES_USER
$dbPassword = docker compose exec -T postgres printenv POSTGRES_PASSWORD
$dbPort = (docker compose port postgres 5432).Split(':')[-1]
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=$dbPort;Database=wealthflow;Username=$dbUser;Password=$dbPassword"
$env:JWT_SECRET = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
$env:ADMIN_PASSWORD = Read-Host 'Choose or re-enter a demo admin password' -MaskInput
$env:SUPPORT_AGENT_PASSWORD = Read-Host 'Choose or re-enter a demo support password' -MaskInput
dotnet run --project backend/WealthFlow.API --launch-profile http
```

The staff passwords need at least eight characters, with uppercase and lowercase letters, a digit, and a symbol. The API applies the EF migrations and seeds the four demo products at startup. Check [API health](http://localhost:5250/health).

In a second terminal from the repository root, run:

```powershell
cd frontend
npm ci
npm run dev
```

Open [WealthFlow](http://localhost:5173). Vite forwards browser requests under `/api` to the API at port 5250. Run `npm run build` and `npm run preview` to exercise the production frontend bundle locally.

## Review the assessment workflows

### Scalar and Postman

With the API running in Development, open [Scalar](http://localhost:5250/scalar/v1) for interactive requests or use the [OpenAPI document](http://localhost:5250/openapi/v1.json) for tooling. Sign in through `/api/auth/login` with the intended role and use the returned access token for protected operations.

Import the OpenAPI URL into Postman to generate requests. The previous JSON address still works in Development. Scalar is the only documentation UI. For registration and login, supply a fresh Turnstile token. Enter OTPs from your test inbox. For automated checks, use the [integration test instructions](PROJECT_GUIDE.md#verification).

### Manual browser review

1. Register a customer account, confirm the email code, sign in with Turnstile, and save a synthetic profile.
2. Open **Products**, create an application, upload a synthetic PDF, and use the email code to submit the application. After submission, customers can view the status and history.
3. Select **Admin** at sign-in and use `admin@wealthflow.example` with the chosen admin password. Open the application, start review, verify the document, and approve or reject the application.
4. Sign back in as the customer and check the application history and dashboard notifications.
5. Open a support ticket. Select **Support agent** at sign-in and use `supportagent@wealthflow.example` to open the ticket in the queue. **Generate ticket analysis** produces all four suggestions together. Successful Gemini analyses are saved to the ticket. Without a key, the assistant shows labeled local guidance. Use the ticket thread to send replies.

Run `docker compose down` to stop PostgreSQL while retaining the database volume.

## AI and cloud scope

Set the Gemini key for the API through .NET user secrets in development:

```powershell
@{ 'Gemini:ApiKey' = (Read-Host 'Google AI Studio API key' -MaskInput) } |
    ConvertTo-Json -Compress | dotnet user-secrets set --project backend/WealthFlow.API
```

Restart the API after configuring the key. A deployment can inject `GEMINI_API_KEY` directly into the API process. Docker Compose's `.env` does not configure a separately launched API. The API tries `gemini-3.1-flash-lite` first and `gemini-3.5-flash-lite` once if the first model times out, is unavailable, or returns incomplete analysis. Override these with `GEMINI_MODEL` and `GEMINI_BACKUP_MODEL` or `Gemini:Model` and `Gemini:BackupModel`. Set `Gemini:BackupModel` to an empty string to disable the second attempt. Each model has a 20-second timeout. Authentication and quota errors go directly to local guidance.

Open a ticket as support staff to see up to three actions. **Generate ticket analysis** asks Gemini for a summary, sentiment, a draft reply and the customer's intent in one request. C# selects actions using the ticket owner's banking records and synthetic policies. A provider failure leaves local guidance available. The agent reviews each recommendation. See the [rules and reviewer walkthrough](docs/architecture.md#rule-based-ticket-advice).

## Single-host HTTPS demo

`compose.aws.yaml` is independent of the development stack. It runs Caddy with the React bundle, the .NET API and PostgreSQL 18. Only Caddy publishes ports. Use synthetic data and a separate test inbox. Never point this stack at development volumes. Run all commands from the repository root.

### Private settings

Copy `.env.aws.example` to a private file. Fill it locally on each host. Keep secrets out of Git, images, build arguments and terminal output. Use a clean shell because existing environment variables override the file. Use single quotes around values containing dollar signs or spaces. Use `config --quiet` since plain `config` reveals credentials.

- Generate four independent random 32-byte values encoded as hex for the two database passwords, JWT signing and OTP hashing. Set two distinct strong staff passwords. Database credentials and staff passwords initialize fresh storage only. Changing the file alone will not rotate them.
- Use the same staff login addresses as in the local walkthrough. Their initial passwords come from `ADMIN_PASSWORD` and `SUPPORT_AGENT_PASSWORD`. The `.example` addresses are demo login identifiers.
- Set the SMTP host, port (587 STARTTLS or 465 TLS), account credentials and a verified sender. The welcome link uses the HTTPS hostname. Use a separate Turnstile widget for local testing. Production rejects dummy secrets and checks the hostname and actions (`register` and `login`). Only the public site key is compiled into React. Rebuild after changing it.
- Leave `GEMINI_API_KEY` empty for local guidance without provider calls. For an offline smoke check, use a nonworking public widget placeholder, random private values, `smtp.invalid` and addresses under `example.invalid`. Skip registration, login and external integrations until you configure genuine demo credentials.
- Check the host routes and Docker networks for conflicts with `172.30.245.0/28` and `172.30.245.16/28`. If necessary change both subnet definitions, the web allocation range and both copies of Caddy's private IP together. Use one copy of this topology per host at a time.

### Local verification (PowerShell)

Use `.env.aws.local` with `SITE_HOST=localhost` and `BIND_IP=127.0.0.1`. Keep ports 80 and 443 free. Caddy issues a local certificate. The following check trusts its public CA only for this request.

```powershell
$demo = @('compose', '-p', 'wealthflow-verify', '--env-file', '.env.aws.local', '-f', 'compose.aws.yaml')
docker @demo config --quiet
docker @demo up -d --build --wait
docker @demo ps
$ca = Join-Path $env:TEMP 'wealthflow-demo-ca.crt'
docker @demo cp frontend:/data/caddy/pki/authorities/local/root.crt $ca
curl.exe -4 --ssl-revoke-best-effort --cacert $ca --retry 10 --retry-all-errors --fail https://localhost/health
```

Expect healthy JSON after migration, HTML on a refreshed SPA route, 401 for anonymous `/api/products`, and 404 for an unknown API route. With configured providers, repeat the manual workflows above, then verify masked profile fields and KYC downloads after recreating containers. Stop with `docker @demo down` to keep volumes. Never use `down -v` on data you need.

### Ubuntu EC2 (Bash)

Use an Ubuntu host with Docker Engine, Compose v2 or newer, encrypted storage and a direct DNS record (a free DuckDNS subdomain works). Update DNS if the public address changes. Allow inbound TCP 80 and 443, restrict SSH to your IP and keep 5432 and 8080 private. Allow outbound HTTPS and SMTP. Transfer tracked sources only. Create `.env.aws` privately with mode 600, set `SITE_HOST` to the bare hostname and `BIND_IP=0.0.0.0`. Register that hostname with Turnstile. Keep `deploy/init-demo.sql` readable by the PostgreSQL container.

```bash
project=wealthflow-demo
demo_compose() { docker compose -p "$project" --env-file .env.aws -f compose.aws.yaml "$@"; }
demo_compose config --quiet
demo_compose build --pull backend
demo_compose build --pull frontend
demo_compose up -d --wait
demo_compose ps
```

Check `https://<hostname>/health` after DNS, certificate issuance and database initialization complete. Verify the reviewer workflows before sharing the URL. The application runs all migrations as the owner of `wealthflow_demo`. PostgreSQL 18 mounts its parent directory at `/var/lib/postgresql`. Keep the runtime patch in the backend Dockerfile current.

### Backup and recovery (Ubuntu)

Use the Bash function above. Run in a dedicated shell with an encrypted backup location outside the checkout. Stop writes before capturing a matched database, KYC and Data Protection backup. Keep the deployment settings separately in a password manager. Protect the key archive like a secret and copy the backup set to encrypted storage off the instance.

```bash
set -eu
umask 077
backup=$(mktemp -d "$HOME/wealthflow-backup.XXXXXXXX")
demo_compose stop frontend backend
demo_compose exec -T postgres pg_dump -U wealthflow_app -d wealthflow_demo -Fc --no-owner --no-privileges > "$backup/demo.dump"
demo_compose run --rm -T --no-deps --entrypoint tar backend -C /var/lib/wealthflow -czf - kyc/files keys/ring > "$backup/files.tar.gz"
(cd "$backup" && sha256sum demo.dump files.tar.gz > SHA256SUMS)
demo_compose up -d --wait
```

For recovery use a fresh host or an unused project with fresh volumes and the same code and private settings. Release the old stack's network first with `demo_compose down` if restoring on the same host. Keep its volumes. Set `backup` to the directory containing the matched set. Restore before starting the API. Caddy can issue fresh certificates on a new host.

```bash
set -eu
project=wealthflow-recovery
(cd "$backup" && sha256sum -c SHA256SUMS)
demo_compose build
demo_compose up -d --wait postgres
demo_compose exec -T postgres pg_restore -U wealthflow_app -d wealthflow_demo --exit-on-error --single-transaction --no-owner --no-privileges < "$backup/demo.dump"
demo_compose run --rm -T --no-deps --entrypoint tar backend -C /var/lib/wealthflow -xzf - < "$backup/files.tar.gz"
demo_compose up -d --wait
```

If a step fails, preserve the original volumes and backup. Investigate before retrying into another fresh project. Verify health, account access, masked profile fields, document downloads and ticket history. Keep using the recovered project name for subsequent operations.

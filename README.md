# WealthFlow

WealthFlow is a demonstration banking portal. Use synthetic customer profiles, tickets, and KYC files.

## Run the reviewer demo

Install Docker with Compose, the .NET 10 SDK, and Node.js 22.12 or newer. Docker supplies PostgreSQL 18. The API and frontend run on the host.

From the repository root in PowerShell, create a PostgreSQL password for the first run. Keep the existing `.env` and password on later runs so they continue to match the initialized database volume.

```powershell
if (-not (Test-Path .env)) {
    "POSTGRES_PASSWORD=$([Guid]::NewGuid().ToString('N'))" | Set-Content .env
}
docker compose up -d --wait postgres
```

Port 5432 is the default. If that port is already in use, add `POSTGRES_PORT=55432` to `.env` and use the same port in the API connection string below.

In the same terminal, run the API. Staff passwords are used the first time each account is created. Keep them for the demo or reuse passwords from the previous run.

```powershell
$dbPassword = (Get-Content .env | Where-Object { $_ -like 'POSTGRES_PASSWORD=*' }) -replace '^POSTGRES_PASSWORD=', ''
$dbPort = (Get-Content .env | Where-Object { $_ -like 'POSTGRES_PORT=*' }) -replace '^POSTGRES_PORT=', ''
if (-not $dbPort) { $dbPort = 5432 }
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=$dbPort;Database=wealthflow;Username=wealthflow;Password=$dbPassword"
$env:JWT_SECRET = [Guid]::NewGuid().ToString('N') + [Guid]::NewGuid().ToString('N')
$env:ADMIN_PASSWORD = Read-Host 'Choose or re-enter a demo admin password' -MaskInput
$env:SUPPORT_AGENT_PASSWORD = Read-Host 'Choose or re-enter a demo support password' -MaskInput
dotnet run --project backend/WealthFlow.API --launch-profile http
```

The staff passwords need at least eight characters, with uppercase and lowercase letters, a digit, and a symbol. The API applies the EF migrations and seeds the four demo products at startup. Configure [Brevo, Turnstile, and the OTP secret](docs/email-verification.md) before reviewing registration or application submission. Check [API health](http://localhost:5250/health).

In a second terminal from the repository root, run:

```powershell
cd frontend
npm ci
npm run dev
```

Open [WealthFlow](http://localhost:5173). Vite forwards browser requests under `/api` to the API at port 5250. Run `npm run build` and `npm run preview` to exercise the production frontend bundle locally.

## Review the assessment workflows

### API reference and Postman automation

With the API running in Development, open [Scalar](http://localhost:5250/scalar/v1) for interactive requests or use the [OpenAPI document](http://localhost:5250/swagger/v1/swagger.json) for tooling. Sign in through `/api/auth/login` with the intended role and use the returned access token for protected operations.

Import the [WealthFlow Verification collection](tests/postman/WealthFlow%20Verification.postman_collection.json) for manual API review. Run requests individually so you can supply a fresh Turnstile token for registration and login and enter the codes delivered to your test inbox. Use a disposable demo database. The [verification setup and integration tests](docs/email-verification.md) cover service configuration and automated verification with mocked providers.
### Manual browser review

1. Register a customer account, confirm the email code, sign in with Turnstile, and save a synthetic profile.
2. Open **Products**, create an application, upload a synthetic PDF, and use the email code to submit the application. After submission, customers can view the status and history.
3. Select **Admin** at sign-in and use `admin@wealthflow.local` with the chosen admin password. Open the application, start review, verify the document, and approve or reject the application.
4. Sign back in as the customer and check the application history and dashboard notifications.
5. Open a support ticket. Select **Support agent** at sign-in and use `support@wealthflow.local` to open the ticket in the queue. **Generate ticket analysis** produces all four suggestions together. Successful Gemini analyses are saved to the ticket. Without a key, the assistant shows labeled local guidance. Use the ticket thread to send replies.

Run `docker compose down` to stop PostgreSQL while retaining the database volume.

## AI and cloud scope

Set the Gemini key for the API through .NET user secrets in development:

```powershell
@{ 'Gemini:ApiKey' = (Read-Host 'Google AI Studio API key' -MaskInput) } |
    ConvertTo-Json -Compress | dotnet user-secrets set --project backend/WealthFlow.API
```

Restart the API after configuring the key. A deployment can inject `GEMINI_API_KEY` directly into the API process. Docker Compose's `.env` does not configure a separately launched API. The API tries `gemini-3.1-flash-lite` first and `gemini-3.5-flash-lite` once if the first model times out, is unavailable, or returns incomplete analysis. Override these with `GEMINI_MODEL` and `GEMINI_BACKUP_MODEL` or `Gemini:Model` and `Gemini:BackupModel`. Set `Gemini:BackupModel` to an empty string to disable the second attempt. Each model has a 20-second timeout. Authentication and quota errors go directly to local guidance.

The assistant uses synthetic support policies and the ticket conversation. Keep all submissions synthetic. When Gemini is unavailable, the ticket page labels a temporary local excerpt, keyword estimate, reply template and category policy. Reopening the ticket restores the last successful Gemini analysis. Staff must review drafts before sending them.

Docker Compose covers local reviewer setup. The assessment's AWS/Azure deployment requirement is a separate cloud deliverable.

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

Open a ticket as support staff to see up to three actions. **Generate ticket analysis** asks Gemini for a summary, sentiment, a draft reply and the customer's intent in one request. C# selects actions using the ticket owner's banking records and synthetic policies. A provider failure leaves local guidance available. The agent reviews each recommendation. See the [rules and reviewer walkthrough](docs/architecture.md#rule-based-ticket-advice).

Docker Compose covers local reviewer setup. The assessment's AWS/Azure deployment requirement is a separate cloud deliverable.

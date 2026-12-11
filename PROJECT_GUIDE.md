# WealthFlow project guide

WealthFlow is a demonstration banking portal. Use synthetic profiles, documents and tickets only. Start with the [reviewer setup](README.md#run-the-reviewer-demo). This guide describes the running code. The longer architecture document also contains historical plans.

## Where to start

| Location | Responsibility |
|---|---|
| `frontend/src/App.tsx`, `pages`, `components` | Routes, forms, dashboards, staff views and reusable UI |
| `frontend/src/api`, `contexts` | HTTP calls, session refresh, notification state and theme preferences |
| `backend/WealthFlow.API/Program.cs`, `Configuration` | Dependency registration, middleware, authorization, rate limits and API documentation |
| `Modules/Identity` | Identity accounts, JWTs, email, OTP and Turnstile |
| `Modules/Banking` | Profiles, products, applications, review history and notifications |
| `Modules/Documents` | Private file storage, metadata, retrieval and verification |
| `Modules/AISupport` | Tickets, Gemini, local recommendations and agent drafts |
| `Data`, `Migrations` | EF mappings, entities, startup seeding and schema history |
| `tests/WealthFlow.Tests` | Rule tests and HTTP integration tests |
| `compose.yaml` | Local PostgreSQL with a persistent volume |

## Follow one request

A React page calls a typed API function. Axios attaches the access token. Vite proxies local requests under `/api`. ASP.NET Core checks authentication, rate limits and authorization. A controller binds a request DTO and calls a service. The service validates input, scopes the query to the caller and uses EF Core to access PostgreSQL. The API returns a response DTO or a private file stream. Exception middleware maps known failures to HTTP responses.

The backend is one deployable application. Scoped services share a DbContext per request, so related writes can commit together. Interfaces isolate storage, email and AI integrations. EF already supplies tracking and transactions. The project has no separate repository or event infrastructure.

## Accounts and permissions

- Registration checks Turnstile and creates a Customer through Identity. Email verification consumes a one-time code. A welcome email is attempted after confirmation. Public registration cannot provision staff.
- Startup can provision reserved demo staff accounts when their password variables are supplied. Existing passwords remain unchanged. Sign-in checks the requested role and staff confirmation.
- JWT claims authorize API operations. Frontend route guards help navigation. Customer queries must also check ownership. Admin reviews applications. Admin and SupportAgent can use the assistant.
- Refresh tokens are stored as hashes in PostgreSQL. Rotation conditionally claims the unrevoked token and inserts its replacement in a transaction. Only one concurrent request can succeed. Revoking a refresh token does not invalidate an already issued access JWT.
- The browser stores session tokens in local storage. Treat script injection as a credential risk. Never put server secrets in frontend configuration.

## Records and workflows

An Identity user has at most one customer profile. A profile owns applications, each linked to a product, status history and documents. Notifications belong to a user. Tickets have a creator, optional assignee, messages and at most one saved AI summary with ordered actions.

**Applications.** The catalog starts with Savings Account, Personal Loan, Credit Card and Fixed Deposit. A draft records initial history. The service checks product limits and retries collisions on the unique reference. An email OTP scoped to the customer and application is required to submit. After submission the customer can track the application and cannot edit it or upload files.

**Review.** An admin moves Submitted to UnderReview. From there the admin can approve, reject or request documents. DocumentsRequested returns to UnderReview through staff review. Approval and rejection are terminal. Rejection and document requests require remarks. The legacy customer resubmit route rejects changes. There is no customer replacement upload after submission.

**KYC.** The API checks ownership, draft status, nonzero size, the 10 MB limit and PDF/JPEG/PNG signatures. A signature check cannot establish that a file is safe or well formed. Files stay outside public web assets. The database stores a storage key and verification metadata. Download uses the authenticated application and document IDs. The legacy token route does not serve files. Storage and PostgreSQL cannot share a transaction, so failed uploads use best-effort cleanup.

**Notifications.** A service adds the notification to the same scoped context as the business change. One save commits both. Long remarks stay on the record and the notification points there. The dashboard and header share state. The header shows the first ten and refreshes the unread count every 30 seconds.

**Support.** `TicketContext` redacts conversation text and retrieves the ticket owner's relevant records. In one call, Gemini produces a summary, sentiment, a reply draft and a suggested intent. `NextBestActionService` validates the intent and chooses up to three actions using verified facts and synthetic policies. `SavedAnalysis` rechecks the ticket before saving and refreshes the actions when facts or policies change. Staff review and act on the guidance. [Review the rules](docs/architecture.md#rules).

## Configuration and secrets

Set backend values through .NET user secrets in Development or process environment variables. Replace nested colons with double underscores for environment variables. Restart the relevant process after changes.

| Setting | Purpose |
|---|---|
| `DATABASE_URL` or `ConnectionStrings:DefaultConnection` | PostgreSQL connection. The environment URL takes precedence. |
| `JWT_SECRET` or `Jwt:Key` | Strong private signing key shared by token generation and validation |
| `ADMIN_PASSWORD`, `SUPPORT_AGENT_PASSWORD` | Optional initial demo staff provisioning |
| `Otp:HashingSecret` | Independent random secret of at least 32 UTF-8 bytes |
| `Turnstile:SecretKey`, `Turnstile:ExpectedHostname` | Server verification. Set the expected host outside Development. |
| `VITE_TURNSTILE_SITE_KEY` | Public site key in the frontend environment. Match registration and login action names on both sides. |
| `Email:Host`, `Port`, `Username`, `Password`, `SenderEmail`, `SenderName`, `SignInUrl` under Email | SMTP credentials, verified sender and HTTPS welcome link |
| `GEMINI_API_KEY` or `Gemini:ApiKey` | Optional live assistance. Model overrides are documented in the README. |
| `Storage:Local:RootPath` | Private KYC directory writable by the API |
| `VITE_API_URL`, `WEALTHFLOW_API_ORIGIN` | Browser API base and local Vite proxy destination |

Tracked development configuration, generated output and Compose contain demo credential material. Override it locally. Rotate any reused values before sharing or deploying. Ignoring a file does not remove previously committed copies.

## Scalar and debugging

In Development open [Scalar](http://localhost:5250/scalar/v1). Try the public health operation. Sign in through the UI or call login with a fresh Turnstile token. Select Bearer and paste only the access token. Try `GET /api/products`. The [native OpenAPI document](http://localhost:5250/openapi/v1.json) also remains available at the previous JSON URL. Documentation is disabled outside Development.

| Symptom | First check |
|---|---|
| Startup or database failure | Check Compose health, the effective connection and `SeedData.InitializeAsync`. Startup applies migrations. |
| Sign-in, OTP or email failure | Inspect `AuthService`, `TurnstileService`, `EmailOtpService` and SMTP settings. Check action, hostname, expiry and attempt limits. Never log codes. |
| Application missing or review rejected | Check ownership and status in `ApplicationService`. Compare history in `ApplicationService.Queries.cs`. Reload after a concurrency conflict. |
| File rejected or unavailable | Check the upload validator, application status, storage root and file permissions. |
| Missing notification | Inspect the caller's save, recipient ID, notification query and browser network response. |
| AI unavailable | Inspect provider HTTP status, timeout, configured model and local source labels. Check whether the ticket changed during generation. |
| UI or theme issue | Check the route role, proxy, browser network panel, `ThemeContext` and the document theme attribute. |

## Verification

Run `dotnet build backend/WealthFlow.slnx -c Release` and `dotnet test backend/WealthFlow.slnx -c Release`. In `frontend`, run `npm ci` and `npm run build`.

Database tests skip unless `WEALTHFLOW_TEST_POSTGRES` points to a fresh local disposable database. They apply migrations and write synthetic records. Use a unique name matching `wealthflow_nba_test_<lowercase letters or digits>`. Never point tests at the demo or a shared database. With the README's PowerShell database variables available, run the following from the repository root.

```powershell
$name = 'wealthflow_nba_test_' + [guid]::NewGuid().ToString('N')
docker compose exec -T postgres createdb -U $dbUser $name
if ($LASTEXITCODE) { throw 'Could not create the test database' }
try {
    $env:WEALTHFLOW_TEST_POSTGRES = "Host=127.0.0.1;Port=$dbPort;Database=$name;Username=$dbUser;Password=$dbPassword"
    dotnet test backend/WealthFlow.slnx -c Release
} finally {
    Remove-Item Env:WEALTHFLOW_TEST_POSTGRES -ErrorAction SilentlyContinue
    docker compose exec -T postgres dropdb -U $dbUser $name
}
```

The default tests simulate external providers. With the disposable PostgreSQL test database configured, set `WEALTHFLOW_TEST_GEMINI_KEY` in the test process to opt into six synthetic combined analyses and standalone refund and fraud recommendations. Run `dotnet test backend/WealthFlow.slnx --filter FullyQualifiedName~GeminiUnderstandsSix` and clear the variable afterward. Verify real email delivery, CAPTCHA configuration and Gemini separately using synthetic data. AWS/Azure deployment, managed secrets and durable cloud storage remain separate work.

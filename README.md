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

The staff passwords need at least eight characters, with uppercase and lowercase letters, a digit, and a symbol. The API applies the EF migrations and seeds the four demo products at startup. Check [API health](http://localhost:5250/health).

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

Import the [Banking collection](tests/postman/WealthFlow%20Banking.postman_collection.json), [Support collection](tests/postman/WealthFlow%20Support.postman_collection.json), and [local environment](tests/postman/WealthFlow%20Local.postman_environment.json) into Postman. Select **WealthFlow Local**, fill in the relevant demo staff password, and run each full collection in order with Collection Runner. If the desktop app asks for a file, select `tests/postman/fixtures/synthetic-kyc.pdf` in both KYC requests. Each run creates fresh synthetic records and captures its own tokens and IDs. Use a disposable demo database.

For a command-line run from the repository root, create a local environment file and run both collections with Newman:

```powershell
$envPath = 'tests/postman/WealthFlow Local.postman_environment.json'
$settings = Get-Content $envPath -Raw | ConvertFrom-Json
($settings.values | Where-Object key -eq 'adminPassword').value = Read-Host 'Demo admin password' -MaskInput
($settings.values | Where-Object key -eq 'supportPassword').value = Read-Host 'Demo support password' -MaskInput
$localEnv = [IO.Path]::GetTempFileName()
try {
    $settings | ConvertTo-Json -Depth 10 | Set-Content $localEnv
    npx --yes newman run 'tests/postman/WealthFlow Banking.postman_collection.json' -e $localEnv --working-dir . --bail
    if ($LASTEXITCODE -ne 0) { throw 'Banking collection failed' }
    npx --yes newman run 'tests/postman/WealthFlow Support.postman_collection.json' -e $localEnv --working-dir . --bail
    if ($LASTEXITCODE -ne 0) { throw 'Support collection failed' }
} finally {
    Remove-Item -LiteralPath $localEnv
}
```

The Support collection accepts the labeled fallback by default. Set `requireGemini` to `true` in the selected environment to require a live response and verify that the analysis was saved.

### Manual browser review

1. Register a customer account and save a synthetic profile.
2. Open **Products**, create an application, upload a synthetic PDF, and submit the application. After submission, customers can view the status and history.
3. Select **Admin** at sign-in and use `admin@wealthflow.local` with the chosen admin password. Open the application, start review, verify the document, and approve or reject the application.
4. Sign back in as the customer and check the application history and dashboard notifications.
5. Open a support ticket. Select **Support agent** at sign-in and use `support@wealthflow.local` to open the ticket in the queue. **Generate ticket analysis** produces all four suggestions together. Successful Gemini analyses are saved to the ticket. The keyless run displays labeled placeholders. Use the ticket thread to send replies.

Run `docker compose down` to stop PostgreSQL while retaining the database volume.

## AI and cloud scope

Set the Gemini key for the API through .NET user secrets in development:

```powershell
@{ 'Gemini:ApiKey' = (Read-Host 'Google AI Studio API key' -MaskInput) } |
    ConvertTo-Json -Compress | dotnet user-secrets set --project backend/WealthFlow.API
```

Restart the API after configuring the key. A deployment can inject `GEMINI_API_KEY` directly into the API process. Docker Compose's `.env` does not configure a separately launched API. You can leave the model unset to discover a text model available to the key or specify a model using `GEMINI_MODEL` or `Gemini:Model`.

The assistant uses synthetic support policies and the ticket conversation. Keep all submissions synthetic. When Gemini rejects a request or is unavailable, staff can still use the ticket queue and manual replies.

Docker Compose covers local reviewer setup. The assessment's AWS/Azure deployment requirement is a separate cloud deliverable.

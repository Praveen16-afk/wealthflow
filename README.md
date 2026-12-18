<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white">
  <img alt="React 19" src="https://img.shields.io/badge/React-19-087EA4?style=for-the-badge&logo=react&logoColor=white">
  <img alt="TypeScript 7" src="https://img.shields.io/badge/TypeScript-7-3178C6?style=for-the-badge&logo=typescript&logoColor=white">
  <img alt="PostgreSQL 18" src="https://img.shields.io/badge/PostgreSQL-18-336791?style=for-the-badge&logo=postgresql&logoColor=white">
  <br>
  <img alt="Google Gemini" src="https://img.shields.io/badge/Google-Gemini-5263CE?style=for-the-badge&logo=googlegemini&logoColor=white">
  <img alt="Docker Compose" src="https://img.shields.io/badge/Docker-Compose-126BC5?style=for-the-badge&logo=docker&logoColor=white">
  <img alt="AWS EC2" src="https://img.shields.io/badge/AWS-EC2-AC5400?style=for-the-badge">
  <img alt="GitHub Actions" src="https://img.shields.io/badge/GitHub-Actions-1F5B97?style=for-the-badge&logo=githubactions&logoColor=white">
</p>

# 🏦 WealthFlow — Secure Banking Onboarding & AI-Powered Support Platform (Incedo Banking Application)

Follow a banking application from email verification to a review decision, then explore how a support agent investigates a customer question.

<p align="center">
  <strong><a href="https://wealthflow-banking.duckdns.org">Live Demo</a></strong> · <strong><a href="https://drive.google.com/file/d/1Lels-Tr98Evc0jBXeAGRuOKLWeVRj-ZE/view?usp=sharing">Demo Video</a></strong>
</p>


## 🧠 Project Overview

WealthFlow was developed as part of a Incedo provided problem statement 3 focused on secure digital banking onboarding and AI-powered customer support.

A customer who has submitted identity documents wants to know what happens next. The reviewer needs to see which documents are still pending, and a support agent needs enough context to explain the delay. WealthFlow connects those workflows through a shared application history, document review records and support conversations.

## ✨ Features

| Portal | What you can do |
|---|---|
| **Customer** | Register, verify an email address, sign in and complete a profile. Browse products, save a draft, upload or remove KYC files and confirm submission with an email code. Track decisions, read notifications and open support tickets. |
| **Admin** | Browse customer profiles, start an application review, inspect individual documents and record a decision. Approval requires at least one upload and verification of every document. Rejecting a document also rejects the application and requires a reason. |
| **Support agent** | Filter the queue, read the conversation, reply and use the support assistant. Close an open ticket directly or move it through **In Progress** first. Admins can also access the queue. |

**Products** · Savings Account · Personal Loan · Credit Card · Fixed Deposit

Each product has its own application fields and validation rules. After submission, customers can review the application and its timeline. The API prevents changes to the submitted details and files.

## 🤖 AI-Powered Customer Support

When staff select **Generate ticket analysis**, the API prepares the subject, description, status, category and up to 20 recent messages. It labels each speaker, includes the latest customer message separately and filters sensitive text before calling Gemini.

| Output | How it works |
|---|---|
| **Summary** | Gemini identifies the original issue, previous replies and the outstanding request. |
| **Suggested response** | Gemini drafts a reply using the conversation and available application facts. The agent decides what to send. |
| **Sentiment** | Gemini assesses customer language, gives the latest message extra weight and returns a label with supporting evidence. |
| **Next-best actions** | C# combines inferred intent, available customer records and [demo policies](backend/WealthFlow.API/Modules/AISupport/Policies/synthetic-support-policies.json) to rank up to three actions. |

If a customer demands a fix for a delayed transfer within 24 hours, the [action rules](backend/WealthFlow.API/Modules/AISupport/Services/NextBestActionService.cs) can prioritize a payment investigation. The customer's deadline creates no service guarantee. Staff review the draft and carry out any actions themselves.

The [configured defaults](backend/WealthFlow.API/appsettings.json) are `gemini-3.1-flash-lite` and backup `gemini-3.5-flash-lite`. If generation is unavailable, staff see labeled rule-based guidance and can retry. Successful analyses are saved. New messages mark prior analysis as outdated. Closed tickets preserve the conversation and any saved analysis in read-only form.

## 🏗️ System Architecture

```mermaid
flowchart TB
    browser["Customer, admin<br/>or support agent"]
    subgraph ec2["AWS EC2 · Compose"]
        web["Caddy reverse proxy<br/>React frontend"]
        api["ASP.NET Core 10<br/>Web API"]
        db[("PostgreSQL 18")]
        files[("KYC documents<br/>and key ring")]
        web -->|Web network| api
        api -->|Private network| db
        api -->|Volumes| files
    end
    subgraph providers["External services"]
        turnstile["Cloudflare<br/>Turnstile"]
        mail["Brevo SMTP"]
        gemini["Gemini API"]
    end
    browser -->|DuckDNS · HTTPS| web
    browser -.->|Widget| turnstile
    api -->|Verify| turnstile
    api -->|Email| mail
    api -->|Analysis| gemini
```

DuckDNS resolves the demo hostname to EC2. [Caddy](frontend/Caddyfile) serves React routes and forwards `/api`, `/api/*` and `/health` to the API. Only Caddy publishes host ports. The API connects to both Docker networks, while PostgreSQL stays on the internal network.

## 🛠️ Tech Stack

| Layer | Technology | Purpose |
|---|---|---|
| Frontend | React 19.3, TypeScript 7.0, Vite 8.4, Tailwind CSS 4.3 | Role-specific pages, forms and production assets |
| Browser networking | React Router 7, Axios | Navigation, API requests and token refresh |
| Backend | ASP.NET Core 10, FluentValidation, Serilog | Controllers, input validation and structured logging |
| Persistence | PostgreSQL 18, Entity Framework Core 10, Npgsql | Relational data, migrations and queries |
| Authentication | ASP.NET Core Identity, JWT bearer authentication | Password hashing, roles and session management |
| API documentation | ASP.NET Core OpenAPI, Scalar | Interactive API exploration in Development |
| Support | Gemini REST API, C# rules | Conversation analysis and prioritized guidance |
| Email and CAPTCHA | MailKit, Brevo SMTP, Cloudflare Turnstile | Verification codes, status updates and challenge validation |
| Hosting | Docker Compose, Caddy 2, Ubuntu on AWS EC2, DuckDNS | Containers, HTTPS, routing and hostname |
| CI | GitHub Actions, Oxlint | Linting and build validation |

## 🔐 Security and Authentication

- **Sign-in** uses Turnstile for registration and login, Identity password hashing and role checks. The API validates signed JWTs, stores refresh-token hashes and rotates refresh tokens on use.
- **Email verification** uses expiring, hashed one-time codes with attempt and resend limits. Submission codes are bound to the draft, profile and uploaded document IDs.
- **KYC access** requires application ownership or admin access for downloads. The upload validator checks size and file signatures for PDF, JPEG and PNG files up to 10 MiB each.
- **Data protection** protects stored Aadhaar and PAN values and returns masked identifiers. The deployment persists the key ring separately from the database.
- **Network access** uses HTTPS at Caddy. The API trusts forwarded client and scheme headers from the configured proxy for one hop. Credentials come from local secrets or runtime settings.

## 📁 Project Structure

```text
wealthflow/
├── backend/WealthFlow.API/
│   ├── Common/                  Shared exceptions and response types
│   ├── Configuration/           Authentication, verification and OpenAPI
│   ├── Data/                    EF Core context, entities and seed data
│   ├── Migrations/              Database schema and data changes
│   ├── Modules/                 Identity, Banking, Documents and AISupport
│   ├── Program.cs               Service registration and HTTP pipeline
│   └── Dockerfile               Multi-stage API build
├── frontend/
│   ├── src/                     Pages, components, contexts and API clients
│   ├── Caddyfile                HTTPS, SPA routing and reverse proxy
│   └── Dockerfile               Vite build and Caddy runtime
├── deploy/init-demo.sql         Creates the application database role
├── compose.yaml                 Local PostgreSQL
├── compose.aws.yaml             Three-container deployment
└── .github/workflows/ci.yml     Frontend and backend checks
```

## ⚙️ Local Development Setup

Use Git, the .NET 10 SDK, Node.js 22.12+ with npm, and Docker with Compose v2 or newer. The commands below use PowerShell 7.2+. Docker runs PostgreSQL, while the API and Vite run on the host.

## 🔑 Administrators Access

| Role | Email | Password |
|---|---|---|
| Admin | `admin@wealthflow.example` | Admin@Wealthflow2026 |
| Support Agent | `supportagent@wealthflow.example` | SupportAgent@Wealthflow2026 |

Customers can register directly through the application.

### 1. Clone and start PostgreSQL

```powershell
git clone https://github.com/Praveen16-afk/wealthflow.git
cd wealthflow
docker compose up -d --wait postgres
```

### 2. Configure the API once

Run this from the repository root on a fresh checkout. It reads the local Compose database settings and saves them with newly generated signing and OTP secrets in .NET User Secrets. Reuse existing keys on subsequent starts.

```powershell
$api = 'backend/WealthFlow.API'
$dbUser = docker compose exec -T postgres printenv POSTGRES_USER
$dbPassword = docker compose exec -T postgres printenv POSTGRES_PASSWORD
$dbPort = (docker compose port postgres 5432).Split(':')[-1]
@{
  'ConnectionStrings:DefaultConnection' = "Host=localhost;Port=$dbPort;Database=wealthflow;Username=$dbUser;Password=$dbPassword"
  'Jwt:Key' = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
  'Otp:HashingSecret' = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
  'Turnstile:SecretKey' = Read-Host 'Development widget secret' -MaskInput
  'Email:Username' = Read-Host 'SMTP username'
  'Email:Password' = Read-Host 'SMTP password' -MaskInput
  'Email:SenderEmail' = Read-Host 'Verified sender address'
  'Gemini:ApiKey' = Read-Host 'Gemini key or Enter for local guidance' -MaskInput
} | ConvertTo-Json -Compress | dotnet user-secrets set --project $api
```

Use a Turnstile widget configured for local development and a test inbox for email codes. If you already have a PostgreSQL volume, use the credentials it was initialized with.

### 3. Start the backend

For a fresh database, choose distinct staff passwords with at least eight characters, including uppercase, lowercase, a digit and a symbol.

```powershell
$env:ADMIN_PASSWORD = Read-Host 'Initial admin password' -MaskInput
$env:SUPPORT_AGENT_PASSWORD = Read-Host 'Initial support password' -MaskInput
dotnet run --project backend/WealthFlow.API --launch-profile http
```

The API applies migrations and seeds roles and products at startup. The two environment variables create missing staff accounts using the addresses in [SeedData.cs](backend/WealthFlow.API/Data/SeedData.cs). Changing these variables later does not reset existing passwords.

[API health](http://localhost:5250/health) · [Scalar](http://localhost:5250/scalar/v1) · [OpenAPI JSON](http://localhost:5250/openapi/v1.json)

### 4. Start the frontend

Open a second terminal at the repository root and prepare the local environment file.

```powershell
cd frontend
if (!(Test-Path .env)) { Copy-Item .env.example .env }
```

Set `VITE_TURNSTILE_SITE_KEY` in `frontend/.env` to the public key for the same Turnstile widget. Then run these commands from `frontend/`.

```powershell
npm ci
npm run dev
```

Open [localhost:5173](http://localhost:5173). Vite proxies `/api` to the local backend. To try the full workflow, submit a draft as a customer, review its KYC files as an admin, then open a ticket and inspect it as a support agent.

## 🔑 Environment Configuration

Keep private values out of source control. Only public browser settings belong in [frontend/.env.example](frontend/.env.example) and its local copy. Use [the AWS template](.env.aws.example) to prepare a private `.env.aws` on the server.

| Setting | Local development | AWS Compose |
|---|---|---|
| Database | `ConnectionStrings:DefaultConnection` | `POSTGRES_PASSWORD` and `APP_DB_PASSWORD` for separate roles |
| Signing and OTP | `Jwt:Key`, `Otp:HashingSecret` | `JWT_SECRET`, `OTP_HASHING_SECRET` |
| Initial staff access | Process environment variables | `ADMIN_PASSWORD`, `SUPPORT_AGENT_PASSWORD` |
| Turnstile | `VITE_TURNSTILE_SITE_KEY`, `Turnstile:SecretKey` | `TURNSTILE_SITE_KEY`, `TURNSTILE_SECRET_KEY` |
| Email | `Email:Host`, `Email:Port`, `Email:Username`, `Email:Password`, `Email:SenderEmail` | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_SENDER_EMAIL` |
| AI assistance | `Gemini:ApiKey` | `GEMINI_API_KEY` (optional) |
| Public address | Vite proxy and optional HTTPS `Email:SignInUrl` for welcome mail | `SITE_HOST` for HTTPS, Turnstile and the sign-in link. `BIND_IP` controls host exposure. |

The default relay is Brevo on port 587. Use independent random secrets of at least 32 bytes for JWT signing and OTP hashing. Rebuild the frontend when its public site key changes.

## 🔄 Continuous Integration

[![WealthFlow CI on development](https://img.shields.io/github/actions/workflow/status/Praveen16-afk/wealthflow/ci.yml?branch=development&style=for-the-badge&logo=githubactions&logoColor=white&label=Development%20CI)](https://github.com/Praveen16-afk/wealthflow/actions/workflows/ci.yml)

[GitHub Actions](.github/workflows/ci.yml) runs two independent jobs on pushes and pull requests targeting `development` or `main`.

- **Frontend CI** installs locked dependencies with `npm ci`, runs Oxlint, then runs `tsc` and the Vite production build.
- **Backend CI** restores NuGet dependencies and builds the API project in Release mode.

The workflow checks builds and linting. It has no automated test or deployment steps.

## ☁️ AWS Deployment

The [live application](https://wealthflow-banking.duckdns.org) runs on one Ubuntu EC2 instance. Deployment is manual using [compose.aws.yaml](compose.aws.yaml). Caddy manages HTTPS for the DuckDNS hostname on ports 80 and 443. The backend runs as a non-root user.

Named volumes persist PostgreSQL 18 data, KYC files, the Data Protection key ring, and Caddy state. Back up the database, documents and key ring together. Restoring the database alone can leave protected profile fields unreadable. Check [service health](https://wealthflow-banking.duckdns.org/health) after a deployment.

## 💡 Key Engineering Decisions

- **One API with four modules** keeps account, banking, document and support logic separate while allowing related operations to share an EF Core transaction.
- **Server-side workflow checks** keep submitted documents and closed conversations read-only even when a client calls the API directly.
- **Separate interpretation from action selection** lets staff inspect why a step was recommended and keeps local guidance available during provider failures.

## 👨‍💻 Author

**Praveen Kumar R M**

[![GitHub profile](https://img.shields.io/badge/GitHub-Praveen16--afk-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/Praveen16-afk)
![LinkedIn link pending](https://img.shields.io/badge/LinkedIn-Link%20pending-0A66C2?style=for-the-badge)
![Portfolio link pending](https://img.shields.io/badge/Portfolio-Link%20pending-0F766E?style=for-the-badge)


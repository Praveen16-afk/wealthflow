# WealthFlow on AWS EC2

<div align="center">
  <h1>WealthFlow</h1>
  <p>Full-stack banking onboarding &amp; AI support platform</p>
  <p>
    <a href="https://wealthflow-banking.duckdns.org">Live demo</a> ·
    <a href="https://wealthflow-banking.duckdns.org/health">API health</a> ·
    <a href="compose.aws.yaml">Deployment configuration</a>
  </p>
</div>

WealthFlow runs banking applications, KYC review and AI-assisted support on one Ubuntu EC2 instance. The operator pulls `main` from GitHub and deploys three containers with Docker Compose. Use synthetic profiles, a test inbox and sample documents for the demonstration.

## Deployment architecture

```mermaid
flowchart LR
    dns["DuckDNS<br/>wealthflow-banking.duckdns.org"]
    user["Browser<br/>Customer · Admin<br/>Support agent"]
    git["GitHub · main"]
    hub["Docker Hub"]
    subgraph host["AWS EC2 · Ubuntu"]
        subgraph compose["Docker Compose · local builds"]
            web["Public Caddy<br/>React SPA"]
            api["ASP.NET Core<br/>Internal API"]
            db[("PostgreSQL 18")]
            web -->|web · 8080| api
            api -->|DB · 5432| db
        end
        subgraph disk["Encrypted EBS · volumes"]
            tls[("Caddy data<br/>and config")]
            kyc[("KYC files")]
            keys[("Key ring")]
            pg[("PG data")]
        end
        web -. state .-> tls
        api -. files .-> kyc
        api -. keys .-> keys
        db -. data .-> pg
    end
    git -. git pull .-> compose
    hub -. postgres:18 .-> compose
    dns -. EC2 IPv4 .-> user
    user -->|HTTPS 443<br/>HTTP 80| web
    user -->|Widget| cf["Turnstile"]
    api -->|Verify| cf
    api -->|TLS| mail["SMTP relay"]
    api -->|HTTPS| ai["Gemini API"]
```

Solid arrows show runtime traffic. Dotted arrows show DNS resolution, deployment inputs and storage. DuckDNS resolves the hostname to the EC2 public IPv4 address. The browser connects directly to Caddy.

| Service | Network | Role |
|---|---|---|
| [Frontend](frontend/Dockerfile) | `web` | Caddy serves the Vite-built React app, handles HTTPS and forwards `/api`, `/api/*` and `/health` to `backend:8080`. |
| [Backend](backend/WealthFlow.API/Dockerfile) | `web` and `database` | ASP.NET Core 10 runs as the non-root user `app`. It handles business rules, KYC access and external integrations. |
| PostgreSQL 18 | Internal `database` only | Stores accounts, applications, document metadata, tickets and saved analysis. Only the backend shares this network with PostgreSQL. |

**Why one host?** One Compose project lets the operator start and inspect all three services on EC2. Building the frontend and API locally avoids a separate application image registry. Running `postgres:18` from Docker Hub on the same host keeps database maintenance and backups with the operator. EBS-backed volumes work directly with WealthFlow’s private file storage service.

## Infrastructure and access

| Host setting | Reported deployment |
|---|---|
| EC2 | `t3.small` · 2 vCPUs · 2 GiB RAM · 2 GiB swap |
| OS | Ubuntu 24.04.5 LTS |
| Storage | 20 GiB encrypted gp3 EBS |

The host values above are owner-reported. Verify EBS encryption and the effective inbound rules in AWS.

| Inbound TCP | Intended security group rule |
|---|---|
| 22 | Restrict SSH to the administrator’s current public IPv4 address (`/32`). |
| 80 and 443 | Allow public HTTP redirects, certificate validation and HTTPS. Only Caddy publishes these ports. |
| 8080 and 5432 | Leave closed to inbound traffic. The API and database communicate over Docker networks. |

[Caddy](frontend/Caddyfile) manages certificates, serves React routes from `index.html` and blocks production access to Scalar and OpenAPI. The [API](backend/WealthFlow.API/Program.cs) trusts forwarded client and protocol headers for one hop from Caddy’s configured address. It validates signed JWTs, enforces roles and ownership, and [rate-limits authentication and OTP requests](backend/WealthFlow.API/Configuration/VerificationConfiguration.cs).

## Configuration and deployment

Use Bash on the EC2 host with Git, Docker Engine and the Compose plugin installed. For the first deployment, point the DuckDNS record at the instance and create the private environment file from the [template](.env.aws.example). Skip this block on an existing installation.

```bash
git clone --branch main --single-branch https://github.com/Praveen16-afk/wealthflow.git "$HOME/wealthflow" &&
cd "$HOME/wealthflow" &&
install -m 600 .env.aws.example .env.aws
```

Edit `.env.aws` privately on the host. Git ignores this file and both Docker build contexts exclude it.

| Settings | Deployment values |
|---|---|
| `SITE_HOST`, `BIND_IP` | Use the bare hostname `wealthflow-banking.duckdns.org` and `0.0.0.0` for public IPv4. An empty bind address defaults to loopback. |
| `POSTGRES_PASSWORD`, `APP_DB_PASSWORD`, `JWT_SECRET`, `OTP_HASHING_SECRET` | Generate four independent secrets, each from 32 random bytes encoded as hex. |
| `ADMIN_PASSWORD`, `SUPPORT_AGENT_PASSWORD` | Use distinct initial passwords with at least eight characters, mixed case, a digit and a symbol. Changing these settings leaves existing accounts unchanged. |
| `TURNSTILE_SITE_KEY`, `TURNSTILE_SECRET_KEY` | Register the hostname with Cloudflare. Rebuild the frontend when the public site key changes. The API uses the secret to verify each challenge and checks the hostname and action. |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_SENDER_EMAIL` | Configure the SMTP relay and verified sender for OTPs and notifications. MailKit uses implicit TLS on 465 and STARTTLS on 587. |
| `GEMINI_API_KEY` | Optional. Staff receive [local guidance](backend/WealthFlow.API/Modules/AISupport/Controllers/AIAssistantController.cs) when Gemini is unconfigured or unavailable. |

**For each SSH session**, define `dc` in the repository root. This selects the AWS configuration explicitly and validates it without printing resolved secrets.

```bash
cd "$HOME/wealthflow"
dc() { sudo docker compose --env-file .env.aws -f compose.aws.yaml "$@"; }
dc config --quiet
```

**First launch.** After validation succeeds, build sequentially to limit peak memory use.

```bash
dc pull postgres &&
dc build backend &&
dc build frontend &&
dc up -d --wait
```

On a fresh volume, PostgreSQL creates `wealthflow_demo` and [the initialization script](deploy/init-demo.sql) makes `wealthflow_app` its owner. Changing environment variables later does not update existing database passwords. Once PostgreSQL is healthy, [API startup](backend/WealthFlow.API/Data/SeedData.cs) applies pending EF Core migrations and seeds roles, missing staff accounts and products.

## Verify and update

Only PostgreSQL has a Compose health check. Allow API startup to finish, then verify the public endpoints after each deployment.

```bash
dc ps
site=wealthflow-banking.duckdns.org
curl -I "http://$site/"
curl -fsSI "https://$site/"
curl -fsS "https://$site/health"
```

Expect an HTTP redirect to HTTPS, a valid certificate and a working homepage. The health endpoint returns `200` with `Healthy` when the API can reach PostgreSQL and `503` if its connectivity check fails.

Verify the remaining integrations through the three portals.

- **Customer** — Register through Turnstile, verify the email code and complete a profile. Create a product application, upload a sample document and submit with a second OTP. Confirm the submitted application is read-only.
- **Admin** — Review the document and record a decision. Return to the customer portal to check the status and notification.
- **Support agent** — Generate analysis on an open ticket. Check the summary, suggested reply, sentiment and next actions, or the labeled fallback. Confirm closed tickets preserve history without generation controls.

**Redeployment is manual.** [GitHub Actions](.github/workflows/ci.yml) checks frontend linting, types and builds, plus the backend Release build. It runs no automated tests or deployment steps. Markdown-only changes need no container rebuild.

For application updates, review CI and pending migrations, [back up the deployment](#persistence-and-recovery) and use a clean `main` checkout. Review PostgreSQL image changes separately.

```bash
test "$(git branch --show-current)" = main &&
test -z "$(git status --porcelain)" &&
git pull --ff-only origin main &&
dc config --quiet &&
dc build backend &&
dc build frontend &&
dc up -d --wait &&
git rev-parse HEAD
```

Record the revision and repeat the checks above. For startup failures or resource pressure, inspect `dc logs --tail=80 backend frontend postgres`, `sudo docker stats --no-stream` and `df -h /`.

## Persistence and recovery

| Named volume | Container mount | Data to preserve |
|---|---|---|
| `postgres_data` | `/var/lib/postgresql` | PostgreSQL 18 cluster, including document references |
| `kyc_data` | `/var/lib/wealthflow/kyc` | Private uploads under `files/` |
| `protection_keys` | `/var/lib/wealthflow/keys` | ASP.NET Core Data Protection keys under `ring/` |
| `caddy_data`, `caddy_config` | `/data`, `/config` | Certificates, private keys and Caddy state |

Caddy has no access to the KYC volume. The [document service](backend/WealthFlow.API/Modules/Documents/Services/DocumentService.cs) permits downloads only for the owner or an administrator. The [profile service](backend/WealthFlow.API/Modules/Banking/Services/ProfileService.cs) needs the original key ring to read protected Aadhaar and PAN values.

> [!WARNING]
> Never run `dc down -v` on the deployment. It removes the named volumes. Ordinary container recreation preserves them.

**Recommended backup procedure.** Pause writes by stopping the frontend and backend. Leave PostgreSQL running for a `pg_dump` of `wealthflow_demo`. Archive the KYC files, key ring and Caddy state from the same maintenance window. Restart both services and verify health. Store the set and deployed revision encrypted off-host, with `.env.aws` secured separately.

**Recovery.** Use a fresh, isolated host and the matching revision. Initialize the database role, restore the dump and restore the other volumes with their original ownership before starting the API. Check existing profiles and document downloads before switching traffic. Reverting Git alone cannot undo migrations.

## Operating limits

The single EC2 instance shares memory and disk between builds, uploads and PostgreSQL. Host downtime takes all three services offline. After a stop and start, check the public IPv4 address and update DuckDNS if it changed. Terminating the instance can delete EBS volumes marked for deletion, including any backups kept on them.

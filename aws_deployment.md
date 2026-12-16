# WealthFlow on AWS EC2

[Live demo](https://wealthflow-banking.duckdns.org) · [Health check](https://wealthflow-banking.duckdns.org/health) · [Update](#update-and-redeploy) · [Backup and recovery](#backup-and-recovery)

## Deployment overview

WealthFlow runs customer onboarding, document review and AI-assisted support on one Ubuntu host. The goal is a repeatable reviewer demonstration with a single HTTPS origin and persistent data. Use synthetic profiles, test inboxes and dummy KYC files. This project is unsuitable for real banking transactions or regulated customer data.

The owner reports a working deployment from `main`. The [Compose file](compose.aws.yaml), Dockerfiles and application code establish the service layout below. Instance size, operating system patch level, disk encryption and the running revision require host or AWS confirmation. On an existing installation, [define the Compose shortcut](#build-and-launch) and skip straight to [verification](#verify-the-deployment).

## AWS deployment architecture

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

**Solid arrows** show live requests. **Dotted arrows** show DNS resolution, deployment inputs and persistent storage. DuckDNS supplies the public IPv4 address to the browser. The browser connects directly to Caddy. The operator pulls `main` on EC2, where Compose builds the frontend and API images and pulls `postgres:18` from Docker Hub.

## What runs where

| Layer | Implementation | Responsibility |
|---|---|---|
| EC2 and EBS | Ubuntu, Docker Engine and Compose | Run three containers and retain local volume data |
| [Frontend](frontend/Dockerfile) | Node 22 builds React 19 with Vite 8, Caddy 2 serves the bundle | Public HTTP and HTTPS, SPA routes and API proxy |
| [Backend](backend/WealthFlow.API/Dockerfile) | .NET 10 SDK, ASP.NET Core 10.0.16 runtime, EF Core and Npgsql | Authentication, banking, KYC, support and integrations |
| Database | PostgreSQL 18 | Users, applications, document metadata, conversations and saved analysis |
| External services | DuckDNS, Cloudflare Turnstile, SMTP and optional Gemini | DNS, challenge validation, transactional email and support analysis |

### Why this design fits the demo

- **One host and Compose** keep the deployment understandable and limit idle infrastructure. DuckDNS and Caddy cover naming and HTTPS. A single target needs little traffic distribution, so a load balancer, Route 53 and orchestration through ECS or EKS would add operational work here.
- **Local files on EBS** fit the existing file storage service. The API controls downloads and Caddy has no KYC mount. Private [S3 Standard storage](https://docs.aws.amazon.com/AmazonS3/latest/userguide/DataDurability.html) would provide independent retention, scalable capacity and multi-zone durability. It would require a storage adapter and access policies.
- **PostgreSQL in Compose** shares the host and keeps setup reproducible. The operator owns maintenance and recovery. [RDS](https://docs.aws.amazon.com/AmazonRDS/latest/UserGuide/Welcome.html) could manage backups and patching and offer Multi-AZ availability if those needs grow.
- **Local builds** avoid publishing application images to a separate registry. [Amazon ECR](https://docs.aws.amazon.com/AmazonECR/latest/userguide/what-is-ecr.html) could store versioned CI images for deployment by immutable digest across multiple hosts. Today, builds consume EC2 memory and disk, and rebuilding a commit can pick up changed base images.

## Host and network checklist

The following values are **owner-reported**. Confirm them in EC2 instance details, the EBS volume settings and the host checks below.

| Resource | Demonstration configuration |
|---|---|
| Instance | `t3.small`, 2 vCPUs, 2 GiB RAM |
| Operating system | Ubuntu 24.04.5 LTS, 2 GiB swap |
| Storage | 20 GiB encrypted gp3 EBS |
| Source and name | GitHub `main`, `wealthflow-banking.duckdns.org` |

For a fresh host, use an Ubuntu x86-64 instance with a public IPv4 address, internet routing, an SSH key pair and sufficient free space for both builds and backups. Check **Delete on termination** for the volume holding Docker data. Have GitHub read access, DuckDNS control, a production Turnstile widget, SMTP credentials and a verified sender ready.

### Security group

Check all attached [security groups](https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/security-group-rules-reference.html). These are the intended IPv4 inbound rules. Verify the effective rules in AWS.

| TCP port | Source | Purpose |
|---|---|---|
| 22 | Administrator's current public IPv4 with `/32` | SSH and secure file transfer |
| 80 | `0.0.0.0/0` | HTTP redirect and certificate validation when applicable |
| 443 | `0.0.0.0/0` | Public HTTPS |
| 8080 and 5432 | No inbound rules | Internal API and database |

Allow outbound DNS, package and image downloads, HTTPS to certificate and API providers, and the selected SMTP port. Confirm that the two fixed Docker subnets in [compose.aws.yaml](compose.aws.yaml) do not overlap host routes, VPC networks or other Docker networks.

## First-time server setup

### Connect from Windows

In PowerShell, supply the actual key path and current public address. Verify the SSH host fingerprint using a trusted AWS console source before accepting it. Keep the private key on your laptop.

```powershell
$Key = Read-Host 'Full path to the EC2 .pem file'
$Server = Read-Host 'EC2 public IPv4 address'
ssh -i "$Key" "ubuntu@$Server"
```

The remaining server commands use **Bash on Ubuntu**. Run each block only after the previous one succeeds.

### Prepare Ubuntu and check capacity

```bash
cat /etc/os-release
nproc
free -h
swapon --show
df -h /
ip route
sudo apt-get update
sudo apt-get install -y ca-certificates curl git dnsutils nano
```

Apply outstanding Ubuntu security updates during a maintenance window. Reconnect after any required reboot.

### Add swap only on a fresh host without swap

The reported host already has swap. On a new ext4 root disk, check free space and `/etc/fstab` first. Swap helps with short build peaks. Sustained swapping will slow down the application.

```bash
if [ -z "$(swapon --noheadings --show)" ] && ! sudo test -e /swapfile &&
   ! grep -Eq '^[^#[:space:]]+[[:space:]]+[^[:space:]]+[[:space:]]+swap' /etc/fstab; then
  sudo install -m 600 /dev/null /swapfile &&
  sudo dd if=/dev/zero of=/swapfile bs=1M count=2048 status=progress &&
  sudo mkswap /swapfile &&
  sudo swapon /swapfile &&
  echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
fi
swapon --show
```

### Install Docker Engine and the Compose plugin

Skip installation on an existing Docker host. For fresh Ubuntu 24.04, use [Docker's Ubuntu repository](https://docs.docker.com/engine/install/ubuntu/). These commands use `sudo` for Docker access.

```bash
sudo install -d -m 0755 /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
sudo tee /etc/apt/sources.list.d/docker.sources >/dev/null <<EOF
Types: deb
URIs: https://download.docker.com/linux/ubuntu
Suites: noble
Components: stable
Architectures: $(dpkg --print-architecture)
Signed-By: /etc/apt/keyrings/docker.asc
EOF
sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo systemctl enable --now docker
sudo docker version
sudo docker compose version
sudo docker network ls
git --version
```

### Clone main and check DNS

```bash
git clone --branch main --single-branch https://github.com/Praveen16-afk/wealthflow.git "$HOME/wealthflow"
cd "$HOME/wealthflow"
git branch --show-current
git rev-parse HEAD
```

In DuckDNS, set the `wealthflow-banking` record to the instance's current public IPv4. For a separate deployment, use a hostname you control and leave the live record untouched. Confirm the A record matches EC2 and remove any stale AAAA record if the site lacks IPv6 connectivity.

```bash
dig +short A wealthflow-banking.duckdns.org
dig +short AAAA wealthflow-banking.duckdns.org
```

## Production settings

From the repository root, create the ignored file once from [.env.aws.example](.env.aws.example). Leave any existing file intact. Edit values privately, using single quotes for literal values containing `$` or `#`. Avoid printing a rendered Compose configuration or pasting secrets into shell commands.

```bash
umask 077
if [ ! -e .env.aws ]; then
  install -m 600 .env.aws.example .env.aws
fi
chmod 600 .env.aws
git check-ignore .env.aws
nano .env.aws
```

| Template entries | Value to supply |
|---|---|
| `SITE_HOST` | `wealthflow-banking.duckdns.org` or your own bare hostname, without scheme or path |
| `BIND_IP` | `0.0.0.0` for public IPv4 on EC2. Leaving this blank binds Caddy to loopback only. |
| `POSTGRES_PASSWORD`, `APP_DB_PASSWORD` | Separate `<random-64-hex>` values for the PostgreSQL administrator and application role |
| `JWT_SECRET`, `OTP_HASHING_SECRET` | Two more independent `<random-64-hex>` values for token signing and OTP hashing |
| `ADMIN_PASSWORD`, `SUPPORT_AGENT_PASSWORD` | Two unique `<strong-staff-password>` values with uppercase, lowercase, digits and symbols, at least eight characters |
| `SMTP_HOST`, `SMTP_PORT` | `<relay-host>` and `<port>`. The application defaults reference Brevo, but Compose requires explicit values. |
| `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_SENDER_EMAIL` | `<smtp-login>`, `<smtp-credential>` and `<verified-sender>` |
| `TURNSTILE_SITE_KEY`, `TURNSTILE_SECRET_KEY` | `<public-widget-key>` and its matching `<private-server-key>` |
| `GEMINI_API_KEY` | `<provider-key>` for Gemini. Leave empty for local guidance. |

Generate each 64-character hex value from 32 random bytes using a secure generator. Store a protected copy of the settings separately. The root file stays outside both build contexts. Anyone with privileged Docker access can inspect container environment variables.

**Turnstile.** Allow `SITE_HOST` in the widget settings. React sends a challenge token during registration and login. The [API](backend/WealthFlow.API/Modules/Identity/Services/TurnstileService.cs) checks the response, hostname and `register` or `login` action. Use real widget credentials in Production. Only the public site key enters the frontend build. Rebuild the frontend after changing it.

**Email.** [MailKit](backend/WealthFlow.API/Modules/Identity/Services/TransactionalEmail.cs) uses implicit TLS on port 465 and STARTTLS on other ports such as 587. Compose derives the welcome sign-in link from `SITE_HOST`. Verify delivery to a controlled inbox before demonstrating OTP flows.

**Gemini.** Staff request analysis from a ticket. The [assistant controller](backend/WealthFlow.API/Modules/AISupport/Controllers/AIAssistantController.cs) returns labeled local guidance if Gemini is unavailable. Review provider quotas and costs before using the optional key. Staff decide whether to send a draft.

## How the containers work

### Routing and access

- [Caddy](frontend/Caddyfile) handles [automatic HTTPS](https://caddyserver.com/docs/automatic-https), serves compiled assets and falls back to `index.html` for browser routes. It forwards `/api`, `/api/*` and `/health` to `backend:8080` over `web`. The [Axios client](frontend/src/api/axiosInstance.ts) defaults to the same origin under `/api`.
- Only Caddy publishes ports. The backend joins `web` and the internal `database` network. PostgreSQL connects only to `database`. [Program.cs](backend/WealthFlow.API/Program.cs) trusts one forwarded hop from the configured Caddy address. Keep that address and the known proxy setting aligned.
- The API runs as `app` in Production. It validates signed JWTs and applies role and ownership checks. [Rate limits](backend/WealthFlow.API/Configuration/VerificationConfiguration.cs) cover registration, login, verification and submission OTP requests. Scalar and OpenAPI are development-only, and Caddy returns 404 for their paths.

### Database initialization

On an **empty** PostgreSQL volume the image creates `wealthflow_demo`. The [initialization script](deploy/init-demo.sql) reads the application password from the environment and makes `wealthflow_app` the database owner. PostgreSQL 18 mounts the parent directory `/var/lib/postgresql`.

The API waits for PostgreSQL readiness. [Startup](backend/WealthFlow.API/Data/SeedData.cs) applies pending [EF Core migrations](backend/WealthFlow.API/Migrations), then seeds roles, missing staff users and products. A migration failure stops startup. Editing the environment file alone does not rotate existing database or staff passwords.

### Persistent data

| Volume | Path inside the container | Contents |
|---|---|---|
| `postgres_data` | `/var/lib/postgresql` | PostgreSQL cluster including application records |
| `kyc_data` | `/var/lib/wealthflow/kyc/files` | Private uploads under the mounted `kyc` directory |
| `protection_keys` | `/var/lib/wealthflow/keys/ring` | ASP.NET Core key ring under the mounted `keys` directory |
| `caddy_data` | `/data` | Certificate state and private keys |
| `caddy_config` | `/config` | Caddy runtime configuration |

[Document downloads](backend/WealthFlow.API/Modules/Documents/Services/DocumentService.cs) match the application and document IDs and require the authenticated owner or an administrator. Support access alone grants no file access. Customers can remove uploads while the application is a draft. The backend image creates private directories owned by `app` with mode `0700`.

ASP.NET Core persists its `WealthFlow` key ring separately. [Profile protection](backend/WealthFlow.API/Modules/Banking/Services/ProfileService.cs) uses it for Aadhaar and PAN. Losing these keys can make restored values unreadable. Verify EBS encryption for the volume holding Docker data and restrict access to the key files and backups.

> [!WARNING]
> Named volumes survive ordinary container recreation. Never run `docker compose down -v` on this deployment. The [volume removal option](https://docs.docker.com/reference/cli/docker/compose/down/) can delete the database, documents, key ring and Caddy state. A volume on the same server is not an independent backup.

## Build and launch

**At the start of each SSH session**, enter the repository and define this Bash shortcut. It explicitly selects the AWS project files. Plain `docker compose` would pick up the local development configuration.

```bash
cd "$HOME/wealthflow"
dc() { sudo docker compose --env-file .env.aws -f compose.aws.yaml "$@"; }
dc config --quiet
```

Fix any validation errors before proceeding. Validation checks Compose syntax and required substitutions. Credentials and provider connectivity need functional checks. Build sequentially to reduce peak memory on this host.

```bash
dc pull postgres &&
dc build backend &&
dc build frontend &&
dc up -d --wait
dc ps
```

## Verify the deployment

These are recommended checks. Set `site` to the hostname being verified. PostgreSQL readiness can precede API migrations, so allow startup to finish before interpreting a proxy error.

```bash
site=wealthflow-banking.duckdns.org
curl -I "http://$site/"
curl -fsSI "https://$site/"
curl -fsS "https://$site/health"
curl -sS -o /dev/null -w '%{http_code}\n' "https://$site/scalar/v1"
curl -sS -o /dev/null -w '%{http_code}\n' "https://$site/openapi/v1.json"
dc exec -T backend sh -c 'id && test -w /var/lib/wealthflow/kyc/files && test -w /var/lib/wealthflow/keys/ring'
```

Expect a redirect to HTTPS, a valid certificate, a successful homepage response and `200` with `Healthy` for `/health`. A failed database connectivity check returns `503`. Both documentation paths should return `404`. Repeat the public URL checks from outside the host.

| Test with synthetic data | Expected outcome |
|---|---|
| Register, complete Turnstile, verify email and sign in | OTP arrives in the test inbox and the correct portal opens |
| Create a profile, upload a sample file and confirm submission with OTP | Submitted details and uploads become read-only |
| Review as admin and record a decision | Authorized download works, the customer sees the status and receives the configured notifications |
| Open a support ticket and request analysis as staff | Review the summary, reply, sentiment and next actions or clearly labeled local guidance. Closing preserves read-only history. |
| Recheck after a planned redeployment | Existing accounts, protected profile fields, historical tickets and permitted downloads still work |

## Monitor and troubleshoot

Use the `dc` shortcut from [Build and launch](#build-and-launch). Docker's local log driver rotates up to three 10 MB files per service. Treat logs as private and redact identifiers before sharing.

```bash
dc ps -a
dc logs --tail=80 backend frontend postgres
sudo docker stats --no-stream
free -h
swapon --show
df -h /
sudo docker system df
findmnt -T "$(sudo docker info --format '{{.DockerRootDir}}')"
```

Match the backing disk to its EBS volume in AWS. Check CPU credits, available memory and free disk before builds. Use `dc logs -f --tail=30 backend` to follow startup.

| Symptom | Check first |
|---|---|
| Timeout or certificate error | Current A record, stale AAAA record, public `BIND_IP`, TCP 80/443, port conflicts and Caddy logs |
| 502 or redirect loop | Backend startup logs, `web` connectivity and the Caddy address trusted by the API |
| Database login failure or 503 | PostgreSQL health and logs, existing role password and selected project volumes. Preserve the current data. |
| CAPTCHA or email failure | Widget hostname, key pair, rebuilt frontend, SMTP authentication, verified sender and outbound TLS port |
| Only local guidance appears | Gemini key, model access, provider quota and outbound HTTPS |
| Missing documents or unreadable fields | Correct project, volume mounts, file ownership and the matching key ring. Stop writes before recovery. |
| Build killed or no disk space | Check RAM, swap, disk and Docker usage. Build one image at a time. Avoid volume pruning. |

## Update and redeploy

[GitHub Actions](.github/workflows/ci.yml) checks pushes and pull requests targeting `development` and `main`. It runs frontend linting, type checking and a production build, plus backend restore and Release build. It contains no automated tests or deployment step. Pushing a commit leaves the running host unchanged.

Review CI and pending migrations. Take a [backup](#backup-and-recovery) first. Use a clean `main` checkout and the same `.env.aws`, Compose project and volumes.

```bash
git status --short --branch
git rev-parse HEAD
test "$(git branch --show-current)" = main &&
test -z "$(git status --porcelain)" &&
git pull --ff-only origin main &&
dc config --quiet &&
dc build backend &&
dc build frontend &&
dc up -d --wait &&
git rev-parse HEAD
```

Repeat the checks above. Review database image updates separately. If deployment fails after a migration, confirm schema compatibility before reverting application code. A Git checkout cannot reverse a database change.

## Backup and recovery

### Capture one consistent set

Schedule a brief outage and confirm space on the encrypted disk. Start with all three services running and the checkout at the deployed revision. This block stops the frontend and API to prevent writes, leaves PostgreSQL running for a logical dump and [mounts the other four volumes read-only](https://docs.docker.com/reference/cli/docker/container/run/#mount-volumes-from-container---volumes-from) for archiving. The temporary helper uses the existing PostgreSQL image and has no network.

```bash
(
  set -eu
  umask 077
  b="$HOME/wealthflow-$(date -u +%Y%m%dT%H%M%SZ)"
  mkdir "$b"
  git rev-parse HEAD > "$b/revision"
  trap 'dc start backend frontend' EXIT
  dc stop frontend backend
  dc exec -T postgres pg_dump -U wealthflow_app -d wealthflow_demo -Fc > "$b/database.dump"
  sudo docker run --rm --network none --entrypoint tar \
    --volumes-from "$(dc ps -aq backend):ro" --volumes-from "$(dc ps -aq frontend):ro" \
    postgres:18 -C / -cpf - var/lib/wealthflow/kyc var/lib/wealthflow/keys data config > "$b/state.tar"
  dc exec -T postgres pg_restore --list < "$b/database.dump" > /dev/null
  tar -tf "$b/state.tar" > /dev/null
  (cd "$b" && sha256sum revision database.dump state.tar > SHA256SUMS)
  echo "$b"
)
dc ps
```

Check service health even if the backup failed. Use `dc start backend frontend` if interrupted. Copy the completed directory off the instance to access-controlled encrypted storage. Keep the matching `.env.aws` separately in a secure credential store. The archive contains private files and keys.

From Windows PowerShell, reuse `$Key` and `$Server` from the SSH step. Choose an encrypted destination outside the Git checkout.

```powershell
$Backup = Read-Host 'Backup folder name printed by the server, without its parent path'
$Destination = Read-Host 'Existing encrypted local backup directory'
scp -r -i "$Key" "ubuntu@${Server}:/home/ubuntu/$Backup" "$Destination"
```

### Restore to a fresh, isolated host

Use a trusted backup and an **empty replacement host**. Never extract over live volumes. Keep public access blocked, leave DNS unchanged and restrict outbound integrations during rehearsal. Transfer the set back from Windows using the replacement host's verified key and address.

```powershell
$RestoreKey = Read-Host 'Replacement host key path'
$RestoreServer = Read-Host 'Replacement host public IPv4'
scp -r -i "$RestoreKey" (Join-Path $Destination $Backup) "ubuntu@${RestoreServer}:/home/ubuntu/"
```

On the replacement host, prepare Docker and clone the repository. Restore the matching `.env.aws` privately with mode `600` and set `BIND_IP` to loopback during rehearsal. Define `dc` as above. Confirm no existing WealthFlow volumes or containers are present before continuing.

```bash
sudo docker volume ls --filter label=com.docker.compose.project=wealthflow-demo
dc ps -a
```

The fresh database must initialize its roles **before** the dump is loaded. Create the other containers without starting them so the key ring and files are in place before the API can migrate or seed data.

```bash
(
  set -eu
  read -rp 'Backup folder name under your home directory: ' folder
  b="$HOME/$folder"
  (cd "$b" && sha256sum -c SHA256SUMS)
  if [ -n "$(sudo docker volume ls -q --filter label=com.docker.compose.project=wealthflow-demo)" ]; then
    echo 'Existing deployment volumes detected. Restore requires a fresh host.' >&2
    exit 1
  fi
  git switch --detach "$(cat "$b/revision")"
  dc config --quiet
  dc pull postgres
  dc build backend
  dc build frontend
  dc up -d --wait postgres
  dc create --no-recreate backend frontend
  dc exec -T postgres pg_restore -U wealthflow_app -d wealthflow_demo \
    --no-owner --no-privileges --single-transaction < "$b/database.dump"
  sudo docker run --rm -i --network none --entrypoint tar \
    --volumes-from "$(dc ps -aq backend)" --volumes-from "$(dc ps -aq frontend)" \
    postgres:18 -C / --numeric-owner -xpf - < "$b/state.tar"
  dc up -d --wait
)
```

On any error, stop and investigate before retrying on a clean target. For a loopback check, run `curl -fsS --resolve wealthflow-banking.duckdns.org:443:127.0.0.1 https://wealthflow-banking.duckdns.org/health` with a valid restored certificate. Check existing records, masked identifiers, file downloads and permissions before cutover. Reconcile the restored commit with `main` before the next update. Checksums and archive listings alone cannot establish recoverability.

## AWS lifecycle and costs

- **Reboot** preserves attached EBS data. Docker starts at boot with the setup above. Services use `unless-stopped`, so manually stopped containers may need starting. Check `dc ps` and HTTPS.
- **[Stop and start](https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/Stop_Start.html)** makes the demo unavailable while stopped. EBS persists, but an automatically assigned public IPv4 can change. Update DuckDNS and SSH targets, then repeat verification.
- **[Termination](https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/terminating-instances.html)** can permanently remove EBS volumes flagged for deletion, including every local Docker volume and on-host backup.
- Review AWS Billing for compute, [T3 CPU credits](https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/burstable-performance-instances-unlimited-mode.html), [public IPv4](https://aws.amazon.com/vpc/pricing/), data transfer and [EBS storage](https://aws.amazon.com/ebs/pricing/). Retained disks and snapshots can incur costs while compute is stopped. Check current credits, account limits and external provider quotas separately. Free usage is not guaranteed.

## Deployment summary

[WealthFlow](https://wealthflow-banking.duckdns.org) has one public entry point, an internal API and database and five persistent volumes. The single host is a shared failure point. The most useful next steps are to rehearse recovery, track resource use during reviews and automate encrypted off-host backups if the demo needs longer retention.

# SailNexus Local Server Deployment Guide

Deploy SailNexus on a home server (example: server.example.internal) with CI/CD via GHCR + Watchtower and Cloudflare Tunnel for external access.

**What you get:**
- Application accessible at your domain (example: https://sailboatnexus.com)
- CI/CD: push to GitHub, server pulls new image in ~60s
- No ports exposed to the internet
- SSL/TLS via Cloudflare
- LLM runtime managed in-stack — `ManagedLlmOrchestrator` spawns
  llama-server containers on the `sailnexus-llm` Docker network on
  demand (see [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md)). External
  OpenAI-compatible servers (the fleet gate, etc.) and cloud providers
  (OpenAI, Anthropic, Azure) work alongside via `LlmServer` /
  `LlmProvider` rows ([LLM_RUNTIME.md](./LLM_RUNTIME.md)).
- All data stays on your local server

**CI/CD Flow:**
```
Developer → Push to GitHub → GitHub Actions builds images → GHCR
                                                              ↓
                              Watchtower polls every 60s ← GHCR
                                      ↓
                              Auto-deploys new version
```

**Architecture:**
```
Internet → Cloudflare Edge → Cloudflare Tunnel → Your Server (server.example.internal)
                                                      │
                                                      ├── Backend (ASP.NET + Svelte)
                                                      ├── Scraper (Python)
                                                      ├── SQL Server
                                                      ├── Redis
                                                      ├── Qdrant
                                                      ├── FlareSolverr
                                                      ├── Watchtower (auto-updates)
                                                      └── Managed llama-server instances
                                                          (spawned on sailnexus-llm network)
```

---

## Prerequisites

- [ ] Server (e.g. server.example.internal) with Ubuntu/Debian (8GB+ RAM recommended)
- [ ] Local LLM server already running on the server
- [ ] Domain `sailboatnexus.com` registered on Cloudflare
- [ ] GitHub account with repository access

---

## Step 1: Configure Cloudflare Tunnel (5 minutes)

### 1.1 Create the Tunnel

1. Go to [Cloudflare Zero Trust Dashboard](https://one.dash.cloudflare.com/)
2. Navigate to: **Networks** → **Tunnels**
3. Click **Create a tunnel**
4. Choose **Cloudflared** (recommended)
5. Name it: `sailnexus-tunnel`
6. Click **Save tunnel**

### 1.2 Get Your Tunnel Token

After creating the tunnel, you'll see a page with installation instructions.

**IMPORTANT:** Copy the token shown. It looks like:
```
eyJhIjoiNjE2N2...very-long-string...
```

Save this token - you'll put it in your **secrets `.env`** file.

### 1.3 Configure Public Hostname

Still on the tunnel configuration page:

1. Click **Public Hostname** tab
2. Click **Add a public hostname**
3. Fill in:
   - **Subdomain:** (leave empty for root domain)
   - **Domain:** `sailboatnexus.com`
   - **Type:** `HTTP`
   - **URL:** `backend:80`
4. Click **Save hostname**

5. (Optional) Add another hostname for `www`:
   - **Subdomain:** `www`
   - **Domain:** `sailboatnexus.com`
   - **Type:** `HTTP`
   - **URL:** `backend:80`

### 1.4 Verify DNS

Go to **DNS** → **Records** for sailboatnexus.com. You should see:
- `sailboatnexus.com` → CNAME → `<tunnel-id>.cfargotunnel.com` (proxied)

---

## Step 2: Prepare the Server (10 minutes)

### 2.1 SSH into your server

```bash
ssh your-username@server.example.internal
```

### 2.2 Run the server setup script

If this is a fresh server, run the setup script first:

```bash
# Download and run setup
curl -sSL https://raw.githubusercontent.com/YOUR_USERNAME/sailboatnexus/main/scripts/local-deploy/setup-server.sh | sudo bash
```

**Important:** Log out and back in after setup for Docker group permissions.

### 2.3 Clone the repository (one time only)

```bash
# Create app directory
sudo mkdir -p /opt/sailnexus
sudo chown $USER:$USER /opt/sailnexus
cd /opt/sailnexus

# Clone repo (only needed once for scripts and .env)
git clone https://github.com/YOUR_USERNAME/sailboatnexus.git .
```

---

## Step 3: Run Initial Setup (5 minutes)

The `initial-setup.sh` script handles everything:
- Generates secure passwords
- Configures GitHub Container Registry access
- Sets up Cloudflare Tunnel token

```bash
cd /opt/sailnexus
chmod +x scripts/local-deploy/*.sh
./scripts/local-deploy/initial-setup.sh
```

The script will prompt you for:
1. **GitHub username** - for pulling images from GHCR
2. **GitHub PAT** - Personal Access Token with `read:packages` scope
3. **Cloudflare Tunnel Token** - from Step 1.2

### Creating a GitHub Personal Access Token

1. Go to https://github.com/settings/tokens/new
2. Give it a name like "SailNexus Server"
3. Select scope: **read:packages**
4. Click **Generate token**
5. Copy and save the token (you won't see it again)

---

## Step 4: Deploy! (2 minutes)

### 4.1 Start all services

```bash
docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d
```

Note:

- **Secrets** go in `.env` (generated by `scripts/local-deploy/generate-secrets.sh`).
- **Non-secret compose variables** (like `GITHUB_USERNAME`) go in `config/local-deploy.env`.
- Non-secret runtime configuration (URLs/models/tuning) is **seeded in the database** and editable in the admin UI.

### 4.2 Watch the logs

```bash
docker compose -f docker-compose.local.yml logs -f
```

### 4.3 Verify everything is running

```bash
docker compose -f docker-compose.local.yml ps
```

You should see all services running:
```
NAME                        STATUS
sailnexus-watchtower        Up
sailnexus-backend       Up (healthy)
sailnexus-scraper       Up (healthy)
sailnexus-sqlserver     Up (healthy)
sailnexus-redis         Up (healthy)
sailnexus-qdrant        Up (healthy)
sailnexus-flaresolverr  Up (healthy)
sailnexus-tunnel        Up
```

---

## Step 5: Access Your Site!

Open in your browser: **https://sailboatnexus.com**

You should see the SailNexus application!

---

## How CI/CD Works

After initial setup, you never need to manually deploy again!

### Automatic Deployment Flow

1. **You push code to GitHub** (main branch)
2. **GitHub Actions** automatically builds Docker images
3. **Images are pushed** to GitHub Container Registry (GHCR)
4. **Watchtower** (running on your server) checks for new images every 60 seconds
5. **New containers are deployed** with zero downtime

### Trigger Manual Deployment

Go to your GitHub repository → Actions → "Build and Deploy to Local Server" → Run workflow

---

## Troubleshooting

### Site not loading?

1. **Check tunnel status:**
   ```bash
   docker logs sailnexus-tunnel
   ```
   Should show: `Connection established`

2. **Check backend health:**
   ```bash
   docker logs sailnexus-backend
   ```

3. **Verify Cloudflare DNS:**
   - Go to Cloudflare dashboard → DNS
   - Ensure CNAME records exist for your domain

### Images not updating?

1. **Check Watchtower logs:**
   ```bash
   docker logs sailnexus-watchtower
   ```

2. **Verify GHCR authentication:**
   ```bash
   docker pull ghcr.io/YOUR_USERNAME/sailnexus-backend:latest
   ```

3. **Check GitHub Actions:**
   - Go to GitHub → Actions tab
   - Ensure builds are succeeding

### Database connection errors?

```bash
# Check SQL Server is healthy
docker logs sailnexus-sqlserver

# Restart SQL Server if needed
docker compose -f docker-compose.local.yml restart sqlserver

# Wait 60 seconds, then restart backend
docker compose -f docker-compose.local.yml restart backend
```

### Local LLM server not working?

Generation goes through the LLM gateway (`Llm__LocalServer__Url`, from `LLM_GATE_URL`,
default `http://llm-gate.example.internal:1236`, model `fleet-default`); embeddings go
direct to the embedding server (`Llm__EmbeddingServer__Url`, from `LLM_EMBED_URL`, default
`http://llm-embed.example.internal:1234`). Verify both answer:

```bash
curl -s http://llm-gate.example.internal:1236/v1/models   # gate catalogue (fleet-default listed)
curl -s http://llm-embed.example.internal:1234/v1/models   # embedding node (text-embedding-*)
```

---

## Common Commands

```bash
# View all logs
docker compose -f docker-compose.local.yml logs -f

# View specific service logs
docker compose -f docker-compose.local.yml logs -f backend

# View Watchtower activity
docker logs sailnexus-watchtower

# Restart a service
docker compose -f docker-compose.local.yml restart backend

# Stop everything
docker compose -f docker-compose.local.yml down

# Start everything
docker compose -f docker-compose.local.yml up -d

# Force pull latest images manually
docker compose -f docker-compose.local.yml pull
docker compose -f docker-compose.local.yml up -d

# Create database backup
./scripts/local-deploy/backup.sh

# Check disk usage
docker system df

# Clean up old images
docker system prune -a
```

---

## Security Checklist

- [x] No ports exposed on firewall (only SSH)
- [x] All traffic through Cloudflare Tunnel (encrypted)
- [x] Strong auto-generated passwords
- [x] Fail2ban protecting SSH
- [x] Automatic security updates enabled
- [x] Isolated Docker networks
- [x] GHCR authentication via PAT
- [x] Watchtower for automatic security patches

---

## Backup & Restore

### Create backup
```bash
./scripts/local-deploy/backup.sh
```
Backups are stored in `/opt/sailnexus/backups/`

### Restore from backup
```bash
./scripts/local-deploy/restore.sh backups/sailnexus-backup-2024-01-15.tar.gz
```

---

## Resource Usage

Expected resource consumption on your server:

| Service | Memory | CPU |
|---------|--------|-----|
| Backend | 1-1.5 GB | Low |
| Scraper | 1-2 GB | Medium (during scraping) |
| SQL Server | 1-2 GB | Low |
| Redis | 256 MB | Very Low |
| Qdrant | 512 MB - 1 GB | Low |
| FlareSolverr | 512 MB - 1 GB | Medium (during bypass) |
| Cloudflared | 64 MB | Very Low |
| Watchtower | 32 MB | Very Low |
| **Total** | **~6-8 GB** | **Moderate** |

Plus your existing local LLM server instance.

---

## Need Help?

1. Check the logs: `docker compose -f docker-compose.local.yml logs`
2. Check Watchtower: `docker logs sailnexus-watchtower`
3. Check GitHub Actions for build failures
4. Check Cloudflare Tunnel status in the dashboard
5. Verify DNS is pointing to Cloudflare
6. Ensure your server has enough RAM and disk space

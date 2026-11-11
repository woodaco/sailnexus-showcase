# SailNexus deployment guide

Two supported modes:

- **Dev** — **everything in Docker Compose** via `./scripts/dev.sh`.
  Backend runs under `dotnet watch` inside its container with the
  source tree mounted, so editor saves trigger hot-reload inside
  Docker. No host-side `dotnet run`. See
  [CLAUDE.md](../CLAUDE.md#development) for the full command
  reference and [ONBOARDING.md](./ONBOARDING.md) for the smoke-test
  walkthrough.
- **Prod (home-server / BFG)** — everything, *including a dedicated
  SQL Server container*, runs in `docker-compose.local.yml` behind a
  Cloudflare Tunnel with auto-update via Watchtower. Fully
  self-contained — one `docker compose up -d` and the complete stack
  (SQL + Redis + Qdrant + FlareSolverr + backend + scraper + tunnel
  + watchtower) is live. Does NOT share SQL with anything else —
  isolated on an internal network.

## Prerequisites

| Requirement | Dev | Prod |
| --- | --- | --- |
| Docker Engine ≥ 24 | ✓ | ✓ |
| Docker Compose v2 | ✓ | ✓ |
| .NET 9 SDK | ✓ | — |
| Node.js 20+ (frontend) | ✓ | — |
| `nvidia-container-toolkit` (only if running CUDA managed LLM instances) | optional | optional |
| Cloudflare account + domain | — | ✓ |

**GPU passthrough check:**
```
docker info | grep -i runtime
```
should list `nvidia` alongside `runc`. If missing and you plan to run CUDA variants: `sudo apt install nvidia-container-toolkit && sudo systemctl restart docker`. The app logs a clear WARN at startup if CUDA instances are configured but the runtime isn't present — no silent failure.

## Dev mode

```bash
# One-time: set SQL_PASSWORD / REDIS_PASSWORD / JWT_SECRET_KEY in .env
cp config/secrets.env.template .env && $EDITOR .env

# Full stack up (build images on first run, attach to logs)
./scripts/dev.sh up

# Frontend dev server (host-side; only TypeScript/Svelte, not .NET)
cd frontend && npm install && npm run dev
```

`docker-compose.yml` brings up SQL Server 2022, Redis, Qdrant,
FlareSolverr, the backend (under `dotnet watch`), and the Python
scraper. Every service binds to `127.0.0.1:<port>` only —
nothing is LAN-reachable. The backend container mounts the source
tree so editor saves trigger hot-reload inside Docker.

Stack mutex: only one of `sailnexus` (dev), `sailnexus-test`
(integration), `sailnexus-e2e` (E2E) runs at a time. Always use
`./scripts/dev.sh`, `./scripts/test-stack.sh`, `./scripts/e2e-stack.sh`
— never `docker compose -p sailnexus … up` directly. See
[TESTING.md](./TESTING.md) and
[CLAUDE.md](../CLAUDE.md#stack-mutex--only-one-compose-stack-at-a-time).

Managed llama-server containers spawned by `ManagedLlmOrchestrator`
join the `sailnexus-llm` external Docker network. The backend
container mounts `/var/run/docker.sock` so it can spawn them. They
are reached by container DNS and publish no host port unless
`ManagedLlm__PublishHostPort=true` (then an ephemeral port on
`ManagedLlm__HostBindAddress`, default `127.0.0.1`). See
[MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md).

Stop the stack with `./scripts/dev.sh stop` (containers, retain
volumes) or `./scripts/dev.sh down` (containers gone, volumes
kept). `./scripts/dev.sh reset` wipes volumes (DB, models, NuGet
cache) — confirmation required.

## Integration-test mode

```bash
./scripts/test-stack.sh test
```

The wrapper rebuilds the backend container, brings up the
`sailnexus-test` compose project (Python scraper in
`PYTHON_TEST_MODE=true`, no backend dependency), runs the
integration suite, and tears down. Mutex-guarded so it can't
collide with `sailnexus` (dev) or `sailnexus-e2e` (E2E).

Most .NET integration tests use an in-process
`TestWebApplicationFactory` (in-memory SQLite + mocked externals)
and don't need the stack — see [TESTING.md](./TESTING.md).

## Prod (home-server) mode

Full flow (already automated by the scripts under `scripts/local-deploy/`):

```bash
# 1. Initial setup — generate secrets, pull images, bring stack up
./scripts/local-deploy/initial-setup.sh

# 2. Everyday deploys (pull, restart changed services)
./scripts/local-deploy/deploy.sh

# 3. Backup / restore
./scripts/local-deploy/backup.sh
./scripts/local-deploy/restore.sh <snapshot-name>

# 4. Health check
./scripts/local-deploy/health-check.sh
```

The stack includes:
- **backend** — ASP.NET Core API + SignalR hubs
- **scraper** — Python FastAPI scraper
- **sqlserver** — SQL Server 2022 (Express license in prod)
- **redis** — cache + session store
- **qdrant** — vector DB
- **flaresolverr** — Cloudflare challenge solver
- **cloudflared** — tunnel for external access (no inbound ports)
- **watchtower** — polls GHCR every 300s, rolls updated images

Managed llama-server instances the backend spawns at runtime:
- Join `sailnexus-llm` network (backend reaches them by DNS name)
- Mount `llm-models` volume read-only for GGUFs
- Bind host port to `127.0.0.1` by default (see `ManagedLlm__HostBindAddress`)
- Enforce `--api-key` for authenticated `/v1/*` access (Python router sends Bearer token automatically)
- Are labeled `com.docker.compose.project=sailnexus` so they appear in `docker compose ps`

## Environment files

| File | Purpose |
| --- | --- |
| `.env` | User secrets: `SQL_PASSWORD`, `REDIS_PASSWORD`, `JWT_SECRET_KEY`, `STRIPE_*`, `SENDGRID_API_KEY`, etc. Generated by `generate-secrets.sh`. Never commit. |
| `config/local-deploy.env` | Deploy-specific knobs: `CLOUDFLARE_TUNNEL_TOKEN`, `GITHUB_USERNAME`, `GITHUB_PAT`, `ADMIN_EMAIL`, `ADMIN_PASSWORD`. Committed template; operator fills in. |

## Backup-critical volumes

| Volume | Why |
| --- | --- |
| `sqlserver-data` | Primary database. |
| `sqlserver-backup` | SQL Server native backup target. |
| `dataprotection-keys` | **Critical** — encrypts `LlmServer.ApiKey`, `DockerEngine.TlsClientKeyPem`, cookie keys. Lose these → encrypted rows become unreadable. Back up or persist the dir across rebuilds. |
| `llm-models` | Multi-GB GGUF files. Lose → re-downloads (slow, not destructive). |
| `qdrant-data` | Vector embeddings. Lose → re-index (slow). |
| `redis-data` | Session cache. Lose → users re-login. |

## Troubleshooting

**Backend boots but managed LLM instances stuck `Failed`**: check `docker ps -a` for `sailnexus-llama-*` containers. If they exist but aren't running, look at their logs (`docker logs <id>`). Common cause: CUDA instance without nvidia-container-toolkit — the startup log's preflight WARN tells you.

**"GPU probe exited 1"**: your Docker daemon doesn't have the nvidia runtime. Install the toolkit and restart dockerd (see Prerequisites).

**Admin UI shows "Degraded" on a server that clearly works**: as of plan Addendum 7 K3, the backend ignores incoming `HealthStatus` values from Python — the 30s backend-side `/v1/models` probe is authoritative. If you still see stuck Degraded, the server probably actually failed the backend's last ping (check the log for `LLM Server Health Monitor`).

**`FieldEncryption has not been initialized`**: Addendum 7 K1 moved Init to pre-Build. If you see this warning, you're on an older build — `git pull` and rebuild. Any rows written with the broken version hold plaintext and must be re-saved post-fix.

**Managed LLM endpoints return 401 Unauthorized from `curl`**: they require `Authorization: Bearer <api-key>`. The router sends it automatically; manual testing needs the key from the one-time reveal modal. Rotate via the instance detail drawer → Rotate API Key.

**`docker compose ps` doesn't show spawned llama-server containers** (pre-K6a build): they were missing the compose project label. Upgrade; existing stray containers can be cleaned with `docker ps -a --filter label=com.sailnexus.managed=true` + `docker rm -f <ids>`.

## Security checklist before going live

- [ ] `dataprotection-keys` volume persisted somewhere backed up (see Backup-critical volumes).
- [ ] `SQL_PASSWORD`, `REDIS_PASSWORD`, `JWT_SECRET_KEY` all ≥ 32 chars and unique (generate-secrets.sh does this).
- [ ] `ADMIN_EMAIL` / `ADMIN_PASSWORD` changed from defaults.
- [ ] Cloudflare Tunnel is the ONLY inbound path. No router port-forwards.
- [ ] `ManagedLlm__HostBindAddress=127.0.0.1` (default). Only flip to `0.0.0.0` if you want LAN access AND you accept that the `--api-key` Bearer token is the sole authentication boundary.
- [ ] Custom URL model downloads refuse HTTP and private IPs (enforced by code — don't disable). Required SHA256 on every URL import.
- [ ] TLS revocation check enabled for remote Docker engines (default Online mode; falls back gracefully when OCSP is unreachable).

# Managed LLM Runtime

SailNexus can spawn and supervise llama-server containers directly from the admin UI.
Each managed instance automatically registers as an `LlmServer` so the existing
router/failover logic picks it up. External providers (the fleet gate, OpenAI, Anthropic,
Azure) keep working unchanged — managed instances sit alongside them.

## Prerequisites

1. **Docker Engine** reachable from the SailNexus backend.
   - Linux: `/var/run/docker.sock` (default)
   - Windows: `npipe://./pipe/docker_engine` (set via `ManagedLlm:DockerNamedPipe`)
2. **Permissions**: the user the backend runs as needs access to the Docker socket
   (member of the `docker` group on Linux).
3. **GPU (optional)**: NVIDIA Container Toolkit installed on the host if you want
   CUDA variants. Quick check: `docker run --rm --gpus all nvidia/cuda:12.4.1-base-ubuntu22.04 nvidia-smi`.
4. **Disk space**: plan ~5–15 GB per Q4_K_M text model and ~0.2–1 GB per embedding model.

## Configuration

`appsettings.json` → `ManagedLlm` section:

| Key | Default | Notes |
|-----|---------|-------|
| `Enabled` | `true` | Master kill-switch. |
| `DockerSocketPath` | `/var/run/docker.sock` | Linux unix socket. |
| `DockerNamedPipe` | `null` | Windows named-pipe override. |
| `ModelsPathOnBackend` | `/models` | Where GGUF files live as seen by backend. For native `dotnet run` dev, point at a local absolute path. |
| `ModelsVolumeName` | `llm-models` | Docker volume mounted read-only into spawned containers. |
| `LlmNetworkName` | `sailnexus-llm` | Network spawned containers attach to. |
| `CpuImage` | `ghcr.io/ggml-org/llama.cpp:server` | CPU-only image. |
| `CudaImage` | `ghcr.io/ggml-org/llama.cpp:server-cuda` | NVIDIA GPU image. |
| `HostPortRangeStart` / `HostPortRangeEnd` | `8100` / `8199` | Per-database pool for `ManagedLlmInstance.HostPort`. Unique within one stack's DB only, so it is **not** published on the host. |
| `PublishHostPort` | `false` | Opt-in: publish each instance's 8080 on `HostBindAddress` at a Docker-assigned ephemeral port (logged at start) for curl / llama-cli debugging. Nothing in the product uses it — probes and routing go over container DNS. |
| `HostBindAddress` | `127.0.0.1` | Interface an opted-in publish binds to. |
| `ReconcilerIntervalSeconds` | `30` | How often DB state is reconciled against Docker reality. |
| `ContainerNamePrefix` | `sailnexus-llama` | Each instance becomes `{Prefix}-{StackId}-{Id}-{Name}`. |
| `ComposeProjectLabel` | `sailnexus` | Compose project the spawned containers group under; also the default stack id. |
| `StackId` | *(blank → `ComposeProjectLabel`)* | Owning stack of spawned containers: part of the name and the `com.sailnexus.stack` label. |

### Several stacks, one Docker daemon

Dev (`sailnexus`), integration (`sailnexus-test`) and every E2E shard
(`sailnexus-e2e-N`) share one daemon and the `sailnexus-llm` network, and
each has its own database whose managed instance ids start at 1. Container
identity is therefore stack-scoped: the name carries the stack id
(`sailnexus-llama-sailnexus-e2e-2-1-qwen-text`) and so does the
`com.sailnexus.stack` label. The reconciler only adopts, prunes or
force-removes containers carrying its own stack id — another stack's
instance #1 is invisible to it. Containers spawned before stack scoping
(no stack label) are matched on their compose-project label, which was
always written per stack. No host port is published by default, so there
is nothing left for two stacks to fight over.

In `docker-compose.local.yml` the backend container already has the socket mount
and `llm-models` volume wired up. Native `dotnet run` talks to the local Docker
socket directly — no change to your dev workflow beyond ensuring Docker Desktop
(or the daemon) is running.

## Using it

1. **Admin → AI Configuration → Models** tab.
   - Browse the curated catalog (Qwen, Llama 3.x, Nomic Embed, BGE, …).
   - Click "Download" on what you want. A SignalR-backed progress bar tracks the stream.
   - Or click "Custom URL" to pull a specific HuggingFace GGUF.
   - Optional SHA256 field — when filled in, the download is hash-verified before atomic-rename.

2. **Admin → AI Configuration → Runtime** tab.
   - Click "New instance", pick a downloaded model, set variant (CPU/CUDA), capabilities,
     context size, `-np` parallel slots, GPU layers, resource limits.
   - Preview shows the exact `llama-server` command that will be exec'd.
   - Save → container is created, started, waited on for `/v1/models`, then marked Running.

3. **Admin → AI Configuration → Local Servers** tab.
   - Each managed instance auto-appears as a row tagged `managed,local`.
   - Visit **Model Type Routes** to slot it into the Embedding / TextGeneration /
     Vision / ToolCalling chain at the priority you want. Existing BYO servers
     (the fleet gate, cloud providers) keep their spots.

## GPU support

For CUDA variants:
- Host must have NVIDIA drivers + `nvidia-container-toolkit`.
- Set "Runtime variant" to CUDA in the create dialog.
- `--n-gpu-layers` controls how many transformer layers load onto the GPU. `99`
  = all layers, `0` = pure CPU. For 7B Q4_K_M, `35–41` is typical on 8GB VRAM.
- Optional "Main GPU index" pins the instance to a specific GPU (for multi-GPU boxes).
- A CPU-only embedding instance and a CUDA text-gen instance can run side-by-side
  without GPU contention — that's the point.

## Lifecycle & recovery

- **Reconciler** (runs every 30s) reads `docker ps` and reconciles DB state.
  Containers that crashed out-of-band are marked `Crashed`. The admin UI is updated
  live via SignalR.
- **Restart count** increments every time you click Restart (manual) — it does *not*
  count reconciler-detected crashes (those surface as a status badge with the error).
- **Orphan containers** (this stack's label, no DB row) are removed. Containers
  belonging to another stack are never touched.
- **Volume persistence**: `llm-models` is a named volume. Recreating the backend
  container does not lose downloaded models.

## Shipping to customers

The managed runtime is designed to turn "install llama-server + download GGUFs +
craft CLI flags" into "open admin UI, click download, click create." When you ship:

- Pre-seed a curated catalog entry for the primary text model + embedding model
  your product targets. Customers click through and the right thing happens.
- Document the Docker socket mount in your deployment guide (we already do this
  in `docker-compose.local.yml`).
- For self-hosted customers without GPU: ship CPU-only variants of everything.
  Nomic Embed Q8 runs respectably on a modern CPU with 2–4 parallel slots.

## Troubleshooting

**Banner says "Managed LLM runtime is unavailable"**
- Check the backend logs for `Docker client init failed` or `Docker ping failed`.
- Confirm `docker version` works as the same user the backend runs as.
- If the backend runs in a container, confirm `/var/run/docker.sock:/var/run/docker.sock`
  is mounted (see `docker-compose.local.yml`).

**Instance stuck in `Starting`**
- Look at the detail drawer logs — llama-server prints the model load progress there.
- First-time starts pull the llama.cpp image (~1–2 GB) which can take minutes.
- If readiness check fails after 60s, status flips to `Failed` with the error recorded.

**CUDA instance fails with "could not select device driver"**
- NVIDIA Container Toolkit is not installed or not configured. See
  [NVIDIA docs](https://docs.nvidia.com/datacenter/cloud-native/container-toolkit/install-guide.html).

**Model download fails with SHA256 mismatch**
- HuggingFace re-uploaded the file, or your catalog hash is stale. Clear the catalog
  entry's hash in `Data/ModelCatalog/llm-models.json` and rebuild, or use "Custom URL"
  with the hash field blank.

---

## Remote Docker engines (F12)

The backend can orchestrate containers on a remote host reached via `tcp://:2376` with
mutual TLS. Admins configure engines in **AI Configuration → Docker Engines**.

### Remote host setup

1. Install `nvidia-container-toolkit` on the GPU box.
2. Generate a server CA, server cert (with SAN matching the hostname you connect as),
   and a client cert/key pair using Docker's instructions:
   https://docs.docker.com/engine/security/protect-access/
3. Configure `dockerd` via a systemd drop-in (DON'T edit `docker.service` directly — it
   gets clobbered on upgrades):
   ```
   mkdir -p /etc/systemd/system/docker.service.d
   cat > /etc/systemd/system/docker.service.d/override.conf <<'EOF'
   [Service]
   ExecStart=
   ExecStart=/usr/bin/dockerd --tlsverify \
     --tlscacert=/etc/docker/certs/ca.pem \
     --tlscert=/etc/docker/certs/server-cert.pem \
     --tlskey=/etc/docker/certs/server-key.pem \
     -H tcp://0.0.0.0:2376 -H fd://
   EOF
   systemctl daemon-reload && systemctl restart docker
   ```
4. Open port 2376 on the firewall to the backend host's IP only.
5. Requires Docker Engine API ≥ 1.40 (any Docker ≥ 20.10).

### Paste credentials into SailNexus

Docker Engines tab → **Add engine** → paste CA PEM, client cert PEM, client key PEM,
URI `tcp://<host>:2376`. Click **Probe** — a green "Reachable" badge appears on success.
If TLS fails the error message will tell you whether it's a CA mismatch, SAN mismatch,
or client-cert rejection.

### Model file sync to remote engines

Remote engines have their own `llm-models` volume — the backend's local copy isn't
reachable by the remote daemon. Before starting an instance on a remote engine the
file must be `Present` on that engine. Push via:
- **UI**: Models tab → model card → "Sync to engine" (per engine).
- **API**: `POST /api/llm/model-files/{fileId}/sync-to-engine/{engineId}`.

The sync streams the file through a transient `busybox` helper container using
Docker's `ExtractArchiveToContainer` endpoint (plain USTAR tar, no gzip — Docker's
archive endpoint rejects gzipped streams). Multi-GB files stream through a bounded
`Pipe` without buffering the whole file in RAM.

---

## Smoke tests

After a deploy, exercise these paths to catch regressions before users do. All three
produce a distinctive log signature that should appear in the backend output.

### F1 — Download stall watchdog + retry

```bash
# 1. Start downloading Nomic (small, so retry cycle is observable)
curl -XPOST http://localhost:7107/api/llm/model-files/from-catalog \
  -H "Content-Type: application/json" \
  -d '{"slug":"nomic-embed-v15-q8"}'

# 2. Mid-stream, block the HF CDN for 90s
sudo iptables -I OUTPUT -d huggingface.co -j DROP
sleep 90
sudo iptables -D OUTPUT -d huggingface.co -j DROP
```

Expected log output:
- `Download stalled: no bytes received in 60s at NNN,NNN/146,625,472`
- `Download of nomic-embed-text-v1.5.Q8_0.gguf attempt 1 failed (Download stalled…); retrying in 00:00:05`
- Resume-from-byte message, then `Completed download` + SHA256 match.

### F5 — Python semaphore per-request tracking

```python
# scripts/test-semaphore-burst.py (new, throwaway)
import asyncio, httpx
async def one(i):
    r = await httpx.AsyncClient(timeout=120).post(
        "http://localhost:8001/api/v1/semantic/embed", json={"texts":[f"test {i}"]})
    return r.status_code
asyncio.run(asyncio.gather(*[one(i) for i in range(20)]))
```

Expected log output:
- `DistributedServerSemaphore.acquire: got slot N on server_id=...` lines with
  distinct `N` values (0, 1, 2) across the burst.
- After drain: `holders=['[0]=free', '[1]=free', '[2]=free']`.
- NO log line ever shows the same owner token on two different slot indices.

### F6 — Embedding chunking

```bash
# 1. Insert a synthetic 15k-token atlas entry via the admin UI or SQL.
# 2. Trigger re-embed:
curl -XPOST http://localhost:8001/api/v1/semantic/embed-atlas-entries \
  -H "Content-Type: application/json" -d '{"entry_ids":[<id>]}'
```

Expected log output:
- `embed: input exceeded 8128 tokens (NNN) — split into N chunks`
- One aggregated 768-dim vector stored in Qdrant for the entry.
- Follow-up similarity search should return the entry's own vector with cosine > 0.7
  against a shortened version of the same content (sanity check on mean-pool quality).

### F11 — Quantization invocation

```bash
# 1. Ensure a completed full-precision model exists (Nomic F16 works).
# 2. Click Quantize on the model card → pick "Balanced (Q4_K_M)".
# 3. Watch backend logs for:
#    - "Created container sailnexus-quant-..." (container spawns)
#    - per-tensor log lines like "[  42/ 291] blk.0.attn_k.weight ..."
#    - Progress bar in the UI advances (regex matches [cur/total] format)
#    - "Completed download nomic-embed-text-v1.5-Q4_K_M.gguf" (re-used broadcaster)
```

If the container exits with the old bug (print help + exit 0, no output file),
you'll see `Quantization of X failed: llama-quantize exited with code 0 …` —
meaning the ENTRYPOINT override didn't take effect and `/app/tools.sh` dispatched
the wrong way. Check `QuantizationJobSpec.Entrypoint` is `["/app/llama-quantize"]`.

### F12 — Remote engine reachability classifier

Intentionally misconfigure to verify each error message fires:

| Misconfig | Expected classifier output |
|---|---|
| `dockerd` not running | `Connection refused — dockerd is not listening…` |
| Port 2376 blocked | `Connection timed out — likely a firewall…` |
| Wrong hostname in cert SAN | `Server certificate SAN does not match the hostname…` |
| Untrusted CA | `TLS handshake failed. Check CA cert…` |
| Client cert not in daemon's allowlist | `Client certificate rejected by the remote daemon…` |

### F13 — GPU probe + scheduling

```bash
# 1. Register the local engine as 'local' (seeded by default).
# 2. In Docker Engines tab, click Probe on the local engine.
# 3. Expect the GPU count badge + per-GPU rows to appear.
# 4. Create a CUDA instance — GpuScheduler allocates the GPU with most free VRAM.
# 5. GPU Capacity tab shows the instance's reserved MB as a bar fill.
```

For MIG-partitioned GPUs (A100 / H100):
```bash
sudo nvidia-smi -mig 1                        # enable MIG on GPU 0
sudo nvidia-smi mig -cgi 1g.10gb,1g.10gb,1g.10gb  # 3x 1g.10gb instances
# Re-probe — nvidia-smi output now includes MIG-* UUIDs, scheduler treats
# each slice as an independent schedulable unit.
```

## Implementation map

- **Docker wrapper**: `Services/Llm/Managed/DockerRuntime.cs` (`Docker.DotNet`).
- **Orchestrator**: `Services/Llm/Managed/ManagedLlmOrchestrator.cs` — CRUD +
  start/stop/restart lifecycle. On create, auto-inserts a matching `LlmServer`
  row tagged `managed` so the existing router picks up the instance with zero
  changes. Deleting an instance cascade-deletes its `LlmServer` row.
- **Model files**: `Services/Llm/Managed/ModelFileManager.cs` streams GGUF
  downloads from HF or the curated catalog with SHA256 verify + SignalR
  progress broadcasts.
- **Catalog**: `Data/ModelCatalog/llm-models.json` is the static curated list
  (Qwen, Llama, Nomic Embed, BGE, …). Add entries by editing the JSON.
- **Reconciler**: `ManagedLlmReconcilerHostedService` runs every 30s, flips
  DB state to `Crashed` when containers die out-of-band.
- **Admin UI**: two tabs under `/admin/config/ai` — "Runtime" (instances)
  and "Models" (catalog + downloaded files). Components under
  `frontend/src/lib/components/ai/Managed*.svelte` and `Model*.svelte`.
  State in `frontend/src/lib/stores/managedLlmStore.svelte.ts`.
- **External servers unchanged**: BYO `LlmServer` rows (the fleet gate, etc.) and
  `LlmProvider` rows (OpenAI, Anthropic, Azure) keep working exactly as
  before. Managed instances are additive.

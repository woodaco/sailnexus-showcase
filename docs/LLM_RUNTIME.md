# LLM Runtime

How SailNexus picks an LLM, dispatches a request, observes it, and
records what happened. The runtime spans .NET (configuration, routing
decisions, observability, persistence) and Python (transport, tool
loop, health monitoring, embeddings).

For spawning self-hosted llama-server containers, see
[MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md). This doc is about the
request path: backend config → router → transport → activity stream
→ request log.

## Three kinds of LLM target

The system addresses three different LLM target types behind the same
router:

1. **External provider** — OpenAI / Anthropic / Azure OpenAI. One row
   in `LlmProviders`, one or more `LlmProviderModel` rows per
   provider. `LlmProvider.ProviderType ∈
   {OpenAI, Anthropic, AzureOpenAI, OpenAICompatible, Local}`.
2. **External BYO server** — any OpenAI-compatible HTTP server (the
   fleet gate in front of bfg's llama-swap, Ollama, LM Studio, vLLM, etc.). One row in `LlmServers` with
   `ServerType ∈ {OpenAICompatible, Ollama, LMStudio, VLLM, LlamaCpp}`.
3. **Managed instance** — a llama-server container SailNexus spawns
   via `ManagedLlmOrchestrator`. One row in `ManagedLlmInstances` +
   one auto-inserted row in `LlmServers` tagged `managed`. See
   [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md).

All three appear to the router as **`LlmServer` or `LlmProvider`
rows**. Routes pick a target by `ModelType` + priority.

## Routing

### Data: `ModelTypeRoute`

One row per (model-type, priority) tuple. `TargetType` is either
`LocalServer` (FK to `LlmServer`) or `CloudProvider` (FK to
`LlmProvider`).

| Column | Notes |
|---|---|
| `ModelType` | Free-form string: e.g. `boat-extraction`, `market-analysis`, `embeddings`, `vision`, `chat` |
| `TargetType` | `LocalServer` or `CloudProvider` |
| `ServerId` / `ProviderId` | Exactly one is set |
| `ModelId` | Optional override for the model name on the target |
| `Priority` | 1 = highest. Composite index on (ModelType, Priority) |
| `IsEnabled` | Soft-disable without deletion |

Admin UI: `/admin/config/ai/routes`. Backed by
`ModelTypeRouteController`.

### Decision: `LlmRouter` (Python)

The Python side is the source of truth for the routing decision —
because that's where the request gets dispatched. The chain is:

1. `transport/provider_routing.py::get_route_chain(model_type)` —
   calls .NET for the admin-configured ordered route chain.
2. `transport/composite_transport.py::CompositeTransport.dispatch()`
   — walks the chain strictly in priority order. **No cross-tier
   fallback** — `LocalServer → CloudProvider` only happens if the
   admin made that ordering explicit in the routes.
3. Within a tier:
   - `LocalServer` → `LlmRouter` (`transport/router/core.py`) picks
     one of the configured `LlmServer` rows via strategy
     (load score + queue depth + health), dispatches via
     `LocalTransport`. Failover within local tier is automatic.
   - `CloudProvider` → `CloudTransport` dispatches to the provider's
     official SDK / HTTP endpoint.
4. `transport/server_config_resolver.py` resolves per-model
   parameter overrides (context window, sampling, output length)
   from `LlmServerModelConfig` at request time.

### Cold-start: managed instances on demand

When the router selects a managed `LlmServer` whose container is
stopped, it gets a 503 / connection refused on the first hit.
`transport/router/cold_start.py::maybe_cold_start_retry()` then
POSTs to `ManagedLlmEnsureRunningController`:

```
POST /api/managed-llm/instances/{instanceId}/ensure-running
```

This causes `ManagedLlmOrchestrator` to spawn the container (or
return immediately if already running). The router retries the
original request once on the same worker.

Idle managed instances are reaped by
`ManagedLlmIdleReaperHostedService` based on the configurable idle
TTL. Periodic `touch` calls (`ManagedLlmTouchController`) reset the
idle timer when a long batch is running.

## Health monitoring

Per-server health drives load-balancing decisions.

### .NET side

- `LlmServerHealthMonitorService` runs as a `BackgroundService`.
- Probes each `LlmServer.Url` periodically:
  - Liveness (HTTP HEAD / model list)
  - Performance metrics (response latency, CPU%, memory%, GPU memory%)
- Writes results to `LlmServer.HealthStatus` + the
  `LastResponseTimeMs`, `Last*Percent`, `ConsecutiveFailures`
  fields and `LlmServerHealthLogs` history table.
- `LlmServer.HealthStatus` enum:
  `Unknown | Healthy | Degraded | Unhealthy | Offline | Maintenance`.
- `LlmServer.CalculateLoadScore()` weighting:
  CPU 40% + memory 25% + response time 35% (0–100; lower is better).

### Python side

- `transport/server_health_monitor.py::LlmServerHealthMonitor`
  tracks per-worker queue depth + latest probe result and feeds the
  load-balancer strategy. Decisions live inside the Python process
  because that's where queue depth is observed.

## Tool calling

Tool calling lets the LLM call external functions during a generation
(web search, manufacturer lookup, market data, etc.).

### Configuration

Single row in `ToolCallingConfigurations`:

| Field | Effect |
|---|---|
| `IsEnabled` | Master kill-switch |
| `MaxIterations` | Hard cap on tool/response cycles |
| `MaxToolCallsPerIteration` | Cap per round |
| `MaxToolResultLength` | Truncate large tool outputs |
| `ToolTimeoutSeconds` | Per-tool timeout |
| `RateLimitDelayMs` | Sleep between external HTTP calls |
| `WebSearchEnabled` / `ForumsSearchEnabled` / ... | Per-tool toggles |
| `*DomainsJson` / `*SourcesJson` | Per-tool allowed domain lists |
| `SearxngBaseUrl` | Self-hosted SearXNG endpoint |
| `ToolCallingModelPatterns` | Glob list of model names that get tools |
| `RequireCompatibleModel` | Refuse tools on incompatible models |
| `DetailedLoggingEnabled` / `LogToolArguments` / `LogToolResults` | Diagnostics |

Admin UI: `/admin/config/ai/tools`. Backed by
`ToolCallingConfigurationController`. The controller exposes a `/python`
sub-endpoint authenticated with `X-API-Key` so the Python service can
hot-reload settings without admin Bearer auth.

### Tool catalog (Python)

- `scraper_service/tools/definitions/tools.py` — `ToolDefinition`
  dataclass; `BOAT_RESEARCH_TOOLS` is the canonical list:
  `web_search`, `forums_search`, `reviews_search`,
  `manufacturer_search`, `history_search`, `market_data_search`.
- Per-tool implementations live under `scraper_service/tools/`
  (`web_search.py`, `boat_knowledge.py`, etc.).
- `scraper_service/tools/tool_executor.py` dispatches a single
  `tool_call` to its implementation, applies timeout + truncation,
  returns the formatted result.

### Tool loop

`scraper_service/transport/tool_loop.py` runs the multi-round loop:

```
for iteration in range(max_iterations):
    response = transport.generate_with_tools(messages, tools)
    if not response.tool_calls:
        return response          # terminal
    for tool_call in response.tool_calls:
        result = tool_executor.execute(tool_call)
        messages.append(tool_result_message(tool_call.id, result))
```

Endpoints: `POST /api/v1/llm/generate-with-tools` and
`GET /api/v1/llm/available-tools` (Python-side, in
`api/llm/inference_handler.py`).

## Activity stream + persistence

Every LLM call produces a sequence of lifecycle events on the
`llm:activity` Redis stream:

```
queued → chosen → started → token_chunk* → completed
                                        └→ failed
                                        └→ cancelled
```

### Python publisher

`scraper_service/transport/observability/redis_stream_observer.py`
publishes typed envelopes at each lifecycle transition. Token chunks
are batched in a 100ms window to avoid stream-flood.

### .NET consumer

`Services/Llm/Observability/LlmActivityStreamConsumerService.cs`:

1. Reads `llm:activity` via `XREADGROUP`.
2. Applies events to `ILlmActivityState` (in-memory snapshot for the
   admin live view).
3. Persists terminal events (`completed | failed | cancelled`) to
   `LlmRequestLog` with `Caller`, `CorrelationId`, `WorkerAttemptCount`.
4. Fans out to `LlmActivityHub` groups: `LlmAll`, `LlmServer:{id}`,
   `LlmCaller:{name}`.
5. Aggregates 1-minute roll-ups into `LlmActivityMinute` every 60s.
6. Synthesizes a `request_failed(reason="lost")` event for in-flight
   requests whose worker disappeared.

`LlmRequestLog` retention: raw rows ~7 days; `LlmActivityMinute`
roll-ups kept ~30 days.

### Admin surfaces

- `GET /api/llm/activity/snapshot` — full state hydration on open.
- `LlmActivityHub` (`/llm-activity-hub`) — admin-only SignalR feed.
- `/admin/llm/activity` — frontend live view (state in
  `llmActivityStore.svelte.ts`).
- `LlmActivityDiagnosticsController` — replay + per-request drilldown.

## Request log audit

`LlmRequestLogs` table — one row per terminal request. Columns of
note:

| Group | Columns |
|---|---|
| Identity | `RequestId`, `CorrelationId`, `Caller` (subsystem name), `RetryAttempt`, `WorkerAttemptCount`, `TriedServers` (JSON) |
| Target | `ServerId`, `ServerUrl`, `ServerName`, `Model`, `OperationType`, `ContextWindowSize` |
| Request | `PromptHash` (SHA256), `PromptPreview`, `FullPrompt`, `SystemPrompt`, `Temperature`, `TopK`, `TopP`, `MaxTokens`, `PromptSizeChars`, `RequestTimestamp` |
| Response | `ResponsePreview`, `FullResponse`, `ResponseTimestamp` |
| Tokens | `PromptTokens`, `CompletionTokens`, `ThinkingTokens`, `OutputTokens`, `TotalTokens` |
| Timing | `QueueWaitMs`, `GenerationMs`, `TotalDurationMs`, `LlmTotalDurationNs`, `ElapsedBeforeTimeoutMs`, `ConfiguredTimeoutMs` |
| Outcome | `Success`, `ErrorMessage`, `ErrorCode`, `TimeoutPhase`, `ModelLoadingStatus`, `ServerState` (JSON), `ErrorDetails` |

`Caller` is the subsystem that originated the request
(`boat-enrichment`, `recommendations`, `atlas-bosun`, `chat`, etc.) —
required for cost attribution and per-feature observability.

## Embeddings

A specialized path for vector embeddings (used by Qdrant + semantic
search + atlas indexing + recommendations).

- `LlmServerModelConfig.ModelType` has a bit flag for `Embedding = 2`.
- `LlmProviderModel.Capabilities` has `Embeddings = 4`.
- `LlmModelFile.EmbeddingDimension` tracks output vector dimension
  for catalog-tracked GGUFs.
- Python: `services/vector/embeddings.py::EmbeddingsMixin` calls
  `transport.embed()`; `transport/embedding_preprocessor.py` batches.
- `QdrantConfiguration` (single-row) carries circuit-breaker +
  timeout knobs for the Qdrant client.

`/api/v1/semantic/embed-atlas-entries` and similar endpoints are
front-ends to the same embedding transport.

## Model catalog + files

Two distinct concepts:

- **Catalog** (`Services/Llm/Managed/ModelCatalog.cs`) — static
  curated list from `Data/ModelCatalog/llm-models.json`. Slug +
  metadata only. Endpoint:
  `GET /api/llm/model-catalog`.
- **Downloaded files** (`LlmModelFiles` table) — actual GGUF
  artifacts on disk, downloaded by
  `Services/Llm/Managed/ModelFileManager.cs`. Status state machine:
  `NotStarted → Queued → Downloading → Complete | Failed | Deleted`.
  Downloads stream from HuggingFace / Ollama / custom URL with
  SHA256 verification + SignalR progress broadcasts.

Endpoints: `LlmModelFileController` — `GET /api/llm/model-files`,
`POST /from-catalog`, `POST /from-url`, etc.

## Where the code lives

| Concern | .NET | Python |
|---|---|---|
| Entry point | `LlmController` (`/api/llm/*`) | `api/llm_endpoints.py` (facade) → `api/llm/inference_handler.py`, `api/llm/server_management.py` |
| Server CRUD | `LlmServerController`, `LlmProviderController`, `ModelTypeRouteController` | — |
| Health probes | `Monitoring/LlmServerHealthMonitorService.cs` | `transport/server_health_monitor.py` |
| Router | — (admin config only) | `transport/composite_transport.py` → `transport/router/core.py` |
| Transport | — | `transport/local_transport.py`, `transport/cloud_transport.py` |
| Tool loop | — | `transport/tool_loop.py`, `tools/tool_executor.py` |
| Activity stream | `Services/Llm/Observability/LlmActivityStreamConsumerService.cs` (.NET consumer) | `transport/observability/redis_stream_observer.py` (publisher) |
| Hub | `Hubs/LlmActivityHub.cs` | — |
| Managed lifecycle | `Services/Llm/Managed/ManagedLlmOrchestrator.cs`, `…ReaperHostedService.cs`, `…ReconcilerHostedService.cs` | `transport/router/cold_start.py` |
| Embeddings | — | `services/vector/embeddings.py`, `transport/embedding_preprocessor.py` |
| Frontend | `/admin/config/ai/*` routes; stores `managedLlmStore`, `llmActivityStore` | — |

## Operational notes

- **Routes are admin-mutable at runtime**. Changing
  `ModelTypeRoute` rows takes effect on the next route-chain fetch
  on the Python side (cached briefly).
- **A managed instance failing health checks ≥ `ConsecutiveFailures`
  threshold** is removed from the rotation but not deleted.
  Re-check happens on the next monitor tick.
- **Cost attribution**: roll up `LlmRequestLog` by `Caller` for
  per-feature cost. External providers populate `*CostPer1k` on
  their `LlmProviderModel` row; local servers run at electricity
  cost only.
- **Don't bypass the router** — code that talks directly to a model
  endpoint loses observability, failover, and cost tracking. All
  `.NET` LLM consumers go through `ILlmDispatcher`-like abstractions
  that proxy to Python; Python consumers go through `LlmTransport`.

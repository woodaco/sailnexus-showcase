# Boat Enrichment Subsystem

SailNexus enriches boat listings (specs, performance ratios, descriptions,
validation) through one canonical pipeline. There is no legacy fallback path
— the previous `BoatEnrichmentRun` / `BoatEnrichmentRequest` /
`BoatEnrichmentReview` trio and the HTTP-based Python enrichment API have
been removed.

## One pipeline, five stages

All enrichment runs through `Services/Enrichment/BoatEnrichmentPipeline.cs`,
which iterates `IEnrichmentStage` implementations in order of the
`EnrichmentStage` enum:

1. **SpecResolution** — resolves canonical make/model/year specs.
2. **PerformanceRatios** — computes SA/D, D/L, ballast ratio, etc.
3. **Description** — generates marketing-quality narrative copy.
4. **Validation** — range/consistency checks; flags for moderation.
5. **Persistence** — commits enriched fields + audit trail.

Each stage lives in `Services/Enrichment/Stages/`. Stages are DI-registered
as `IEnrichmentStage`; the pipeline auto-orders by the enum value on the
`Stage` property — registration order does not matter.

## Single entity

`Models/Enrichment/BoatEnrichmentJob.cs` is the single persisted entity for
every enrichment run. Its `Scope` enum distinguishes
`SingleBoat | Listing | Model | Fleet`. This replaces the legacy
`BoatEnrichmentRun` / `BoatEnrichmentRequest` / `BoatEnrichmentReview`
tables, which no longer exist.

## Transport — Redis Streams

C# and Python communicate exclusively over Redis Streams (no HTTP):

- `enrichment:requests` — C# → Python. Consumer group `python-enricher`.
- `enrichment:results` — Python → C#. Consumer group `dotnet-enrichment`.
- `enrichment:results:dlq` — dead-letter for poison messages.
- Stream `MAXLEN ~ 100000` (approximate trimming).

Stream names, groups, and helpers live in
`Services/Enrichment/EnrichmentStreams.cs`.

## Python side

- Consumer: `scraper_service/streams/enrichment_stream_consumer.py`,
  started from the FastAPI `lifespan` hook in `scraper_service/main.py`.
- Spec extractor: `scraper_service/services/enrichment_service.py`.
- Spec normalization utilities:
  `scraper_service/quality/spec_normalization.py` (formerly
  `data_enrichment_pipeline.py`).

## Adding a new stage

1. Create a class in `Services/Enrichment/Stages/` implementing
   `IEnrichmentStage`.
2. Set the `Stage` property to the appropriate `EnrichmentStage` enum
   value (add a new enum member if the stage is genuinely new).
3. Register in DI: `services.AddScoped<IEnrichmentStage, NewStage>()`.
4. The pipeline picks it up automatically on next start, ordered by
   enum value.

## Feature flag

`FeatureFlags.EnrichmentEnabled` (default `true`) gates the subsystem
end-to-end:

- `AutoEnrichmentBackgroundJob` skips its tick when disabled.
- The controller short-circuits via `[EnrichmentEnabledAttribute]` → HTTP
  503.
- `EnrichmentResultsConsumer` pauses its read loop when disabled.

## Triggering from other subsystems

Inject `IBoatEnrichmentManager` and call:

```csharp
await manager.StartAsync(new StartEnrichmentRunRequest(...), userId, ct);
```

Dedup is automatic — an already-pending job for the same scope is
returned instead of creating a duplicate. Pass `ForceRefresh=true` to
preempt a pending job and enqueue a fresh one.

## Moderation flow

Listing-scope jobs with more than one candidate match pause at
`AwaitingModeration`. Admin UI lives at `/admin/enrichment`. Approval is
`POST /api/boatenrichment/jobs/{id}/approve` with body
`{ "matchId": "...", "notes": "..." }`.

## Observability

Prometheus metrics on `/metrics`:

- `enrichment_stage_duration_ms` (histogram, labeled by stage)
- `enrichment_stage_total` (counter, labeled by stage + outcome)
- `enrichment_jobs_total` (counter, labeled by scope + terminal status)
- `enrichment_roundtrip_ms` (histogram, Redis request→result)
- `enrichment_dlq_total` (counter)

SignalR: `EnrichmentJobStatusChanged` is broadcast on every status
transition for live admin-UI updates.

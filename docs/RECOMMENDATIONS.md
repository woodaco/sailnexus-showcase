# Recommendations & Semantic Intelligence

How SailNexus produces "boats you should look at." Three feeders blend
into one recommendation surface, then a feedback loop tunes weights
and an outcome-measurement job verifies whether accepted
recommendations actually improved their target metric.

This subsystem is **distinct** from [Adaptive Learning](./ADAPTIVE_LEARNING.md):

- Adaptive Learning teaches the scraper to extract better.
- This subsystem teaches the marketplace to surface better matches.

They share `LearningEvent` and the `EffectivenessWeightsJson` config
but write to different tables.

## Three recommendation feeders

### 1. Semantic similarity (content-based)

- **Engine**: Qdrant vector store. Boat embeddings produced by
  `sentence-transformers` on the Python side (`scraper_service/vector/`)
  and per-listing semantic payloads streamed over `scraper:semantic`.
- **Use cases**: "similar to this boat," "you liked X — try Y," cold
  start for new users.
- **Owner**: `ISemanticIntelligenceManager` →
  `Services/Semantic/SemanticIntelligenceService.cs` (.NET) backed by
  Python `/api/v1/semantic/*` for heavy compute.

### 2. Collaborative filtering

- **Engine**: `CollaborativeFilteringJob` (Hangfire) rebuilds
  user×boat and boat×boat matrices.
- **Cadence**:
  - `rebuild-cf-matrices` — hourly incremental rebuild
  - `full-cf-rebuild` — weekly full rebuild
  - `monitor-cf-health` — every 6h sanity check
- **Use cases**: "users like you also viewed," trending-with-cohort.

### 3. Per-user re-rank (broadcast + personalization)

- `PerUserRecommendationRefreshJob` runs daily for the full sweep, plus
  shorter cadences for new-listing matches (every 4h) and trending
  refresh (every 6h).
- `RecommendationBroadcastJob` produces non-personalized signal:
  market trends (every 4h), score recalculation (every 2h), seasonal
  insights (daily).
- `SemanticAnalysisTriggerJob` kicks the global market analysis
  (06:00 + 18:00 UTC) and a daily refresh.

## Feedback loop

User signals flow back into the model continuously.

### Capture points
- Clicks, time-on-listing, favorites, inquiries, dismissals — emitted
  to `LearningEvent` rows by frontend + backend hooks.
- Explicit accept/dismiss/created-rule on recommendation cards
  (`RecommendationDismissalModal` Svelte component) — records a
  `LearningInsightDismissalCategory` + free-text notes.

### Aggregation
- `FeedbackLearningJob` runs:
  - `process-feedback-learning` (hourly) — ingest new events
  - `update-effectiveness-scores` (daily) — recompute per-boat
    `SemanticRecommendationItem.EffectivenessScore` using
    weights from
    `Models/Configuration/AdaptiveLearningConfiguration.cs` →
    `EffectivenessWeightsJson`
  - `analyze-feedback-patterns` (weekly) — pattern detection
  - `cleanup-feedback-data` (monthly) — archive/purge

### Outcome measurement (does the rec actually help?)

`AdaptiveLearningOutcomeMeasurementJob` (every 30 min):

1. Reads `AdaptiveLearningRecommendationOutcomes` rows created at
   accept-time by `IRecommendationOutcomeService`.
2. For each row whose measurement window has elapsed, calls the
   matching `IMetricSampler` for an after-window value.
3. Writes `ImprovementPct`.

Powers the `RecommendationEffectivenessInsight` card ("X% of accepted
recommendations improved their target metric") on the admin Insights
tab.

## Where the code lives

| Layer | Path |
|---|---|
| Backend manager | `Managers/Concrete/RecommendationManager.cs`, `Managers/Concrete/SemanticIntelligenceManager.cs` |
| Backend hubs | `Hubs/RecommendationHub.cs`, `Hubs/SemanticIntelligenceHub.cs` |
| Hangfire jobs | `Services/Hangfire/RecurringJobs/*` — see [FEATURE_MAP.md](./FEATURE_MAP.md#hangfire-recurring-jobs) for IDs + cadence |
| Python compute | `scraper_service/semantic/`, `scraper_service/vector/`, `scraper_service/api/semantic_api.py` |
| Frontend store | `frontend/src/lib/stores/recommendationStore.svelte.ts`, `frontend/src/lib/stores/semanticStore.svelte.ts` |
| Frontend UI | `frontend/src/lib/components/recommendations/`, `frontend/src/lib/components/semantic/`, `frontend/src/routes/app/recommendations/` |

## SignalR contract

Hub: `SemanticIntelligenceHub` + `RecommendationHub`.

- `RecommendationsChanged({userId, reason})` — emitted from optimizer,
  accept/dismiss/created-rule paths, and config updates. Frontend
  debounces refresh by 300 ms.
- `InsightsChanged({userId, reason})` — same shape, different surface.
- `LearningOptimizationStarted/Progress/Finished` — used by the
  Adaptive Learning admin UI (shared with that subsystem).
- `MarketIntelligenceUpdated` — broadcast from
  `SemanticAnalysisTriggerJob`.

## Adding a new recommendation card type

The Recommendations + Insights tabs are powered by providers under
`Services/AdaptiveLearning/Providers/{Recommendations,Insights}/`
(yes — the Adaptive Learning namespace also hosts these). To add a
card:

1. Implement `IRecommendationProvider` or `IInsightProvider`.
2. Return `IAsyncEnumerable<…CardDto>` with **deterministic stable
   ids** so accept/dismiss/created-rule round-trip works.
3. Declare a `MetricKey` so outcome measurement can snapshot the
   right metric.
4. Register explicitly in
   `Extensions/ServiceCollectionExtensions.cs` (`AddScoped`).
5. Frontend renders automatically — no per-card-type frontend code.

See [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md#recommendations--insights-providers)
for the full provider contract.

## Configuration

| Setting | Effect |
|---|---|
| `AdaptiveLearningConfiguration.EffectivenessWeightsJson` | Overrides weights used by `FeedbackLearningJob.CalculateEffectivenessScore` |
| `RecommendationBroadcastJob` cadence | Editable via Hangfire admin (`/admin/system/jobs`) |
| Vector store URL | `appsettings.json` → `Qdrant:Url`; managed by `VectorService` on the Python side |

## Gotchas

- **Embeddings parser**: there was a historical bug where the atlas
  consumer parsed embedding floats differently from other consumers.
  When adding a new embedding consumer, mirror the parser used by
  `Services/Semantic/AtlasEmbeddingService.cs` exactly.
- **Don't read rec performance from `AdaptiveLearningResults`** — that
  table is the event log. Effectiveness scores live on
  `SemanticRecommendationItem` and are recomputed by
  `FeedbackLearningJob`.
- **Cold-start users** get semantic-only recommendations until
  `CollaborativeFilteringJob` has enough signal — verify by checking
  `recommendationStore.svelte.ts` → `coldStart` flag.

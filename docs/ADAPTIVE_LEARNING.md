# Adaptive Learning Subsystem

SailNexus closes the loop between scraper extraction failures, learned
rules, and re-scrape outcomes through one cohesive system surfaced at
`/admin/adaptive-learning/*`. All four pieces — proposing, applying,
measuring, and optimizing — operate on the same `AdaptiveLearningRule`
table; nothing is synthesized on the fly from result strings.

## Closed-loop architecture

```
Scraper extraction fails on a domain/field
  → Python ExtractionAdaptiveLearner publishes "rule_proposed"
  → .NET stream consumer materializes AdaptiveLearningRule row
  → next extraction: Python ExtractionAdaptiveLearner.apply_rules_for_field
    loads rules from .NET, applies them, publishes "rule_applied"
  → .NET stream consumer writes AdaptiveLearningRuleApplication row +
    bumps EMA performance score on the rule
  → AdaptiveLearningOptimizer (on schedule) recomputes from real
    applications, deactivates poor rules, adjusts priorities, broadcasts
    LearningOptimizationStarted/Progress/Finished via SignalR
  → admin observes the whole loop via the 9-tab Adaptive Learning UI
```

## Stream taxonomy

- `scraper:learning_rules` — added to `AckRequiredStreams` in
  `ScraperStreamConsumerService`. Four envelope kinds:
  `rule_proposed`, `rule_applied`, `rule_deactivated`, `rule_metric_updated`.
  Schemas: `DTOs/Scrapers/Streams/LearningRulePayload.cs` (.NET) +
  `scraper_service/streams/schemas.py` (Python). Both sides MUST agree.
- **Two consumer groups on the same stream**:
  - `sailnexus-backend` (.NET, via `AdaptiveLearningEventConsumer`) —
    persists rules and applications to the DB, broadcasts SignalR events.
  - `python-rules-mirror` (Python, via
    `scraper_service/streams/learning_rules_consumer.py`) — invalidates
    the local `AdaptiveRulesCache` entry on `rule_deactivated` and
    `rule_metric_updated` so the hot extraction path sees admin actions
    without waiting on TTL.

## Single source of truth

The `.NET` `AdaptiveLearningRule` table is canonical. Python's
`extraction/adaptive_rules_cache.py::AdaptiveRulesCache` is the **only**
Python-side rule cache (the duplicate `RejectionFeedbackStore.known_rules`
was deleted in Round 2). Cache shards by `(domain, scraper_id)` and is
hydrated lazily on first lookup from
`GET /api/SemanticIntelligence/learning/rules/active` (API-key authed).
TTL comes from `GET /api/SemanticIntelligence/learning/configuration/runtime`
(`RuleCacheTtlMinutes`), refreshed every five minutes. Stream-driven
invalidation (above) keeps the cache aligned with admin actions in
near-real-time.

## Where to read rule performance

Always `AdaptiveLearningRuleApplications` — never
`AdaptiveLearningResults`. The latter is the **event log** (one row per
learning event for the Events tab) and the legacy `RuleApplied` string
column is advisory only. The Round 1 perf path that joined on
`RuleApplied == RuleName` is gone; the optimizer and the perf-display
both call `IAdaptiveLearningRuleRepository.GetPerformanceFromApplicationsAsync`.

## Configuration is honored

Every threshold in `Models/Configuration/AdaptiveLearningConfiguration.cs`
is actually read at runtime. Specifically:

- `PerformanceThreshold` — rules with success rate below this (over ≥5
  applications) are deactivated by `AdaptiveLearningOptimizer` with
  `DeactivationCategory = PoorPerformance`.
- `MaxRulesPerScraper` — surplus rules pruned in priority order with
  `DeactivationCategory = Superseded`.
- `LearningRate` — fractional shift applied to priority adjustments.
- `OptimizerWindowDays` — rolling window the optimizer aggregates over.
- `OrphanRuleArchiveDays` — rules whose owning scraper was deleted N
  days ago get auto-archived with `DeactivationCategory = OrphanedScraper`.
- `RuleCacheTtlMinutes` — Python `AdaptiveRulesCache` TTL.
- `OptimizationFrequency` — drives the cron expression for
  `AdaptiveLearningOptimizerJob`; re-registered on every config update
  via `AdaptiveLearningRecurringJobScheduler.Register`.
- `AutoOptimization` — when `false`, the recurring job no-ops (but
  manual `POST /learning/scrapers/{id}/optimize` still runs).
- `EffectivenessWeightsJson` — overrides hardcoded weights used by
  `FeedbackLearningJob.CalculateEffectivenessScore`.

When any of these change via `UpdateAdaptiveLearningConfigurationAsync`,
the Hangfire schedule is re-applied and `LearningConfigurationChanged`
fires on `SemanticIntelligenceHub` so the admin UI updates without a
reload.

## Key tables (migrations: `AdaptiveLearningRebuild` + `AdaptiveLearningRound2`)

- `AdaptiveLearningRules` — canonical rule rows. Round 1 added: `Domain`,
  `FieldName`, `RuleVersion`, `DeactivatedAt`, `DeactivationReason`.
  Round 2 added: `DeactivationCategory` (enum). Dropped: dead duplicate
  `RuleConditions`, JSON-blob `ApplicationHistory`.
- `AdaptiveLearningRuleApplications` — one row per application of a
  rule during extraction. Replaces the JSON-blob `ApplicationHistory`.
  Indexed for time-bucketed analytics. **The sole source for perf
  aggregation.**
- `AdaptiveLearningResults` — event log (one row per learning event).
  Round 2 added: `EventCategory` (enum), `RuleId` (FK, nullable). Used
  by the Events tab and rejection-insights view, NEVER by perf
  aggregation.
- `AdaptiveLearningConfigurations` — global knobs (single row). Round 2
  added: `RuleCacheTtlMinutes`, `OptimizerWindowDays`,
  `OrphanRuleArchiveDays`, `EffectivenessWeightsJson`. Round 3 added:
  `DismissalTtlDays` (default 30; controls how long admin dismissals last
  before the underlying signal can re-surface).
- `AdaptiveLearningInsightDismissals` — per-admin record of which
  recommendation/insight cards have been dismissed / accepted / created
  a rule from. Only stores `(InsightId, Kind, Action, UserId, ExpiresAt)`
  — bodies always regenerate fresh from providers. UNIQUE on
  `(UserId, InsightId, Action)`. Cleanup job sweeps expired rows daily.
- `AdaptiveLearningRecommendationOutcomes` — baseline + after-window
  metric samples for accepted recommendations / created-rule insights.
  Populated at Accept-time by `IRecommendationOutcomeService` and
  resolved by `AdaptiveLearningOutcomeMeasurementJob` (every 30 min)
  using the matching `IMetricSampler`. Powers the
  `RecommendationEffectivenessInsight` card ("X% of accepted recommendations
  improved their target metric").

## Adding a new rule type

1. Define the rule's `ConditionsJson` + `ActionsJson` shape — these are
   opaque to .NET; only Python interprets them. The rule kind is
   identified by `RuleType` and dispatched in
   `scraper_service/extraction/adaptive_learner.py`.
2. Add the handler arm in `apply_rules_for_field` so the rule actually
   does something during extraction.
3. Add a unit test that publishes a `rule_proposed` envelope with the
   new shape and asserts the rule materializes correctly via
   `AdaptiveLearningEventConsumer`.
4. The admin UI auto-renders the new rule type — there is no
   per-rule-type frontend code to add.

## Recommendations + Insights providers

The `Recommendations` and `Insights` admin tabs are powered by composable
providers under `Services/AdaptiveLearning/Providers/{Recommendations,Insights}/`.
Each provider is a small class implementing `IRecommendationProvider`
or `IInsightProvider`, returning `IAsyncEnumerable<…CardDto>` with
**deterministic stable ids** so accept / dismiss / create-rule round-trip
through `AdaptiveLearningInsightDismissals`.

- Orchestrators: `AdaptiveLearningRecommendationGenerator` /
  `…InsightGenerator` run every provider, dedupe by id, filter dismissed
  (per-admin, 30-day TTL for `Dismissed`, permanent for `Accepted` /
  `CreatedRule`), and sort.
- DI: providers register explicitly in
  `Extensions/ServiceCollectionExtensions.cs` (mirrors the
  `IEnrichmentStage` pattern). To add a card type: drop one new file +
  one `AddScoped` line.
- Outcome measurement: every recommendation card declares a `MetricKey`;
  on Accept, `IRecommendationOutcomeService` snapshots the value via the
  matching `IMetricSampler`. The 30-minute `AdaptiveLearningOutcomeMeasurementJob`
  resamples after the measurement window and writes `ImprovementPct`.
- SignalR: `BroadcastRecommendationsChangedAsync` /
  `BroadcastInsightsChangedAsync` fire from the optimizer, the
  rule-proposed consumer, config updates, and accept/dismiss/create-rule
  paths so other admin tabs refresh without F5. Frontend store debounces
  the refresh by 300 ms.
- Dismissal UX: the `RecommendationDismissalModal` Svelte component
  captures a structured `LearningInsightDismissalCategory` + free-text
  notes (replaces the prior local-hide-only behavior).
- Endpoints: `GET /api/SemanticIntelligence/learning/{recommendations,insights,outcomes}`
  (admin Bearer only) — bodies match the frontend
  `LearningRecommendation` / `LearningInsight` TS interfaces exactly.

## Optimizer + SignalR contract

`Services/AdaptiveLearning/AdaptiveLearningOptimizer.cs` is the sole
owner of optimization logic. It broadcasts:

- `LearningOptimizationStarted({scraperId, startedAt})`
- `LearningOptimizationProgress({scraperId, percent, stage, at})`
- `LearningOptimizationFinished({scraperId, summary, finishedAt})`

Frontend store subscribes via `signalrService.svelte.ts` and patches
state without reload. There is no separate "manual vs auto" optimizer —
the controller endpoint, the Hangfire job, and the rule-detail page
all call the same `IAdaptiveLearningOptimizer.OptimizeAsync`.

## What does NOT live in this subsystem

- Recommendation-side feedback (clicks, likes, rejections) — that lives
  in `FeedbackLearningJob` and feeds `SemanticRecommendationItem`
  effectiveness scores. The two subsystems share `LearningEvent` and
  `EffectivenessWeightsJson` config but use different tables.
- Anti-bot adaptation — see `docs/ANTI_BOT.md`; that's domain-strategy
  learning, not rule learning.

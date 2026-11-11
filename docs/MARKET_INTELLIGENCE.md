# Market Intelligence

The market-side of SailNexus — deal scoring, segment clustering,
market trends, demand snapshots, and the price model that powers
"fair value" calls. Four Hangfire jobs produce the inputs; six
controllers expose them; the frontend surfaces them across
`/market-*` and `/deals` routes.

Distinct from [RECOMMENDATIONS.md](./RECOMMENDATIONS.md):

- **Market Intelligence** = aggregate signals about prices,
  inventory, demand, and outliers.
- **Recommendations** = per-user ranking blending those signals
  with personal taste.

## Deal scoring

Every active listing gets a **DealScore** (0–100). Higher = better
deal. Driven entirely by `DealQualityMonitorJob` (`Jobs/DealQualityMonitorJob.cs`),
which Hangfire schedules as **four separate jobs** sharing the
class:

| Hangfire ID | Method | Cadence | Effect |
|---|---|---|---|
| `monitor-deal-quality` | `MonitorPriceChangesAsync` | Every 2 h | Detect >5% price drops since last snapshot → recalculate `DealScore` → stage `PriceDropDetected` outbox events (matched by `PriceDropOnFavorite` alert kind) |
| `identify-hot-deals` | `IdentifyHotDealsAsync` | Every 4 h | Find listings with `DealScore ≥ 85` → broadcast `HotDealsRefreshed` to `RecommendationHub` |
| `update-all-deal-scores` | `UpdateAllDealScoresAsync` | Daily 03:00 | Batch-update 1000 active listings per run; stages `DealScoreChanged` per row |
| `monitor-stale-listings` | `MonitorStaleListingsAsync` | Daily | Find listings > 90 days old with no recent price changes → flag for re-scrape priority |

Threshold buckets exposed via `DealScoreController`
(`/api/deal-score-thresholds`) — read-only, drives the frontend
filter dropdown. The actual score-calculation weights live in
`Services/Boats/DealScoreCalculator.cs` and are deliberately not
admin-mutable (changing them invalidates a year of historical
scores).

## Segments + market map

A **segment** is a cluster of comparable boats — same make/model
family, same length band, same region, similar age. Segments are
the lens for "what does the market for this kind of boat look
like?"

### Computation

`MarketTrendAggregationJob` (`Jobs/MarketTrendAggregationJob.cs`,
every 3 h) aggregates over active listings, groups by `SegmentKey`
(deterministic hash of `make + model_family + length_band + region`),
and produces a `MarketTrend` row per segment over **two rolling
windows**: 30 days and 90 days.

`MarketTrend` columns include:

- `AvgPrice`, `MedianPrice`, `AvgPricePerFoot`
- `PriceChangePercent`, `PriceVolatility`
- `DemandScore` (composite — views + favorites + inquiries)
- `InventoryVelocity` (listings entering vs leaving)
- `AvgDaysOnMarket`
- `ListingCount`

The job stages a `MarketSegmentAggregated` outbox event — picked up
by the `MarketWatch` alert kind matcher
([ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md)).

### `MarketMapController` (`/api/marketmap`)

Visual segment explorer endpoints:

| Endpoint | Purpose |
|---|---|
| `GET /segments` | Paged segment list (with sort + filter) |
| `GET /segments/{id}` | Single segment detail (prices + metrics + boat count) |
| `GET /segments/{id}/boats?outliersFirst=true&page=…` | Boats in segment, sortable by outlier-ness |
| `GET /boat/{boatId}/segment` | Which segment a boat belongs to |
| `GET /boat/{boatId}/nearest-neighbors?limit=10` | k-NN comparable boats |
| `GET /user/favorites/segments` | Segments containing user's favorites |
| `GET /user/favorites/outliers?limit=10` | Outliers in user's favorited segments |
| `POST /recluster` | Admin-only — manual segmentation rebuild |

### `MarketSegmentsController` (`/api/market/segments`)

Lightweight typeahead used by the alert-subscription UI when
configuring a `MarketWatch` alert. Returns the latest 30-day
`MarketTrend` per segment with `make + model + length range +
region`.

## Market Analysis (the reporting surface)

`MarketAnalysisManager` (`Managers/Concrete/MarketAnalysisManager.cs`)
produces **report-style** output — histograms, trend curves, price
distributions — for PDF / Excel export. Uses `IAnalyticsCache` to
avoid recomputing on every request and `IPriceModelClient` for
"fair value" inference.

Frontend: `/app/market-analysis` (configurable report builder),
backed by `analytics/marketStore.svelte.ts`. Export goes through
`SubscriptionEnforcementService.CanExportPdf*` — Pro+ only for
PDF, Basic+ for CSV (see [BILLING.md](./BILLING.md)).

## Price model

`PriceModelRetrainJob` (`Jobs/PriceModelRetrainJob.cs`, daily
03:30) is the model-update path:

1. Export active + recently-sold `BoatListings` as CSV to a known
   path inside the shared volume.
2. POST to the Python scraper's `/api/v1/ml/price/retrain` (or
   similar — see `IPriceModelClient`).
3. Python sklearn pipeline retrains and atomically swaps
   `model.joblib`. Subsequent price predictions use the new model
   without a restart.

The model serves two surfaces:

- **Per-boat fair-value badge** on the listing detail page.
- **Outlier detection** in market-map (boats priced > N standard
  deviations from the segment mean).

If the Python model service is unreachable, all consumers degrade
to "no fair-value badge" — never crash.

## Demand + daily metrics

### `ListingDemandSnapshotJob`

Hangfire, hourly. Rolls raw view / favorite / inquiry events into
per-listing `ListingMetrics` rows:

| Column | Computation |
|---|---|
| `WeeklyViews` | sum of view events ⤺ 7d |
| `MonthlyViews` | sum ⤺ 30d |
| `EngagementScore` | weighted blend (views + favorites + dwell time) |
| `ConversionScore` | (inquiries + financing-clicks) / views |

`ListingMetrics` feeds back into:

- `DealQualityMonitorJob` (engagement nudges deal score)
- `MarketTrendAggregationJob` (segment-level demand)
- `PerUserRecommendationRefreshJob` (trending recs)

### `DailyMetricsBackgroundJob`

Daily 02:00 UTC. Computes `DailyMetrics` rows for system-wide KPIs
— listing counts, conversion funnel, scraper output volume,
deal-distribution histograms. On first run, backfills 90 days from
raw event tables.

## Location intelligence

`LocationIntelligenceManager` (`/api/locationIntelligence`)
exposes geo-aware queries:

- Median price by marina / region.
- Inventory density per geographic cell (used by the globe
  visualizer).
- Default fallback: NYC `(40.7128, -74.0060)` when user location
  isn't known.

This is read-mostly — geo data is rebuilt incrementally on every
listing write, no Hangfire job needed.

## Frontend routes

| Route | Purpose | Store |
|---|---|---|
| `/app/market-intelligence` | Dashboard: top deals, hot segments, system trends | `analytics/marketStore.svelte.ts` |
| `/app/market-map` | Segment explorer with k-NN drill-in | (uses `marketStore`) |
| `/app/market-analysis` | Report builder + export | (uses `marketStore`) |
| `/app/deals` | Top deals leaderboard + personal hot deals | `analytics/dealsStore.svelte.ts` |
| `/app/analytics` | Historical metrics (DailyMetrics + ListingMetrics rollups) | `analytics/{kpiStore, pulseStore, nearMeStore}.svelte.ts` |
| `/app/location` | Geo-bounded search | `analytics/nearMeStore.svelte.ts` |
| `/app/globe` | 3D globe with marina pins | `userLocationStore.svelte.ts` |
| `/admin/market-map` | Operator recluster trigger | — |

## SignalR

Broadcasts originate from the relevant Hangfire job:

- `PriceUpdateHub` → `BoatPriceChanged({boatId, oldPrice, newPrice})`
  from `DealQualityMonitorJob.MonitorPriceChangesAsync`.
- `RecommendationHub` → `HotDealsRefreshed({deals[]})` from
  `IdentifyHotDealsAsync`.
- `SemanticIntelligenceHub` → `MarketIntelligenceUpdated` from
  `SemanticAnalysisTriggerJob` (06:00 / 18:00 UTC) — see
  [RECOMMENDATIONS.md](./RECOMMENDATIONS.md).

## File map

| Concern | Path |
|---|---|
| Deal scoring | `Jobs/DealQualityMonitorJob.cs`, `Services/Boats/DealScoreCalculator.cs`, `Controllers/Boats/DealScoreController.cs` |
| Market trends | `Jobs/MarketTrendAggregationJob.cs`, `Models/Market/MarketTrend.cs` |
| Market map | `Controllers/MarketMap/MarketMapController.cs`, `Managers/Concrete/MarketMapManager.cs` |
| Segments | `Controllers/Market/MarketSegmentsController.cs` |
| Analysis | `Managers/Concrete/MarketAnalysisManager.cs`, `Controllers/Market/MarketController.cs` |
| Price model | `Jobs/PriceModelRetrainJob.cs`, `Services/Boats/PriceModelClient.cs` |
| Demand | `Jobs/ListingDemandSnapshotJob.cs`, `Models/Market/ListingMetrics.cs` |
| Daily metrics | `Jobs/DailyMetricsBackgroundJob.cs`, `Models/Analytics/DailyMetrics.cs` |
| Location | `Managers/Concrete/LocationIntelligenceManager.cs`, `Controllers/Location/LocationIntelligenceController.cs` |
| Frontend | `frontend/src/routes/app/{market-intelligence,market-map,market-analysis,deals,analytics,location,globe}/`, `frontend/src/lib/stores/analytics/*` |

## Gotchas

- **Recluster is expensive**. `POST /api/marketmap/recluster`
  rebuilds every `MarketTrend` row — runs synchronously in
  3-hour-job time budget. Triggering it manually during peak
  traffic will spike DB load. Schedule off-peak or accept stale
  segments and wait for the next regular run.
- **Don't read deal scores directly from the listing row before
  `update-all-deal-scores` has run on a new listing**. The job
  back-fills new listings on its next pass, but for the first
  ~12 hours the score is `0` (unrated). UI shows "—" for
  unrated boats.
- **MarketTrend has a 30-day AND a 90-day row per segment**.
  Always filter `WHERE WindowDays = 30` (or 90) — joining
  ungated returns 2x rows.
- **Outlier detection depends on the price model being live**.
  When the Python ML service is down, outlier badges disappear
  from market-map. Watch
  [MANAGED_LLM_SETUP.md](./MANAGED_LLM_SETUP.md) reconciler logs
  if the model server is managed.

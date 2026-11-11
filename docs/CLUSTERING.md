# Clustering subsystem

The clustering subsystem groups every active boat listing into semantically
coherent "market segments" and exposes both an admin command-center
(`/admin/clusters/*`) and a user-facing discovery surface
(`/app/market-map`, `Similar boats` panel on boat detail). This document
is the single canonical reference — start here, not in any individual
controller or service.

## Data flow

```
BoatListings (SQL) ── live-hook ──▶ BoatIndexingService
                                       │
                                       └─▶ Python /api/v1/semantic/embed-listings
                                              └─▶ Qdrant (vector index)

AutoReclusterJob (Hangfire, 04:00 UTC daily, self-skips if <24h old analysis)
   └─▶ IMarketMapManager.TriggerReclusterAsync
          └─▶ Python /api/v1/semantic/clusters (semantic-hybrid algorithm)
                 └─▶ SemanticAnalysisResult + SemanticClusters + SemanticClusterItems

ClusterDriftReconcileJob (Hangfire, every 6h)
   └─▶ IClusterMaintenanceService.ReconcileAsync
          ├─▶ ClusterMaintenanceRun audit row (status / counts / actor)
          └─▶ IBoatIndexingService.EnqueueBatchIndexAsync(stale + never-indexed)

SemanticIndexReconcileJob (Hangfire, 03:00 UTC daily)
   └─▶ Nightly safety-net: re-enqueues any boat the live hook missed
```

## Persistence model

| Table | Role |
| --- | --- |
| `SemanticAnalysisResults` | One row per clustering run. `IsActiveAnalysis = true` for the row everything reads from. Type filter: `AnalysisType == Clustering`. |
| `SemanticClusters` | One row per cluster within an analysis. `ClusterKey` is the stable cross-analysis identifier; `Label` is the human-readable name. `ParentClusterKey` links to the previous-run parent for lineage. |
| `SemanticClusterItems` | One row per (cluster, boat-listing) membership with `SimilarityScore`, `DistanceFromCentroid`, `PriceResidual`, `IsRepresentative`, `IsOutlier`. |
| `ClusterOperationAudits` | Operator merge / split / relabel / move-items history. |
| `ClusterMaintenanceRuns` | Reconcile + reindex audit rows (started/finished/items/actor). |
| `BoatListings.LastIndexedAt` | Drives the embedding-coverage card on the Health page and the staleness threshold used by the maintenance jobs. |

## Backend

### Admin

- `Controllers/Clusters/ClusterAdminController.cs` — `/api/admin/clusters/*`
  read + mutation endpoints, role-gated `AdminOrSuperAdmin`.
- `Controllers/Clusters/ClusterMaintenanceController.cs` —
  `/api/admin/clusters/{reconcile,reindex,maintenance/runs}`.
- `Services/Semantic/Sub/ClusterAdminService.cs` — read implementation:
  overview, list, detail, members, quality (with optional Python true
  silhouette), lineage with Jaccard, insights with price momentum, health.
- `Services/Semantic/Sub/ClusterMutationService.cs` — mutation
  implementation: relabel, merge, split, recompute-centroid, move-items,
  mark-outlier, activate-analysis, discard-analysis, compare-analyses.
- `Services/Semantic/Sub/ClusterMaintenanceService.cs` — reconcile +
  reindex implementation; persists `ClusterMaintenanceRun` audit rows.

### Public

- `Controllers/Clusters/ClusterPublicController.cs` — `/api/clusters/*`
  JWT-authenticated (any logged-in user), proxies the read methods to a
  leaner public DTO:
  - `GET /segments` — paginated segments, drops outliers
  - `GET /{key}/listings` — segment members
  - `GET /{key}/insights` — momentum + top deals
  - `GET /similar/{boatListingId}` — boats in the same active cluster

### Hangfire jobs

- `AutoReclusterJob` — `0 4 * * *`; re-clusters the active catalog if
  no analysis has been created in the last 24h.
- `ClusterDriftReconcileJob` — `0 */6 * * *`; calls
  `ClusterMaintenanceService.ReconcileAsync` so each run is auditable
  via `ClusterMaintenanceRuns`.
- `SemanticIndexReconcileJob` — pre-existing `0 3 * * *` safety-net for
  individual missed boats; not new in this subsystem but documented
  here because the Health page treats it as one of three freshness signals.
- `ClusterDevBootstrapHostedService` — runs in any non-Production
  environment after the dev seeder loads the corpus; triggers exactly
  one initial recluster so `/admin/clusters` boots with real segments.

## Frontend

### Admin

- `frontend/src/routes/admin/clusters/{,browse,[clusterKey],analyses,evolution,health,quality}/+page.svelte`
  — 6-page admin command-center. All share the
  `AdminPage`/`AdminSection`/`AdminEmpty`/`AdminLoading`/`AdminError`
  shell.
- `frontend/src/lib/stores/clusterAdminStore.svelte.ts` — single store
  for every cluster admin slot; SignalR bridge listens for
  `ClusteringStarted`/`Progress`/`Finished`/`ClusterChanged` on
  `SemanticIntelligenceHub`.
- `frontend/src/lib/services/clusterAdminService.ts` — typed wrappers
  for every `/api/admin/clusters/*` endpoint, including the new
  `runReconcile`/`runReindex`/`listMaintenanceRuns`.
- `frontend/src/lib/components/admin/clusters/*.svelte` — the
  detail-page panels (members table, recluster form, merge/split/move
  modals, label-suggest modal, etc.).

### User-facing

- `frontend/src/routes/app/market-map/+page.svelte` — main user
  surface. Consumes `GET /api/clusters/segments` and renders the
  segment rail via `SegmentCard`.
- `frontend/src/lib/components/discovery/SegmentCard.svelte` —
  segment summary card with label, size, median price, 30d momentum.
- `frontend/src/lib/components/discovery/SimilarBoatsPanel.svelte` —
  drop-in panel for boat detail, fetches `GET /api/clusters/similar/{id}`.
- `frontend/src/lib/services/discovery/clusterDiscoveryService.ts` —
  public-surface API client.

## SignalR contract

All cluster broadcasts originate inside `SemanticIntelligenceHub` via
`ISemanticBroadcaster`:

- `ClusteringStarted` `{ analysisId, algorithm, triggeredByUserId, startedAt }`
- `ClusteringProgress` `{ analysisId, percent, stage, message }`
- `ClusteringFinished` `{ analysisId, clusterCount, averageSilhouette, durationMs }`
- `ClusterChanged` `{ clusterKey }` — fires on relabel / merge / split /
  move-items / mark-outlier so the admin browse list patches in place.

Clients join the `cluster-admin` group via
`conn.invoke('SubscribeToClusterAdmin')` on connection up — re-issued
on every `onreconnected`.

## Adding a new cluster operation

1. Add the verb to `IClusterMutationService` + implement in
   `ClusterMutationService.cs`. Persist a row in
   `ClusterOperationAudits` and broadcast `ClusterChanged`.
2. Add the route to `ClusterAdminController.cs` (admin-gated) following
   the existing pattern.
3. Extend `clusterAdminStore` + `clusterAdminService.ts` with the new
   typed wrapper.
4. Wire the UI on the detail page or wherever it belongs.
5. Add an admin-only E2E scenario in `Tests/E2E/Features/Admin/Clusters.feature`.

## Verification

```bash
./scripts/dev.sh down && ./scripts/dev.sh up
sleep 90
curl -s localhost:7107/health | jq '.checks.subsystems'
# Expect: clustering_active_analysis_id !== "none"

./scripts/subsystem-smoke.sh
# Expect: ALL GREEN
```

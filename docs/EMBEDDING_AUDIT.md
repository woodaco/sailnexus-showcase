# Embedding Consumer Audit

**Date:** 2026-05-26
**Trigger:** Wave 9 / W9-11. The atlas `batch_store_atlas_embeddings` ↔
`IndexBatchNowAsync` round-trip was carrying a positional-`success_count`
bug — the .NET caller assumed Python returned successes in the same
order it sent entries, so a mid-batch failure caused later entries to be
stamped as indexed without ever actually being embedded. Fixed for atlas
in W9-5 / W9-6 by adding a per-id `results` map to the Python response
and consuming it in .NET.

This document audits every other consumer of the embedding pipeline for
the same bug class and adjacent risks (silent fallbacks, positional
assumptions, all-or-nothing booleans).

## Bug class

> Treating a single aggregate counter (`success_count`) returned from a
> batched embed call as positional truth: stamping the first N items as
> succeeded and the rest as failed, when in reality Python may have
> succeeded items 1, 3, 5 and failed 2, 4 — leaving the caller's
> `LastIndexedAt` permanently inconsistent with the vector index.

## Consumer inventory

| Domain | Caller (`.NET`) | Python writer | Stores indexing state? | Status |
|---|---|---|---|---|
| Atlas codex | `Services/Atlas/AtlasIndexingService.cs` (`IndexNowAsync`, `IndexBatchNowAsync`) | `scraper_service/services/vector/domain_writers.py::batch_store_atlas_embeddings` | Yes (`CodexEntry.LastIndexedAt`, `IndexVersion`, `IndexFailureCount`) | **verified-fixed** (W9-5 + W9-6) |
| Boat listings | `Services/Semantic/BoatIndexingService.cs` (`IndexNowAsync`, `DeleteNowAsync`) | `scraper_service/services/vector/domain_writers.py::batch_store_listing_embeddings` + `store_listing_embedding` | Yes (`BoatListing.LastIndexedAt`, `IndexVersion`, `IndexFailureCount`) | **verified-clean** — see notes |
| Pattern learning (extraction patterns, URL patterns) | None (Python-only writer; written from inside the scraper for adaptive learning) | `store_extraction_pattern`, `store_url_pattern` | No (the writes are search-only, no stamping back to a SQL row) | **verified-clean** |
| Boat specs (enrichment) | Python-only consumer; `find_boat_specifications` is read-only | `store_boat_spec_embedding` (single, not batched) | No | **verified-clean** |
| Voyage / journey timeline | None — voyage events are emitted to the Journey feed and stored in SQL only; no embeddings are generated for voyages. | n/a | n/a | **n/a** (no embedding consumer) |
| Market intelligence (deals, segments) | None — `scraper_service/semantic/market_intelligence_analyzer.py` consumes embeddings of listings via `find_similar_listings` but does not write or stamp anything | n/a | n/a | **n/a** (read-only consumer of listing embeddings) |
| Recommendations | `Managers/Concrete/Recommendations/BoatSimilarityManager.cs` uses `SemanticSearchClient.SearchSimilarListingsAsync` (read-only) | n/a | n/a | **n/a** (read-only) |
| Clustering | `Services/Semantic/ClusterMaintenanceService.cs` triggers enqueue of `BoatIndexingService` rebuilds; no direct batch embed | n/a | n/a | **verified-clean** |

## Notes — Boat listings

`BoatIndexingService` only ever sends **single-listing batches** (each
listing goes through `IndexNowAsync` after Hangfire dispatch — there is
no `IndexBatchNowAsync` on the boat side, only `EnqueueBatchIndexAsync`
which fans out to N single-item jobs). The positional success-count
bug is therefore latent in `BoatIndexingService`: the response-parser
treats `success_count == 0` as the failure signal, which is correct for
a batch of 1.

If `BoatIndexingService` ever grows a true batch path (e.g. a "rebuild
the whole index" sweep that posts 100 listings in one HTTP call), it
will need the same fix applied to `AtlasIndexingService.IndexBatchNowAsync`
— consume the per-id `results` map from Python. Tracking that as a
follow-up risk rather than a current bug.

Python's `batch_store_listing_embeddings` currently returns:

```python
{
    'total': total,
    'success_count': success_count,
    'fail_count': fail_count,
    'errors': errors[:10],
}
```

i.e. no per-id `results` map. **If/when a batch consumer is added in
.NET, also extend the Python listing writer with a per-id `results` map
mirroring the atlas writer (W9-5).** That change is symmetric to W9-5
and is the only outstanding follow-up from this audit.

## Notes — Pattern learning

`store_extraction_pattern` and `store_url_pattern` are Python-internal
writes from the adaptive-learning loop (Crawl4AI quality-signal capture).
They do not have any SQL-side `LastIndexedAt` to stamp, and Qdrant
itself is the source of truth for these patterns. No bug class
applies.

## Recommendation

1. **No-op required** — the only consumer with a latent bug class
   surface area is the boat-listings batch path, and it is currently
   unused (each listing routes through `IndexNowAsync`).
2. **If a batch boat-rebuild ships**, ship the Python per-id `results`
   map in `batch_store_listing_embeddings` at the same time and consume
   it from .NET. The atlas fix is the template — same JSON property
   name (`results`), same `Dictionary<int, bool>` shape.
3. **Schema documentation**: the Python embed responses should be
   formalised as a Pydantic response model so this audit doesn't drift
   with future writer additions. Captured as future-work.

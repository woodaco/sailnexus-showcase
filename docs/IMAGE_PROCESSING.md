# Image Processing

How boat images flow from a scraped listing URL to a content-
addressable, vision-analyzed, lazy-served asset in the SPA. Two
sweep jobs, one storage abstraction, four backends, and a vision-
analysis hop.

## Two-stage pipeline

```
Python extracts image URLs from a listing
    ↓ (URLs land on scraper:listings stream)
.NET ListingImage rows created with IsStored = false
    ↓ UnprocessedImageSweepJob (every 30 min)
    ↓   → enqueues ListingImageProcessingJob per listing
    ↓     ContentAddressableImageStorage downloads → SHA256 → stores
    ↓       sets IsStored = true, ContentHash = <hash>
    ↓
BoatImage rows accumulate per boat, IsAnalyzed = false
    ↓ UnanalyzedBoatImageSweepJob (every 2 h, batch 50)
    ↓   → enqueues BoatImageAnalysisJob per boat
    ↓     Vision LLM produces: quality score, alt text, focal point, primary-candidate flag
    ↓       sets IsAnalyzed = true
    ↓
Frontend requests /api/images/{contentHash}?size=...
    └ ContentAddressableImageStorage serves the resized variant from cache.
```

**"Unprocessed" vs "Unanalyzed"** — different state machines:

- **Unprocessed** = image URL known, bytes not downloaded yet
  (`ListingImage.IsStored = false`).
- **Unanalyzed** = bytes stored, vision model hasn't seen it yet
  (`BoatImage.IsAnalyzed = false`).

## Entities

### `BoatImage` (`Models/Boats/BoatImage.cs`)

| Group | Fields |
|---|---|
| Identity | `Id`, `BoatId`, `Url` (original source URL), `LocalPath`, `MimeType`, `FileFormat`, `SizeInBytes`, `Width`, `Height` |
| Content addressing | `ContentHash` (SHA-256, first 32 chars), `StoragePath` (relative: `ab/cd/hash.jpg`), `IsStored`, `StorageError` (nullable; transient errors retry, permanent ones don't) |
| Computed URLs | `ContentUrl` = `/api/images/{ContentHash}`, `ThumbnailUrl` |
| Vision analysis | `QualityScore` (0–100), `AiGeneratedAltText`, `IsPrimaryCandidate`, `AnalysisConfidence` (0.0–1.0), `AnalyzedDate`, `IsAnalyzed`, `FocalPointX`, `FocalPointY` |
| Display | `DisplayOrder`, `IsPrimary`, `ImageType` (`Profile`, `Interior`, `SailPlan`, `Brochure`, …) |

`ListingImage` is the per-listing sibling, used during ingest before
images are linked to a normalized `BoatImage`. Same content-hashing.

### `ImageProcessingConfiguration` (single-row, DB-driven)

All knobs editable at runtime via
`ImageProcessingConfigurationController`:

| Setting | Default |
|---|---|
| `StorageType` | `Local | Azure | S3 | GCS` (default `Local`) |
| `MaxConcurrentDownloads` | 10 |
| `ImageDownloadTimeout` | 30s |
| `ImageDownloadRetryAttempts` | 3 |
| `MaxConcurrentProcessing` | 4 |
| `ImageQuality` | 85 (1–100) |
| `OutputFormat` | `webp` (`webp | jpeg | png | avif`) |
| `WatermarkText` | nullable |
| `BackgroundProcessingInterval` | 30s |
| `BackgroundBatchSize` | 10 |
| `MaxConcurrentUploads` | 5 |
| `MaxImageSizeBytes` | 50 MB |
| `EnableUrlValidation` | true |
| `UrlValidationTimeout` | 4s |
| `AllowDownloadOnValidationTimeout` | configurable |
| `VisionAnalysisModel` | `LlmDefaults.VisionModelName` |
| `MaxConcurrentVisionAnalysis` | 2 |
| `VisionAnalysisTimeout` | 60s |
| `AutoSetPrimaryImage` | true |
| `AutoReorderImages` | true |
| `MinQualityScore` | 30 |

Per-backend secrets (Azure connection string, AWS access keys, GCS
service-account JSON) live in `.env` and route through
[SECRETS.md](./SECRETS.md) — they're never persisted to the DB.

## Storage — content-addressable, 4 backends

`Services/Boats/ContentAddressableImageStorage.cs` is the only
storage interface. Every backend does:

1. **Download** the image from `Url` (with timeout + retry).
2. **Hash** with SHA-256, take first 32 hex chars → `ContentHash`.
3. **Skip** if a row with that hash already exists →
   `StoragePath` reused → **dedup is automatic**.
4. **Store** at `<base>/ab/cd/<hash>.<ext>` (2-level shard).
5. **Generate** resized variants on demand:
   `thumbnail | small | medium | large | original`.
6. **Serve** via `GET /api/images/{contentHash}?size=…` with a 24h
   `Cache-Control: public, max-age=86400` header.

The four backends:

- **Local**: `LocalImagePath` (defaults to `wwwroot/images/`),
  served by ASP.NET. Used in dev + small home-server prod.
- **Azure**: `AzureContainerName` + `AzureConnectionString`. Blob
  storage.
- **S3**: `AwsRegion`, `AwsBucketName`, AWS access keys (via env).
- **GCS**: `GcsProjectId`, `GcsBucketName`, service-account JSON.

Optional CDN base URL prefixes every served URL — operationally
recommended for Azure / S3 / GCS, optional for Local.

## Vision analysis

The vision endpoint lives on the **Python side** (the LLM runtime
keeps the GGUF or external vision model close to the inference
loop). Flow:

1. `BoatImageAnalysisJob` (Hangfire, queue `analysis`, 900s timeout)
   reads the image bytes from storage and POSTs to the scraper's
   `/vision` endpoint via `IPythonScraperHttpClient`.
2. Python's vision adapter dispatches via `LlmTransport`
   (see [LLM_RUNTIME.md](./LLM_RUNTIME.md)). Vision-capable
   `LlmServer` / `LlmProvider` rows are eligible.
3. Response: `quality_score`, `alt_text`, `is_primary_candidate`,
   `analysis_confidence`, `focal_point_x`/`y`.
4. Job writes to `BoatImage` + flips `IsAnalyzed = true`.
5. If `AutoSetPrimaryImage = true`, the highest-scoring
   `IsPrimaryCandidate` image for that boat is marked `IsPrimary`.
6. If `AutoReorderImages = true`, `DisplayOrder` is reset by
   `(QualityScore DESC, IsPrimary DESC)`.

`BoatAIAnalysisController` (`/api/boats/{id}/ai-analysis`) exposes
the deeper PRO+ analyses (condition, market, negotiation,
authenticity) which fan out via `IListingAnalysisOrchestrator` onto
the `aianalysis` Hangfire queue and broadcast completion on
`NotificationHub` per-user groups.

## Sweep jobs

### `UnprocessedImageSweepJob`

- Schedule: every 30 min (queue `images`).
- Query: `ListingImages WHERE IsStored = false AND (StorageError IS NULL OR
  StorageError.UpdatedAt < NOW - 1 day)`. Stale errors are reset to
  retry; in-flight rows are skipped.
- Enqueues a `ListingImageProcessingJob` per listing (batched).

### `UnanalyzedBoatImageSweepJob`

- Schedule: every 2 h (queue `analysis`, 900s timeout).
- Query: `BoatImages WHERE IsAnalyzed = false AND IsActive = true`.
- Batch size: 50 boats per sweep.
- Enqueues a `BoatImageAnalysisJob` per boat.

Both are idempotent — re-running them is safe.

## Controller surface

`ImagesController` (`/api/images`, mostly admin-only):

| Endpoint | Purpose |
|---|---|
| `GET /{contentHash}?size=…` | Serve cached image variant (24h public cache) |
| `GET /listing/{listingId}` | List all images for a listing (5min cache) |
| `POST /listing/{listingId}/process` | Trigger storage |
| `GET /listing/{listingId}/status` | Storage status |
| `POST /listing/{listingId}/analyze` | Trigger vision analysis |
| `GET /listing/{listingId}/analysis-status` | Vision status |
| `GET /proxy/{boatImageId}` | On-demand fetch + store for boat-model images (24h cache) |

Bulk + stats endpoints exist for admin dashboards.

## Frontend

- API client calls `/api/images/listing/{id}` for the gallery.
- Components under `frontend/src/lib/components/images/` (lazy
  loader + zoom + lightbox).
- Lazy-loaded variants via `?size=` parameter — `srcset` driven
  from `ContentUrl` + size suffix.
- SignalR `NotificationHub` events fire on vision-analysis
  completion so the gallery can re-fetch + re-sort.

## File map

| Concern | Path |
|---|---|
| Entity | `Models/Boats/BoatImage.cs`, `Models/Boats/ListingImage.cs` |
| Config | `Models/Configuration/ImageProcessingConfiguration.cs` |
| Storage | `Services/Boats/ContentAddressableImageStorage.cs` |
| Listing job | `Jobs/ListingImageProcessingJob.cs` |
| Sweep (unprocessed) | `Jobs/UnprocessedImageSweepJob.cs` |
| Sweep (unanalyzed) | `Jobs/UnanalyzedBoatImageSweepJob.cs` |
| Vision job | `Jobs/BoatImageAnalysisJob.cs` |
| Controller | `Controllers/Boats/ImagesController.cs`, `BoatAIAnalysisController.cs`, `ImageProcessingConfigurationController.cs` |
| Frontend | `frontend/src/lib/components/images/` |

## Gotchas

- **Don't bypass `ContentAddressableImageStorage`** — direct file
  writes from elsewhere break dedup and the URL-resolution
  contract. Every storage write goes through this service.
- **`StorageError` is sticky**. If an image hits a permanent error
  (404, oversized, format unsupported), it won't retry. To force
  retry, clear `StorageError` on the row and rerun the sweep.
- **Vision is rate-limited per model**. The
  `MaxConcurrentVisionAnalysis` knob bounds parallelism *across the
  whole instance* — bumping it without bumping the vision server's
  concurrent-batch limit causes queue thrash.
- **`dataprotection-keys` volume protects encrypted image-source
  secrets** (S3 keys, GCS JSON) — back it up alongside SQL. Losing
  it makes existing rows unreadable until you re-enter the secrets.

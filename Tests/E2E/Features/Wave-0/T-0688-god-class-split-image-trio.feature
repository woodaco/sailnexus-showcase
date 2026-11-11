# @ignore: every scenario asserts on Hangfire enqueues, wwwroot/images bytes,
# @ignore: content-hash variants or seeded listing photos — none of which the
# @ignore: E2E stack seeds or exposes to the harness. The three managers are
# @ignore: covered by Tests/Unit (ImageManager*, ImageStorageService*,
# @ignore: ContentAddressableImageStorage*). Re-enable per scenario as fixtures
# @ignore: and admin surfaces land.
@e2e @images @god-class-split @p1 @t-0688 @ignore
Feature: Image trio split out of the /Sub/ partial scheme
  As an integration of the boat-detail / admin SPA with the .NET backend
  I want every endpoint that used to be served by the three image
  partial-class gods
    Managers/Concrete/ImageManager.cs
      + Managers/Concrete/Image/ImageManager.{Boats,Listings}.cs
    Services/Boats/ImageStorageService.cs
      + Services/Boats/Sub2/ImageStorageService.{CrudAndUrls,ProviderHelpers,SyncAndCleanup,Upload}.cs
    Services/Boats/ContentAddressableImageStorage.cs
      + Services/Boats/Sub3/ContentAddressableImageStorage.{AdminAndStats,Download,Paths,Storage}.cs
  to keep serving its original URL after the T-0688 refactor split each
  god into narrow interfaces:

  ImageManager → 5 narrow managers under Managers/Abstract/Images/
    IListingImageQueryManager       (GetListingImagesAsync,
                                     GetImageProcessingStatusAsync,
                                     GetImageStatsAsync)
    IListingImageProcessingManager  (ProcessListingImagesAsync,
                                     BulkProcessImagesAsync,
                                     UploadImagesAsync)
    IListingImageRetryManager       (RetryFailedImagesAsync,
                                     RetryFailedListingImagesAsync)
    IListingImageAnalysisManager    (AnalyzeAndReorderImagesAsync,
                                     GetImageAnalysisStatusAsync)
    IBoatImageManager               (GetBoatImagesAsync, CreateBoatImageAsync,
                                     UpdateBoatImageAsync, DeleteBoatImageAsync,
                                     SetPrimaryBoatImageAsync, ProcessBoatImagesAsync,
                                     UploadBoatImagesAsync, AnalyzeBoatModelImagesAsync)

  ImageStorageService → 4 narrow services under Services/Boats/CloudStorage/
                        + 1 internal shared client provider
    ICloudImageUploader             (UploadImageAsync, UploadImagesAsync)
    ICloudImageReader               (GetImageUrlAsync, GetCdnUrlAsync, ImageExistsAsync)
    ICloudImageDeleter              (DeleteImageAsync)
    ICloudStorageSync               (SyncToCloudAsync, CleanupStorageAsync)
    + ICloudStorageProviderClients  (internal — shared Azure/S3/GCS clients
                                     + config cache + upload semaphore)
    + CloudStorageProviderHelpers   (internal static — per-provider
                                     Azure/S3/GCS/Local upload/delete/url/exists)

  ContentAddressableImageStorage → 5 narrow services under Services/Boats/ContentStorage/
    IContentAddressablePaths            (ComputeContentHash, GetStoragePath,
                                         GetFullPath, GetImageUrl,
                                         FindExistingImageAsync, BasePath)
    IContentAddressableImageWriter      (StoreImageAsync)
    IContentAddressableImageReader      (GetResizedImageAsync — on-demand resize)
    IContentAddressableImageDownloader  (DownloadAndStoreAsync × 2 —
                                         3-tier direct → FlareSolverr → Python)
    IContentAddressableImageAdmin       (DeleteImageAsync, GetStorageStatsAsync)
    + ContentAddressablePathUtils       (internal static — pure hashing,
                                         path layout, CDN-domain stripping,
                                         MIME / extension helpers)

  So that ImagesController (still single, flat — no partials),
  BoatsController (boat-image surface), ImageAnalysisJob,
  ListingImageProcessingJob, BoatSeeder, and SystemJobExecutorService
  keep hitting the same DB rows, returning the same wire shapes, and
  invoking the same 3-tier download pipeline that the boat-detail SPA
  + admin storage-stats card depend on.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IListingImageQueryManager — listing images for a boat-detail page
  # GET /api/images/listing/{listingId} — formerly served by
  # ImageManager.Listings.cs's GetListingImagesAsync on the god IImageManager.
  # Now served by IListingImageQueryManager.GetListingImagesAsync.
  # [AllowAnonymous] on this route (public boat-detail), so a 401 here
  # would be a regression in the auth gate.
  # ===========================================

  @smoke @p1
  Scenario: Listing images endpoint still hydrates after the manager split
    When I navigate to a boat detail page with stored images
    Then the listing images carousel should render the photos

  # ===========================================
  # IListingImageQueryManager — image stats card
  # GET /api/images/stats — formerly served by
  # ImageManager.Listings.cs's GetImageStatsAsync on the god IImageManager
  # (which delegated to ContentAddressableImageStorage.GetStorageStatsAsync).
  # Now served by IListingImageQueryManager.GetImageStatsAsync which calls
  # the narrow IContentAddressableImageAdmin.GetStorageStatsAsync — the
  # cross-class wiring is the load-bearing part of this scenario.
  # ===========================================

  @p1
  Scenario: Admin image-stats card still loads after the split
    When I navigate to the admin image-stats page
    Then the image stats card should display total / stored / size

  # ===========================================
  # IListingImageQueryManager — per-listing processing status
  # GET /api/images/listing/{listingId}/status — formerly served by
  # ImageManager.Listings.cs's GetImageProcessingStatusAsync on the god.
  # Now served by IListingImageQueryManager.GetImageProcessingStatusAsync.
  # ===========================================

  @p1
  Scenario: Per-listing image-processing status still renders after the split
    When I open the image-processing status for a known listing
    Then the processing status panel should show downloaded / total counts

  # ===========================================
  # IListingImageProcessingManager — single-listing processing
  # POST /api/images/listing/{listingId}/process — formerly served by
  # ImageManager.Listings.cs's ProcessListingImagesAsync on the god.
  # Now served by IListingImageProcessingManager.ProcessListingImagesAsync
  # which depends on the narrow IContentAddressableImageDownloader.
  # ===========================================

  @p1
  Scenario: Single-listing image processing still completes after the split
    When I trigger image processing for a known listing
    Then the processing response should report the download counts

  # ===========================================
  # IListingImageProcessingManager — bulk fan-out via Hangfire
  # POST /api/images/bulk-process — formerly served by
  # ImageManager.Listings.cs's BulkProcessImagesAsync on the god.
  # Now served by IListingImageProcessingManager.BulkProcessImagesAsync
  # which enqueues ListingImageProcessingJob via Hangfire.
  # ===========================================

  @p1
  Scenario: Bulk image processing still enqueues Hangfire jobs after the split
    When I trigger bulk image processing for a small set of listings
    Then a Hangfire job should be enqueued per listing

  # ===========================================
  # IListingImageRetryManager — clear errors + re-enqueue
  # POST /api/images/retry-failed — formerly served by
  # ImageManager.Boats.cs's RetryFailedImagesAsync on the god (yes — the
  # listing-side retry path was co-resident with the boat code in the
  # old split). Now served by IListingImageRetryManager.
  # ===========================================

  @p1
  Scenario: Retry-failed-images endpoint still clears errors after the split
    When I trigger the failed-images retry endpoint
    Then any pre-existing storage errors should be cleared on those rows

  # ===========================================
  # IListingImageRetryManager — per-listing retry
  # POST /api/images/listing/{listingId}/retry-failed — formerly served
  # by ImageManager.Boats.cs's RetryFailedListingImagesAsync. Now served
  # by IListingImageRetryManager.RetryFailedListingImagesAsync.
  # ===========================================

  @p1
  Scenario: Per-listing retry-failed still enqueues a single reprocess job
    When I trigger the per-listing retry-failed endpoint
    Then exactly one Hangfire job should be enqueued for that listing

  # ===========================================
  # IListingImageAnalysisManager — LLM analysis trigger
  # POST /api/images/listing/{listingId}/analyze — formerly served by
  # ImageManager.Boats.cs's AnalyzeAndReorderImagesAsync on the god. Now
  # served by IListingImageAnalysisManager.AnalyzeAndReorderImagesAsync —
  # ImageAnalysisJob is the actual LLM call.
  # ===========================================

  @p1
  Scenario: Image-analysis trigger still queues the LLM job after the split
    When I trigger image analysis for a listing with stored images
    Then the response should indicate the analysis job was queued

  # ===========================================
  # IListingImageAnalysisManager — analysis status
  # GET /api/images/listing/{listingId}/analysis-status — formerly served
  # by ImageManager.Boats.cs's GetImageAnalysisStatusAsync. Now served by
  # IListingImageAnalysisManager.GetImageAnalysisStatusAsync.
  # ===========================================

  @p1
  Scenario: Image-analysis status endpoint still hydrates after the split
    When I open the image-analysis status for a listing
    Then the analysis status panel should report analyzed / pending counts

  # ===========================================
  # IBoatImageManager — boat-model image surface
  # GET /api/boats/{id}/images — formerly served by ImageManager.Boats.cs's
  # GetBoatImagesAsync on the god IImageManager. Now served by the narrow
  # IBoatImageManager.GetBoatImagesAsync. The boat-detail catalog page
  # depends on this.
  # ===========================================

  @smoke @p1
  Scenario: Boat-model images endpoint still hydrates after the manager split
    When I navigate to a boat catalog detail page
    Then the boat images gallery should render

  # ===========================================
  # IBoatImageManager — primary-image toggle write
  # POST /api/boats/{id}/images/{imageId}/primary — formerly served by
  # ImageManager.Boats.cs's SetPrimaryBoatImageAsync on the god. Now
  # served by IBoatImageManager.SetPrimaryBoatImageAsync — exercises the
  # write + audit-trail path through the narrow manager.
  # ===========================================

  @p1
  Scenario: Setting a boat's primary image still writes + audits after the split
    When I set a known boat's primary image via the admin UI
    Then the IsPrimary flag should flip and an audit-trail entry should be recorded

  # ===========================================
  # IBoatImageManager — boat-image enqueued Hangfire job (BoatSeeder
  # path). BoatSeeder uses _backgroundJobClient.Enqueue<IBoatImageManager>
  # (formerly <IImageManager>) to process newly-seeded boats. The
  # generic-type identity of the enqueued job is the load-bearing thing
  # here: a mismatch would mean Hangfire can't find the handler at
  # dequeue time and the job sits in the queue forever.
  # ===========================================

  @p1
  Scenario: Seeded boats still receive a queued ProcessBoatImages job after the split
    When I seed a fresh boat with image URLs
    Then a Hangfire ProcessBoatImages job should be enqueued via IBoatImageManager

  # ===========================================
  # ICloudImageUploader — avatar upload write path
  # POST /api/users/me/avatar — formerly served by UserManager →
  # IImageStorageService.UploadImageAsync. UserManager now depends on the
  # narrow ICloudImageUploader instead. End-to-end: the avatar URL on the
  # returned user profile must match what the chosen cloud-storage
  # backend produced.
  # ===========================================

  @smoke @p1
  Scenario: Avatar upload still resolves to a storage URL after the split
    When I upload a new avatar image as a logged-in user
    Then my profile should reflect the new avatar URL

  # ===========================================
  # IContentAddressableImageReader — content-hash byte serving
  # GET /api/images/{contentHash}?size=medium — formerly served by
  # ImagesController → IContentAddressableImageStorage.GetResizedImageAsync.
  # Now served via the narrow IContentAddressableImageReader. The 32-hex
  # content-hash route + the 5-size variant set (thumbnail/small/medium/
  # large/original) must keep round-tripping the same bytes.
  # [AllowAnonymous] — public CDN-style endpoint.
  # ===========================================

  @smoke @p1
  Scenario: Content-hash image route still serves resized variants after the split
    When I request a stored image by content hash at the "medium" size
    Then the response should be a webp image with the medium dimensions

  # ===========================================
  # IContentAddressableImageDownloader — 3-tier fallback pipeline
  # ImagesController.ProxyBoatImage uses
  # IContentAddressableImageDownloader.DownloadAndStoreAsync to refresh
  # cold boat-model images. The downloader internally cascades direct →
  # FlareSolverr → Python. The split must preserve all three tiers and
  # the per-domain failure-cache behaviour.
  # ===========================================

  @p1
  Scenario: Boat-image proxy still downloads + caches after the split
    When I request a not-yet-cached boat image via /api/images/proxy/{id}
    Then the bytes should be persisted under wwwroot/images/content and re-served

  # ===========================================
  # IContentAddressableImageAdmin — storage-stats card + maintenance job
  # SystemJobExecutorService.ExecuteImageMaintenanceJobAsync used
  # IContentAddressableImageStorage.GetStorageStatsAsync. Now uses the
  # narrow IContentAddressableImageAdmin. /api/images/storage/stats on
  # ImagesController shares the same dep.
  # ===========================================

  @p1
  Scenario: Storage-stats card and maintenance job still resolve stats after the split
    When I navigate to the admin storage-stats page
    Then the storage stats card should display total files / size / dedup ratio

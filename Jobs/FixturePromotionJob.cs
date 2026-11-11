using System.Net.Http.Json;
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Fixtures;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Extraction;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Hangfire job that materializes a promoted fixture on disk via the Python
/// scraper service. The job reads the stored HTML (from
/// <see cref="DomReplayCaptureService"/>), capture metadata, and listing
/// fields directly inside the backend, assembles a complete payload, and
/// POSTs it to Python's <c>/api/v1/fixtures/promote</c> endpoint.
///
/// This avoids the earlier architecture where Python would call back into
/// the backend to fetch HTML — those endpoints live behind admin role auth
/// and Python only has API key credentials, so the round-trip would 401.
/// Centralizing the reads in the backend also halves the HTTP chatter and
/// eliminates the separate completion callback: the Hangfire job interprets
/// Python's HTTP response and updates the <see cref="PromotedFixture"/> row
/// directly.
/// </summary>
public class FixturePromotionJob
{
    private const string StatusFailed = "failed";
    private const string StatusCaptured = "captured";
    private const int PythonPromoteTimeoutSeconds = 120;
    private const int ErrorBodyMaxLength = 500;

    private readonly IPromotedFixtureRepository _repo;
    private readonly IDomReplayCaptureService _domReplayService;
    private readonly IExtractionPipelineCaptureRepository _captureRepo;
    private readonly IListingRepository _listingRepo;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<FixturePromotionJob> _logger;

    public FixturePromotionJob(
        IPromotedFixtureRepository repo,
        IDomReplayCaptureService domReplayService,
        IExtractionPipelineCaptureRepository captureRepo,
        IListingRepository listingRepo,
        IPythonScraperHttpClient pythonClient,
        IHubContext<ScraperHub> hubContext,
        ILogger<FixturePromotionJob> logger)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _domReplayService = domReplayService ?? throw new ArgumentNullException(nameof(domReplayService));
        _captureRepo = captureRepo ?? throw new ArgumentNullException(nameof(captureRepo));
        _listingRepo = listingRepo ?? throw new ArgumentNullException(nameof(listingRepo));
        _pythonClient = pythonClient ?? throw new ArgumentNullException(nameof(pythonClient));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [AutomaticRetry(Attempts = 2)]
    [Queue("monitoring")]
    public async Task RunAsync(int promotedFixtureId)
    {
        var row = await _repo.GetByIdAsync(promotedFixtureId);
        if (row is null)
        {
            _logger.LogWarning("FixturePromotionJob: row {Id} not found — nothing to do", promotedFixtureId);
            return;
        }

        // Respect idempotency: only Pending or (retry of) Failed should run.
        if (row.Status is not (PromotedFixtureStatus.Pending or PromotedFixtureStatus.Failed))
        {
            _logger.LogInformation(
                "FixturePromotionJob: row {Id} is in status {Status}, skipping",
                row.Id, row.Status);
            return;
        }

        if (row.ExtractionCaptureId is null || row.BoatListingId is null)
        {
            await _repo.MarkFailedAsync(row.Id, "Missing ExtractionCaptureId or BoatListingId on promotion row");
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            return;
        }

        // 1. Decompress HTML from the backend's DomReplayCapture store.
        //    This is the exact HTML the production scraper rendered (same
        //    FlareSolverr cookies, same JS expansion state), which is the
        //    whole point of promotion vs. re-fetching.
        string? html;
        try
        {
            html = await _domReplayService.GetDecompressedHtmlAsync(row.ExtractionCaptureId.Value);
        }
        catch (Exception ex)
        {
            var msg = $"HTML decompression failed: {ex.Message}";
            await _repo.MarkFailedAsync(row.Id, msg);
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            throw; // Hangfire retry — transient decompression bugs should not permanently kill the row.
        }

        if (string.IsNullOrEmpty(html))
        {
            // No DOM replay capture exists. Mark Failed and do NOT throw —
            // retrying won't bring HTML into existence.
            await _repo.MarkFailedAsync(
                row.Id,
                $"No DOM replay HTML stored for extraction capture {row.ExtractionCaptureId}. " +
                "Promotion requires HasVisualCapture=true.");
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            return;
        }

        // 2. Capture + listing for metadata and ground truth.
        var capture = await _captureRepo.GetByIdAsync(row.ExtractionCaptureId.Value);
        var listing = await _listingRepo.GetByIdAsync(row.BoatListingId.Value);

        if (listing is null)
        {
            await _repo.MarkFailedAsync(
                row.Id,
                $"BoatListing {row.BoatListingId} not found — cannot build ground truth");
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            return;
        }

        // 3. DomReplay metadata (page title, captured-at timestamp).
        var domReplayMeta = await _domReplayService.GetMinimalByCaptureIdAsync(row.ExtractionCaptureId.Value);

        // 4. Build the complete payload Python needs. Python never calls
        //    back into the backend — everything required to write the
        //    fixture files is here.
        var payload = new
        {
            promoted_fixture_id = row.Id,
            boat_listing_id = row.BoatListingId.Value,
            extraction_capture_id = row.ExtractionCaptureId.Value,
            site = row.Site,
            fixture_name = row.FixtureName,
            source_url = row.SourceUrl,
            page_title = domReplayMeta?.PageTitle,
            captured_at = domReplayMeta?.CapturedAt ?? capture?.CapturedAt,
            quality_score = capture?.QualityScore,
            quality_level = capture?.QualityLevel,
            html = html,
            ground_truth = BuildGroundTruth(listing),
            // Frontier metadata — traces back to the URL scoring decision
            // that chose this page. Stored in metadata.json so fixture
            // re-extraction can validate URL classification accuracy and
            // feed results back into the pattern learning store.
            frontier_score = capture?.FrontierScore,
            frontier_category = capture?.FrontierCategory,
            frontier_score_tier = capture?.FrontierScoreTier,
            frontier_template_hash = capture?.FrontierTemplateHash,
        };

        // 5. POST to Python. Python responds success/failure, no separate
        //    completion callback.
        using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(PythonPromoteTimeoutSeconds));

        try
        {
            var response = await client.PostAsJsonAsync(
                _pythonClient.BuildUrl("/api/v1/fixtures/promote"),
                payload);

            if (response.IsSuccessStatusCode)
            {
                PromoteResponse? result = null;
                try { result = await response.Content.ReadFromJsonAsync<PromoteResponse>(); }
                catch (Exception parseEx)
                {
                    _logger.LogWarning(parseEx,
                        "Python /promote returned 2xx but unparseable body for {Id}", row.Id);
                }

                await _repo.MarkCapturedAsync(row.Id, result?.HtmlSizeBytes ?? 0);
                await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusCaptured);
                _logger.LogInformation(
                    "FixturePromotionJob: {Id} captured ({Site}/{Name}, {Bytes} bytes)",
                    row.Id, row.Site, row.FixtureName, result?.HtmlSizeBytes);
                return;
            }

            var body = await response.Content.ReadAsStringAsync();
            var error = $"Python /promote returned {(int)response.StatusCode}: {Trim(body, ErrorBodyMaxLength)}";
            await _repo.MarkFailedAsync(row.Id, error);
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            throw new InvalidOperationException(error);
        }
        catch (OperationCanceledException)
        {
            var msg = $"Python /promote timed out after {PythonPromoteTimeoutSeconds}s";
            await _repo.MarkFailedAsync(row.Id, msg);
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            throw;
        }
        catch (HttpRequestException ex)
        {
            var msg = $"Python unreachable: {ex.Message}";
            await _repo.MarkFailedAsync(row.Id, msg);
            await BroadcastAsync(SignalRMethods.Fixtures.FixturePromotionComplete, row.Id, StatusFailed);
            throw;
        }
    }

    /// <summary>
    /// Project the moderator-approved BoatListing fields into the same
    /// snake_case ground truth schema that <c>tools/capture_manifest.json</c>
    /// uses for curated fixtures. Values that are null on the listing are
    /// still included (as JSON nulls) so the shape is stable across fixtures.
    /// </summary>
    private static Dictionary<string, object?> BuildGroundTruth(BoatListing l) => new()
    {
        ["year"] = l.Year,
        ["make"] = l.Make,
        ["model"] = l.Model,
        ["title"] = l.Title,
        ["price"] = l.Price,
        ["price_currency"] = l.Currency,
        ["loa_ft"] = l.LengthOverall,
        ["beam_ft"] = l.Beam,
        ["draft_ft"] = l.Draft,
        ["displacement"] = l.Displacement,
        ["hull_material"] = l.HullMaterial,
        ["engine_make"] = l.EngineMake,
        ["engine_model"] = l.EngineModel,
        ["engine_hp"] = l.EngineHorsepower,
        ["engine_hours"] = l.EngineHours,
        ["city"] = l.City,
        ["state"] = l.State,
        ["country"] = l.Country,
        ["seller_name"] = !string.IsNullOrWhiteSpace(l.BrokerCompany) ? l.BrokerCompany : l.BrokerName,
    };

    private async Task BroadcastAsync(string method, int promotedFixtureId, string status)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(method, new
            {
                promotedFixtureId,
                status,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast {Method} for promoted fixture {Id}", method, promotedFixtureId);
        }
    }

    private static string Trim(string input, int max)
        => string.IsNullOrEmpty(input) ? string.Empty : (input.Length <= max ? input : input[..max]);

    private class PromoteResponse
    {
        public bool Success { get; set; }
        public long HtmlSizeBytes { get; set; }
        public string? FixturePath { get; set; }
    }
}

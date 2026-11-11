using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Jobs;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Write-path for the semantic index: takes a SQL BoatListing row, builds the payload
/// the Python vector service expects, posts it to <c>/api/v1/semantic/embed-listings</c>,
/// and stamps <c>LastIndexedAt</c>/<c>IndexVersion</c> on success.
///
/// HttpClient is wired via typed client registration in <c>ServiceCollectionExtensions</c>
/// using the shared Python client configuration + <c>PythonScraperAuthHandler</c>, so the
/// API key and BaseAddress come from config exactly like the other Python clients.
/// </summary>
public class BoatIndexingService : IBoatIndexingService
{
    private readonly HttpClient _httpClient;
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BoatIndexingService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public BoatIndexingService(
        HttpClient httpClient,
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        IConfiguration configuration,
        ILogger<BoatIndexingService> logger)
    {
        _httpClient = httpClient;
        _context = context;
        _backgroundJobClient = backgroundJobClient;
        _configuration = configuration;
        _logger = logger;
    }

    private string CurrentEmbeddingVersion =>
        _configuration.GetValue<string>("Semantic:EmbeddingModelVersion") ?? "nomic-embed-text:v1";

    public Task EnqueueIndexAsync(int listingId)
    {
        if (listingId <= 0)
        {
            _logger.LogWarning("EnqueueIndexAsync called with invalid listingId {ListingId}", listingId);
            return Task.CompletedTask;
        }

        _backgroundJobClient.Enqueue<IndexBoatListingJob>(job => job.IndexAsync(listingId));
        return Task.CompletedTask;
    }

    public Task EnqueueBatchIndexAsync(IEnumerable<int> listingIds)
    {
        var ids = listingIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();
        foreach (var id in ids)
        {
            _backgroundJobClient.Enqueue<IndexBoatListingJob>(job => job.IndexAsync(id));
        }
        _logger.LogDebug("Enqueued batch index for {Count} listings", ids.Count);
        return Task.CompletedTask;
    }

    public Task EnqueueDeleteAsync(int listingId)
    {
        if (listingId <= 0) return Task.CompletedTask;
        _backgroundJobClient.Enqueue<IndexBoatListingJob>(job => job.DeleteAsync(listingId));
        return Task.CompletedTask;
    }

    public async Task<IndexResult> IndexNowAsync(int listingId, CancellationToken ct = default)
    {
        // Load listing with every navigation the payload builder needs. Include chain matches
        // the search-text builder so embeddings capture boat model, images, and bluewater data.
        var listing = await _context.BoatListings
            .Include(l => l.Boat)
            .Include(l => l.Images)
            .Include(l => l.BlueWaterRating)
            .FirstOrDefaultAsync(l => l.Id == listingId, ct);

        if (listing == null)
        {
            _logger.LogWarning("IndexNowAsync: listing {ListingId} not found", listingId);
            return new IndexResult(false, "Listing not found", listingId);
        }

        if (listing.IsDeleted || !listing.IsActive)
        {
            // Inactive or soft-deleted rows should not be in the vector index.
            // Delegate to DeleteNowAsync so we keep the store consistent.
            await DeleteNowAsync(listingId, ct);
            return new IndexResult(true, "Listing inactive/deleted - removed from index", listingId);
        }

        var payload = BuildListingPayload(listing);
        var requestBody = new { listings = new[] { payload }, chunk_size = 1 };

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/v1/semantic/embed-listings",
                requestBody,
                JsonOptions,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                await IncrementIndexFailureCountAsync(listingId, ct);
                _logger.LogWarning(
                    "Indexing listing {ListingId} failed with {StatusCode}: {Body}",
                    listingId, response.StatusCode, errorBody);
                throw new HttpRequestException(
                    $"Python embed-listings returned {(int)response.StatusCode}: {errorBody}");
            }

            // Verify the Python response reports at least one successful embedding for our batch of 1.
            var responseJson = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(responseJson);
            var successCount = 0;
            if (doc.RootElement.TryGetProperty("data", out var dataEl)
                && dataEl.TryGetProperty("success_count", out var successEl))
            {
                successCount = successEl.GetInt32();
            }

            if (successCount == 0)
            {
                await IncrementIndexFailureCountAsync(listingId, ct);
                _logger.LogWarning(
                    "Python reported 0 successful embeddings for listing {ListingId}. Response: {Body}",
                    listingId, responseJson);
                return new IndexResult(false, "Python reported 0 successes", listingId);
            }

            var now = DateTime.UtcNow;
            await _context.BoatListings
                .Where(b => b.Id == listingId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.LastIndexedAt, now)
                    .SetProperty(b => b.IndexVersion, CurrentEmbeddingVersion)
                    .SetProperty(b => b.IndexFailureCount, 0),
                    ct);

            _logger.LogDebug("Indexed listing {ListingId} successfully", listingId);
            return new IndexResult(true, null, listingId);
        }
        catch (HttpRequestException)
        {
            // Let Hangfire see the exception for retry/backoff.
            throw;
        }
        catch (Exception ex)
        {
            await IncrementIndexFailureCountAsync(listingId, ct);
            _logger.LogError(ex, "Indexing listing {ListingId} threw unexpectedly", listingId);
            throw;
        }
    }

    /// <summary>
    /// Atomic failure-counter bump via ExecuteUpdateAsync — sidesteps the
    /// BoatListing.RowVersion concurrency token so a parallel writer
    /// (e.g. BoatSeeder bumping LastUpdatedDate) can't crash the save.
    /// </summary>
    private async Task IncrementIndexFailureCountAsync(int listingId, CancellationToken ct)
    {
        await _context.BoatListings
            .Where(b => b.Id == listingId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(b => b.IndexFailureCount, b => b.IndexFailureCount + 1),
                ct);
    }

    public async Task<bool> DeleteNowAsync(int listingId, CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/semantic/embed-listings/{listingId}", ct);
            var ok = response.IsSuccessStatusCode;

            // Clear local tracking even on non-success: if Python says it's not there,
            // treating it as "not indexed" keeps the reconcile job accurate.
            var listing = await _context.BoatListings
                .FirstOrDefaultAsync(l => l.Id == listingId, ct);
            if (listing != null)
            {
                listing.LastIndexedAt = null;
                listing.IndexVersion = null;
                await _context.SaveChangesAsync(ct);
            }

            if (!ok)
            {
                _logger.LogWarning("Python delete-listing returned {StatusCode} for listing {ListingId}",
                    response.StatusCode, listingId);
            }

            return ok;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteNowAsync failed for listing {ListingId}", listingId);
            return false;
        }
    }

    public async Task<SemanticIndexHealth> GetHealthAsync(CancellationToken ct = default)
    {
        // SQL side: aggregate counts with a single round-trip using conditional sums
        var nowMinusOneDay = DateTime.UtcNow.AddDays(-1);
        var sqlStats = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Active = g.Count(),
                Indexed = g.Count(l => l.LastIndexedAt != null),
                Stale = g.Count(l => l.LastIndexedAt != null && l.LastIndexedAt < l.LastUpdatedDate),
                NeverIndexed = g.Count(l => l.LastIndexedAt == null),
                Failed = g.Count(l => l.IndexFailureCount > 0),
                LastIndexed = g.Max(l => l.LastIndexedAt)
            })
            .FirstOrDefaultAsync(ct);

        var health = new SemanticIndexHealth
        {
            ActiveListingCount = sqlStats?.Active ?? 0,
            IndexedCount = sqlStats?.Indexed ?? 0,
            StaleCount = sqlStats?.Stale ?? 0,
            NeverIndexedCount = sqlStats?.NeverIndexed ?? 0,
            FailedCount = sqlStats?.Failed ?? 0,
            LastIndexedAt = sqlStats?.LastIndexed,
            VectorServiceAvailable = false
        };

        // Python side: best-effort call, don't crash the admin page if Python is down.
        try
        {
            var response = await _httpClient.GetAsync("/api/v1/semantic/index-stats", ct);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("data", out var data))
                {
                    health.VectorServiceAvailable = true;
                    if (data.TryGetProperty("point_count", out var pc) && pc.ValueKind == JsonValueKind.Number)
                        health.VectorPointCount = pc.GetInt32();
                    if (data.TryGetProperty("embedding_model", out var em) && em.ValueKind == JsonValueKind.String)
                        health.EmbeddingModel = em.GetString();
                    if (data.TryGetProperty("embedding_dimension", out var ed) && ed.ValueKind == JsonValueKind.Number)
                        health.EmbeddingDimension = ed.GetInt32();
                    if (data.TryGetProperty("mode", out var md) && md.ValueKind == JsonValueKind.String)
                        health.VectorMode = md.GetString();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to fetch Python index-stats for health snapshot");
        }

        return health;
    }

    /// <summary>
    /// Build the payload dict sent to Python /embed-listings for a single listing.
    /// Mirrors the fields <c>store_listing_embedding</c> stores in the Qdrant payload so
    /// the vector search can filter on them (price, year, length, make, state, etc.).
    /// </summary>
    private static Dictionary<string, object?> BuildListingPayload(BoatListing listing)
    {
        var imageUrl = listing.MainImageUrl
            ?? listing.Images?.FirstOrDefault()?.Url;

        return new Dictionary<string, object?>
        {
            ["listing_id"] = listing.Id,
            ["id"] = listing.Id,  // Back-compat field name some legacy callers check
            ["source_url"] = listing.SourceUrl,
            ["url"] = listing.SourceUrl,
            ["title"] = listing.Title,
            ["description"] = listing.Description,
            ["make"] = listing.EffectiveMake,
            ["model"] = listing.EffectiveModel,
            ["year"] = listing.Year,
            ["price"] = listing.Price,
            ["length_overall"] = listing.LengthOverall,
            ["beam"] = listing.Beam,
            ["draft"] = listing.Draft,
            ["boat_type"] = listing.BoatType,
            ["condition"] = listing.Condition,
            ["city"] = listing.City,
            ["state"] = listing.State,
            ["country"] = listing.Country,
            ["latitude"] = listing.Latitude,
            ["longitude"] = listing.Longitude,
            ["location"] = BuildLocationString(listing),
            ["hull_material"] = listing.HullMaterial,
            ["hull_configuration"] = listing.HullConfiguration,
            ["keel_type"] = listing.KeelType,
            ["rig_type"] = listing.EffectiveRigType,
            ["engine_type"] = listing.EngineType,
            ["engine_hours"] = listing.EngineHours,
            ["berths"] = listing.Berths,
            ["heads"] = listing.Heads,
            ["cabins"] = listing.Cabins,
            ["equipment"] = listing.Equipment is null ? null : string.Join(", ", listing.Equipment),
            ["electronics"] = listing.Electronics is null ? null : string.Join(", ", listing.Electronics),
            ["safety"] = listing.Safety is null ? null : string.Join(", ", listing.Safety),
            ["designer"] = listing.EffectiveDesigner,
            ["builder"] = listing.EffectiveBuilder,
            ["bluewater_score"] = listing.BlueWaterRating?.OverallScore,
            ["image_url"] = imageUrl,
            ["main_image_url"] = imageUrl,
        };
    }

    private static string BuildLocationString(BoatListing listing)
    {
        var parts = new[] { listing.City, listing.State, listing.Country }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim());
        return string.Join(", ", parts);
    }
}

using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Jobs.Atlas;
using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas;

/// <summary>
/// Mirrors <see cref="SailNexus.Services.Semantic.BoatIndexingService"/>
/// for atlas codex entries. Posts to the Python bridge at
/// <c>/api/v1/semantic/embed-atlas-entries</c> (a new endpoint to be
/// implemented in Phase 7 — Ask the Bosun) and stamps
/// <see cref="CodexEntry.LastIndexedAt"/>/<see cref="CodexEntry.IndexVersion"/>
/// on success.
///
/// The HttpClient is injected as a typed client configured through
/// <c>ServiceCollectionExtensions</c> with the same auth/base-address
/// wiring used by every other Python bridge client.
///
/// Phase 0: service is registered but no caller invokes it yet. The
/// code exists so Phase 1+ can start indexing seed content without
/// rebuilding the plumbing.
/// </summary>
public class AtlasIndexingService : IAtlasIndexingService
{
    private const string EmbedAtlasEntriesEndpoint = "/api/v1/semantic/embed-atlas-entries";
    private const string AtlasIndexStatsEndpoint = "/api/v1/semantic/atlas-index-stats";
    private const string DefaultEmbeddingModelVersion = "nomic-embed-text:v1";
    private const string EmbeddingModelVersionConfigKey = "Semantic:EmbeddingModelVersion";
    private const int SingleEntryChunkSize = 1;
    private const int BatchEmbedChunkSize = 5;
    private const string DataPropertyName = "data";
    private const string SuccessCountPropertyName = "success_count";
    private const string ResultsPropertyName = "results";

    private readonly HttpClient _httpClient;
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AtlasIndexingService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public AtlasIndexingService(
        HttpClient httpClient,
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        IConfiguration configuration,
        ILogger<AtlasIndexingService> logger)
    {
        _httpClient = httpClient;
        _context = context;
        _backgroundJobClient = backgroundJobClient;
        _configuration = configuration;
        _logger = logger;
    }

    private string CurrentEmbeddingVersion =>
        _configuration.GetValue<string>(EmbeddingModelVersionConfigKey) ?? DefaultEmbeddingModelVersion;

    public Task EnqueueIndexAsync(int codexEntryId)
    {
        if (codexEntryId <= 0) return Task.CompletedTask;
        _backgroundJobClient.Enqueue<IndexAtlasEntryJob>(job => job.IndexAsync(codexEntryId));
        return Task.CompletedTask;
    }

    public Task EnqueueBatchIndexAsync(IEnumerable<int> codexEntryIds)
    {
        var ids = codexEntryIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();
        foreach (var id in ids)
        {
            _backgroundJobClient.Enqueue<IndexAtlasEntryJob>(job => job.IndexAsync(id));
        }
        _logger.LogDebug("Enqueued batch atlas index for {Count} entries", ids.Count);
        return Task.CompletedTask;
    }

    public Task EnqueueDeleteAsync(int codexEntryId)
    {
        if (codexEntryId <= 0) return Task.CompletedTask;
        _backgroundJobClient.Enqueue<IndexAtlasEntryJob>(job => job.DeleteAsync(codexEntryId));
        return Task.CompletedTask;
    }

    public async Task<AtlasIndexResult> IndexNowAsync(int codexEntryId, CancellationToken ct = default)
    {
        var entry = await _context.AtlasCodexEntries
            .Include(e => e.Pillar)
            .Include(e => e.Topic)
            .FirstOrDefaultAsync(e => e.Id == codexEntryId, ct);

        if (entry is null)
        {
            _logger.LogWarning("IndexNowAsync: atlas entry {Id} not found", codexEntryId);
            return new AtlasIndexResult(false, "Entry not found", codexEntryId);
        }

        if (entry.Status != CodexStatus.Published)
        {
            // Drafts and deprecated entries are not in the vector index.
            await DeleteNowAsync(codexEntryId, ct);
            return new AtlasIndexResult(true, "Entry not published — removed from index", codexEntryId);
        }

        var payload = BuildEntryPayload(entry);
        var requestBody = new { entries = new[] { payload }, chunk_size = SingleEntryChunkSize };

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                EmbedAtlasEntriesEndpoint,
                requestBody,
                JsonOptions,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                entry.IndexFailureCount++;
                await _context.SaveChangesAsync(ct);
                _logger.LogWarning(
                    "Indexing atlas entry {Id} failed with {StatusCode}: {Body}",
                    codexEntryId, response.StatusCode, errorBody);
                throw new HttpRequestException(
                    $"Python embed-atlas-entries returned {(int)response.StatusCode}: {errorBody}");
            }

            var responseJson = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(responseJson);
            var successCount = 0;
            if (doc.RootElement.TryGetProperty(DataPropertyName, out var dataEl)
                && dataEl.TryGetProperty(SuccessCountPropertyName, out var successEl))
            {
                successCount = successEl.GetInt32();
            }

            if (successCount == 0)
            {
                entry.IndexFailureCount++;
                await _context.SaveChangesAsync(ct);
                _logger.LogWarning(
                    "Python reported 0 successful embeddings for atlas entry {Id}. Response: {Body}",
                    codexEntryId, responseJson);
                return new AtlasIndexResult(false, "Python reported 0 successes", codexEntryId);
            }

            entry.LastIndexedAt = DateTime.UtcNow;
            entry.IndexVersion = CurrentEmbeddingVersion;
            entry.IndexFailureCount = 0;
            await _context.SaveChangesAsync(ct);

            _logger.LogDebug("Indexed atlas entry {Id} successfully", codexEntryId);
            return new AtlasIndexResult(true, null, codexEntryId);
        }
        catch (HttpRequestException)
        {
            throw; // Let Hangfire see the exception for retry/backoff.
        }
        catch (Exception ex)
        {
            entry.IndexFailureCount++;
            await _context.SaveChangesAsync(ct);
            _logger.LogError(ex, "Indexing atlas entry {Id} threw unexpectedly", codexEntryId);
            throw;
        }
    }

    public async Task<IReadOnlyList<AtlasIndexResult>> IndexBatchNowAsync(
        IReadOnlyList<int> codexEntryIds,
        CancellationToken ct = default)
    {
        if (codexEntryIds.Count == 0)
        {
            return Array.Empty<AtlasIndexResult>();
        }

        // Load the entries and filter out unpublished/missing ones. Each
        // unpublished entry gets an immediate delete-from-index, not a batch
        // embed, so they're handled separately.
        var entries = await _context.AtlasCodexEntries
            .Include(e => e.Pillar)
            .Include(e => e.Topic)
            .Where(e => codexEntryIds.Contains(e.Id))
            .ToListAsync(ct);

        var entriesById = entries.ToDictionary(e => e.Id);
        var results = new List<AtlasIndexResult>(codexEntryIds.Count);
        var publishedPayloads = new List<object>();
        var publishedEntries = new List<CodexEntry>();

        foreach (var id in codexEntryIds)
        {
            if (!entriesById.TryGetValue(id, out var entry))
            {
                results.Add(new AtlasIndexResult(false, "Entry not found", id));
                continue;
            }
            if (entry.Status != CodexStatus.Published)
            {
                // Fire-and-forget delete; we don't await to keep the batch fast.
                _ = DeleteNowAsync(id, ct);
                results.Add(new AtlasIndexResult(true, "Entry not published — removed from index", id));
                continue;
            }
            publishedPayloads.Add(BuildEntryPayload(entry));
            publishedEntries.Add(entry);
        }

        if (publishedPayloads.Count == 0)
        {
            return results;
        }

        // Single HTTP call for all published entries. Python's
        // batch_store_atlas_embeddings handles chunking internally via
        // chunk_size; we send chunk_size=5 which matches the default.
        var requestBody = new { entries = publishedPayloads, chunk_size = BatchEmbedChunkSize };

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                EmbedAtlasEntriesEndpoint,
                requestBody,
                JsonOptions,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                foreach (var entry in publishedEntries)
                {
                    entry.IndexFailureCount++;
                    results.Add(new AtlasIndexResult(
                        false,
                        $"Batch embed HTTP {(int)response.StatusCode}",
                        entry.Id));
                }
                await _context.SaveChangesAsync(ct);
                _logger.LogWarning(
                    "IndexBatchNowAsync: HTTP {StatusCode} for {Count} entries: {Body}",
                    response.StatusCode, publishedEntries.Count, errorBody);
                throw new HttpRequestException(
                    $"Python embed-atlas-entries returned {(int)response.StatusCode}: {errorBody}");
            }

            var responseJson = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(responseJson);

            // Python returns { data: { success_count, failure_count, results: {entry_id: bool} } }.
            // The per-id `results` map (added in W9-5) is the source of truth —
            // it tells us exactly which entries succeeded, so we stamp
            // LastIndexedAt only for those rather than guessing by position.
            int successCount = 0;
            Dictionary<int, bool>? perIdResults = null;
            if (doc.RootElement.TryGetProperty(DataPropertyName, out var dataEl))
            {
                if (dataEl.TryGetProperty(SuccessCountPropertyName, out var successEl))
                {
                    successCount = successEl.GetInt32();
                }
                if (dataEl.TryGetProperty(ResultsPropertyName, out var resultsEl)
                    && resultsEl.ValueKind == JsonValueKind.Object)
                {
                    perIdResults = new Dictionary<int, bool>(publishedEntries.Count);
                    foreach (var prop in resultsEl.EnumerateObject())
                    {
                        if (int.TryParse(prop.Name, out var id)
                            && (prop.Value.ValueKind == JsonValueKind.True
                                || prop.Value.ValueKind == JsonValueKind.False))
                        {
                            perIdResults[id] = prop.Value.GetBoolean();
                        }
                    }
                }
            }

            var now = DateTime.UtcNow;
            foreach (var entry in publishedEntries)
            {
                bool succeeded;
                if (perIdResults is not null)
                {
                    // Per-id map present — trust it. Missing entries default to failure.
                    succeeded = perIdResults.TryGetValue(entry.Id, out var v) && v;
                }
                else
                {
                    // Fallback for older Python builds that don't emit results map:
                    // use positional success_count ordering against publishedEntries.
                    var idx = publishedEntries.IndexOf(entry);
                    succeeded = idx >= 0 && idx < successCount;
                }

                if (succeeded)
                {
                    entry.LastIndexedAt = now;
                    entry.IndexVersion = CurrentEmbeddingVersion;
                    entry.IndexFailureCount = 0;
                    results.Add(new AtlasIndexResult(true, null, entry.Id));
                }
                else
                {
                    entry.IndexFailureCount++;
                    results.Add(new AtlasIndexResult(false, "Python reported failure", entry.Id));
                }
            }
            await _context.SaveChangesAsync(ct);

            _logger.LogDebug(
                "IndexBatchNowAsync: {Success}/{Total} entries indexed",
                successCount, publishedEntries.Count);
            return results;
        }
        catch (HttpRequestException)
        {
            throw; // Let Hangfire see the exception for retry/backoff.
        }
        catch (Exception ex)
        {
            foreach (var entry in publishedEntries)
            {
                entry.IndexFailureCount++;
                if (results.Count < codexEntryIds.Count)
                {
                    results.Add(new AtlasIndexResult(false, ex.Message, entry.Id));
                }
            }
            await _context.SaveChangesAsync(ct);
            _logger.LogError(ex, "IndexBatchNowAsync threw unexpectedly");
            throw;
        }
    }

    public async Task<bool> DeleteNowAsync(int codexEntryId, CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync(
                $"{EmbedAtlasEntriesEndpoint}/{codexEntryId}", ct);
            var ok = response.IsSuccessStatusCode;

            var entry = await _context.AtlasCodexEntries
                .FirstOrDefaultAsync(e => e.Id == codexEntryId, ct);
            if (entry is not null)
            {
                entry.LastIndexedAt = null;
                entry.IndexVersion = null;
                await _context.SaveChangesAsync(ct);
            }

            if (!ok)
            {
                _logger.LogWarning(
                    "Python delete-atlas-entry returned {StatusCode} for entry {Id}",
                    response.StatusCode, codexEntryId);
            }

            return ok;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteNowAsync failed for atlas entry {Id}", codexEntryId);
            return false;
        }
    }

    public async Task<AtlasIndexHealth> GetHealthAsync(CancellationToken ct = default)
    {
        var sqlStats = await _context.AtlasCodexEntries
            .Where(e => e.Status == CodexStatus.Published)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Published = g.Count(),
                Indexed = g.Count(e => e.LastIndexedAt != null),
                Stale = g.Count(e => e.LastIndexedAt != null
                    && e.UpdatedDate != null
                    && e.LastIndexedAt < e.UpdatedDate),
                NeverIndexed = g.Count(e => e.LastIndexedAt == null),
                Failed = g.Count(e => e.IndexFailureCount > 0),
                LastIndexed = g.Max(e => e.LastIndexedAt),
            })
            .FirstOrDefaultAsync(ct);

        var health = new AtlasIndexHealth
        {
            PublishedEntryCount = sqlStats?.Published ?? 0,
            IndexedCount = sqlStats?.Indexed ?? 0,
            StaleCount = sqlStats?.Stale ?? 0,
            NeverIndexedCount = sqlStats?.NeverIndexed ?? 0,
            FailedCount = sqlStats?.Failed ?? 0,
            LastIndexedAt = sqlStats?.LastIndexed,
            VectorServiceAvailable = false,
        };

        try
        {
            var response = await _httpClient.GetAsync(AtlasIndexStatsEndpoint, ct);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty(DataPropertyName, out var data))
                {
                    health.VectorServiceAvailable = true;
                    if (data.TryGetProperty("point_count", out var pc) && pc.ValueKind == JsonValueKind.Number)
                        health.VectorPointCount = pc.GetInt32();
                    if (data.TryGetProperty("embedding_model", out var em) && em.ValueKind == JsonValueKind.String)
                        health.EmbeddingModel = em.GetString();
                    if (data.TryGetProperty("embedding_dimension", out var ed) && ed.ValueKind == JsonValueKind.Number)
                        health.EmbeddingDimension = ed.GetInt32();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to fetch Python atlas-index-stats for health snapshot");
        }

        return health;
    }

    /// <summary>
    /// Build the dictionary payload Python expects for a single codex entry.
    /// Keys match the snake_case convention shared with other semantic
    /// endpoints so Qdrant payload filters compose across boat and atlas
    /// collections in the future.
    /// </summary>
    private static Dictionary<string, object?> BuildEntryPayload(CodexEntry entry)
    {
        return new Dictionary<string, object?>
        {
            ["entry_id"] = entry.Id,
            ["slug"] = entry.Slug,
            ["title"] = entry.Title,
            ["subtitle"] = entry.Subtitle,
            ["summary"] = entry.Summary,
            ["body"] = entry.BodyMdx,
            ["pillar_id"] = entry.PillarId,
            ["pillar_slug"] = entry.Pillar?.Slug,
            ["topic_id"] = entry.TopicId,
            ["topic_slug"] = entry.Topic?.Slug,
            ["difficulty"] = (int)entry.Difficulty,
            ["visual_kind"] = (int)entry.VisualKind,
            ["estimated_minutes"] = entry.EstimatedMinutes,
            ["tags_json"] = entry.TagsJson,
            ["boat_anchor_specs_json"] = entry.BoatAnchorSpecsJson,
            ["status"] = (int)entry.Status,
            ["version"] = entry.Version,
            ["published_date"] = entry.PublishedDate,
        };
    }
}

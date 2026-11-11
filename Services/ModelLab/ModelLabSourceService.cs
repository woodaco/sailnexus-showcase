using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.ModelLab;
using SailNexus.Models.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Integration;

namespace SailNexus.Services.ModelLab;

public class ModelLabSourceService : IModelLabSourceService
{
    private readonly SailboatNexusContext _context;
    private readonly IDomReplayCaptureService _domReplay;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<ModelLabSourceService> _logger;

    public ModelLabSourceService(
        SailboatNexusContext context,
        IDomReplayCaptureService domReplay,
        IPythonScraperHttpClient pythonClient,
        ILogger<ModelLabSourceService> logger)
    {
        _context = context;
        _domReplay = domReplay;
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public async Task<PagedResult<ModelLabSourceCaptureDto>> ListCaptureSourcesAsync(
        int page, int pageSize, string? domain, CancellationToken ct = default)
    {
        IQueryable<Models.Extractions.DomReplayCapture> q = _context.DomReplayCaptures
            .AsNoTracking()
            .OrderByDescending(c => c.CapturedAt);

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Clamp(pageSize, 1, 100))
            .Select(c => new ModelLabSourceCaptureDto
            {
                CaptureId = c.Id,
                PageTitle = c.PageTitle,
                CapturedAt = c.CapturedAt,
                ThumbnailBase64 = c.ThumbnailBase64,
                SizeBytes = (int)c.OriginalSize,
                HasPromotedFixture = false,
            })
            .ToListAsync(ct);

        return PagedResult<ModelLabSourceCaptureDto>.Create(items, total, page, pageSize);
    }

    public async Task<List<ModelLabSourceFixtureDto>> ListFixtureSourcesAsync(
        string? search = null,
        CancellationToken ct = default)
    {
        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(15));
            var response = await client.GetAsync(_pythonClient.BuildUrl("/api/v1/fixtures/list"), ct);
            if (!response.IsSuccessStatusCode) return new List<ModelLabSourceFixtureDto>();

            var body = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);

            var result = new List<ModelLabSourceFixtureDto>();
            if (doc.RootElement.TryGetProperty("items", out var itemsProp)
                && itemsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in itemsProp.EnumerateArray())
                {
                    result.Add(new ModelLabSourceFixtureDto
                    {
                        Site = f.GetProperty("site").GetString() ?? "",
                        Name = f.GetProperty("name").GetString() ?? "",
                        Key = f.GetProperty("key").GetString() ?? "",
                        Url = f.TryGetProperty("url", out var u) ? u.GetString() : null,
                        HasGroundTruth = f.TryGetProperty("has_ground_truth", out var g) && g.GetBoolean(),
                        Notes = f.TryGetProperty("notes", out var n) ? n.GetString() : null,
                    });
                }
            }

            // Case-insensitive substring filter over site/name/key/url/notes.
            // 258 fixtures today; the filter is fast in C# and avoids a
            // round-trip modification to the Python side.
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                result = result
                    .Where(r =>
                        (r.Site?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (r.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (r.Key?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (r.Url?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                        (r.Notes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                    .ToList();
            }

            return result;
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Failed to list fixture sources");
            return new List<ModelLabSourceFixtureDto>();
        }
    }

    public async Task<List<ModelLabModelOptionDto>> ListModelOptionsAsync(
        string capability, CancellationToken ct = default)
    {
        var providers = await _context.LlmProviders
            .AsNoTracking()
            .Where(p => p.IsEnabled)
            .ToListAsync(ct);

        var providerModels = await _context.Set<Models.Configuration.LlmProviderModel>()
            .AsNoTracking()
            .Where(m => m.IsEnabled)
            .ToListAsync(ct);

        var servers = await _context.LlmServers
            .AsNoTracking()
            .Where(s => s.IsEnabled)
            .ToListAsync(ct);

        var options = new List<ModelLabModelOptionDto>();

        // Cloud provider models
        foreach (var m in providerModels)
        {
            var provider = providers.FirstOrDefault(p => p.Id == m.ProviderId);
            if (provider == null) continue;

            options.Add(new ModelLabModelOptionDto
            {
                ProviderId = provider.Id,
                ProviderName = provider.Name,
                ProviderType = provider.ProviderType.ToString(),
                ServerId = null,
                ServerName = null,
                ModelId = m.ModelId,
                DisplayName = string.IsNullOrEmpty(m.DisplayName) ? m.ModelId : m.DisplayName,
                ContextWindow = m.ContextWindowSize,
                InputCostPer1k = m.InputCostPer1k,
                OutputCostPer1k = m.OutputCostPer1k,
                Capabilities = new List<string> { "text" },
            });
        }

        // Local servers — expand each server into one option per loaded model
        // so the Model Lab picker lets the operator choose (server, model)
        // pairs. LoadedModels is populated by LlmServerHealthMonitor on each
        // probe cycle; we fall back to ModelTag when it's empty (e.g. server
        // was just added and hasn't been probed yet).
        foreach (var s in servers)
        {
            var loadedModelIds = ParseLoadedModels(s.LoadedModels);

            // If no loaded models yet, emit a single placeholder option using
            // the configured ModelTag so the server is still pickable.
            if (loadedModelIds.Count == 0)
            {
                options.Add(new ModelLabModelOptionDto
                {
                    ProviderId = s.ProviderId ?? 0,
                    ProviderName = s.Name,
                    ProviderType = "Local",
                    ServerId = s.Id,
                    ServerName = s.Name,
                    // Per-model naming moved to LlmServerModelConfig.ModelName.
                    // When no models have been probed, pick the first enabled
                    // model config as the canonical tag; fall back to null.
                    ModelTag = FirstEnabledModelName(s),
                    ModelId = FirstEnabledModelName(s) ?? "",
                    DisplayName = $"{s.Name} · {FirstEnabledModelName(s) ?? "(no models probed)"}",
                    ContextWindow = s.DetectedContextWindow,
                    InputCostPer1k = 0m,
                    OutputCostPer1k = 0m,
                    Capabilities = new List<string> { "text" },
                });
                continue;
            }

            foreach (var modelId in loadedModelIds)
            {
                // The default model for this server gets a subtle marker so
                // operators know which one matches production routing.
                var defaultModelName = FirstEnabledModelName(s);
                var isDefault = !string.IsNullOrEmpty(defaultModelName) &&
                                string.Equals(defaultModelName, modelId, StringComparison.OrdinalIgnoreCase);

                options.Add(new ModelLabModelOptionDto
                {
                    ProviderId = s.ProviderId ?? 0,
                    ProviderName = s.Name,
                    ProviderType = "Local",
                    ServerId = s.Id,
                    ServerName = s.Name,
                    ModelTag = modelId,
                    ModelId = modelId,
                    DisplayName = isDefault
                        ? $"{s.Name} · {modelId} (default)"
                        : $"{s.Name} · {modelId}",
                    ContextWindow = s.DetectedContextWindow,
                    InputCostPer1k = 0m,
                    OutputCostPer1k = 0m,
                    Capabilities = new List<string> { "text" },
                });
            }
        }

        return options;
    }

    public async Task<(string Html, string? Url, string? PageTitle)?> GetCaptureHtmlAsync(
        int captureId, CancellationToken ct = default)
    {
        var html = await _domReplay.GetDecompressedHtmlAsync(captureId);
        if (string.IsNullOrEmpty(html)) return null;

        var capture = await _context.DomReplayCaptures
            .AsNoTracking()
            .Where(c => c.Id == captureId)
            .Select(c => new { c.PageTitle, c.ExtractionCaptureId })
            .FirstOrDefaultAsync(ct);

        string? url = null;
        if (capture != null)
        {
            var epc = await _context.ExtractionPipelineCaptures
                .AsNoTracking()
                .Where(e => e.Id == capture.ExtractionCaptureId)
                .Select(e => e.SourceUrl)
                .FirstOrDefaultAsync(ct);
            url = epc;
        }

        return (html, url, capture?.PageTitle);
    }

    public async Task<(string Html, string? Url, string Label)> ResolveSourceAsync(
        ModelLabSourceRefDto source, CancellationToken ct = default)
    {
        if (source.SourceType == "capture")
        {
            if (!source.CaptureId.HasValue)
                throw new ArgumentException("captureId is required for sourceType=capture");
            var result = await GetCaptureHtmlAsync(source.CaptureId.Value, ct);
            if (result == null) throw new InvalidOperationException($"Capture {source.CaptureId} not found");
            return (result.Value.Html, result.Value.Url, $"capture#{source.CaptureId.Value}");
        }

        if (source.SourceType == "fixture")
        {
            // Fixtures live on the Python side filesystem; the Python
            // subprocess loads them directly via load_fixture(). The
            // StartRunAsync caller computes SourceHash from whatever we
            // the fixture key so drift detection compares stable IDs
            // rather than empty strings.
            if (string.IsNullOrEmpty(source.FixtureKey))
                throw new ArgumentException("fixtureKey is required for sourceType=fixture");
            return ($"fixture:{source.FixtureKey}", null, source.FixtureKey);
        }

        throw new ArgumentException($"Unknown sourceType: {source.SourceType}");
    }

    private static string? FirstEnabledModelName(LlmServer server)
    {
        var configs = server.ModelConfigs;
        if (configs is null || configs.Count == 0)
        {
            return null;
        }
        return configs
            .Where(c => c.IsEnabled)
            .OrderBy(c => c.Priority)
            .Select(c => c.ModelName)
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
    }

    private static List<string> ParseLoadedModels(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new List<string>();
        }

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

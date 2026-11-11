using System.Text.Json;
using System.Text.Json.Serialization;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

public class ModelCatalog : IModelCatalog
{
    private readonly IReadOnlyList<CatalogEntry> _entries;
    private readonly Dictionary<string, CatalogEntry> _bySlug;

    public ModelCatalog(IWebHostEnvironment env, ILogger<ModelCatalog> logger)
    {
        var catalogPath = Path.Combine(env.ContentRootPath, "Data", "ModelCatalog", "llm-models.json");
        try
        {
            var json = File.ReadAllText(catalogPath);
            var raw = JsonSerializer.Deserialize<List<RawCatalogEntry>>(json, SerializerOpts)
                ?? new List<RawCatalogEntry>();
            _entries = raw.Select(ToEntry).ToList();
            _bySlug = _entries.ToDictionary(e => e.Slug, StringComparer.OrdinalIgnoreCase);
            logger.LogInformation("Loaded {Count} entries from model catalog {Path}", _entries.Count, catalogPath);
        }
        catch (FileNotFoundException)
        {
            logger.LogWarning("Model catalog not found at {Path} — starting with empty catalog", catalogPath);
            _entries = Array.Empty<CatalogEntry>();
            _bySlug = new Dictionary<string, CatalogEntry>();
        }
        catch (Exception exc)
        {
            logger.LogError(exc, "Failed to load model catalog {Path}", catalogPath);
            _entries = Array.Empty<CatalogEntry>();
            _bySlug = new Dictionary<string, CatalogEntry>();
        }
    }

    public IReadOnlyList<CatalogEntry> GetAll() => _entries;

    public CatalogEntry? FindBySlug(string slug) =>
        _bySlug.TryGetValue(slug, out var entry) ? entry : null;

    private static CatalogEntry ToEntry(RawCatalogEntry raw)
    {
        var caps = LlmModelType.Unknown;
        foreach (var cap in raw.Capabilities ?? Array.Empty<string>())
        {
            if (Enum.TryParse<LlmModelType>(cap, ignoreCase: true, out var parsed))
                caps |= parsed;
        }
        if (caps == LlmModelType.Unknown) caps = LlmModelType.TextGeneration;

        return new CatalogEntry
        {
            Slug = raw.Slug,
            DisplayName = raw.DisplayName,
            Architecture = raw.Architecture,
            Quantization = raw.Quantization ?? string.Empty,
            Capabilities = caps,
            License = raw.License ?? string.Empty,
            SizeBytes = raw.SizeBytes,
            RecommendedContextSize = raw.RecommendedContextSize,
            EmbeddingDimension = raw.EmbeddingDimension,
            SourceUrl = raw.SourceUrl,
            FileName = raw.FileName,
            Sha256 = raw.Sha256,
            Description = raw.Description
        };
    }

    private static readonly JsonSerializerOptions SerializerOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private sealed class RawCatalogEntry
    {
        [JsonPropertyName("slug")] public string Slug { get; set; } = "";
        [JsonPropertyName("displayName")] public string DisplayName { get; set; } = "";
        [JsonPropertyName("architecture")] public string Architecture { get; set; } = "";
        [JsonPropertyName("quantization")] public string? Quantization { get; set; }
        [JsonPropertyName("capabilities")] public string[]? Capabilities { get; set; }
        [JsonPropertyName("license")] public string? License { get; set; }
        [JsonPropertyName("sizeBytes")] public long SizeBytes { get; set; }
        [JsonPropertyName("recommendedContextSize")] public int? RecommendedContextSize { get; set; }
        [JsonPropertyName("embeddingDimension")] public int? EmbeddingDimension { get; set; }
        [JsonPropertyName("sourceUrl")] public string SourceUrl { get; set; } = "";
        [JsonPropertyName("fileName")] public string FileName { get; set; } = "";
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
    }
}

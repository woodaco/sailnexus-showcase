using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

public interface IModelCatalog
{
    IReadOnlyList<CatalogEntry> GetAll();
    CatalogEntry? FindBySlug(string slug);
}

public record CatalogEntry
{
    public required string Slug { get; init; }
    public required string DisplayName { get; init; }
    public required string Architecture { get; init; }
    public required string Quantization { get; init; }
    public required LlmModelType Capabilities { get; init; }
    public required string License { get; init; }
    public required long SizeBytes { get; init; }
    public int? RecommendedContextSize { get; init; }
    /// <summary>Output vector dimension for embedding models (e.g. 768 for
    /// nomic-embed-v1.5, 384 for bge-small). Null for non-embedding models.</summary>
    public int? EmbeddingDimension { get; init; }
    public required string SourceUrl { get; init; }
    public required string FileName { get; init; }
    public string? Sha256 { get; init; }
    public string? Description { get; init; }
}

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic analysis metadata (replaces MetadataJson)
/// </summary>
public class AnalysisMetadataDto
{
    public int Id { get; set; }
    public string Key { get; set; } = "";
    public string? Value { get; set; }
    public string ValueType { get; set; } = "string";
    public string? Category { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
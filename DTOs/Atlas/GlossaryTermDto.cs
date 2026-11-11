using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

public class GlossaryTermDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public string? Pronunciation { get; set; }
    public string ShortDefinition { get; set; } = string.Empty;
    public string? LongDefinition { get; set; }
    public List<string> Aliases { get; set; } = new();
    public GlossaryRarity Rarity { get; set; }
    public int? LinkedCodexEntryId { get; set; }
    public string? LinkedCodexEntrySlug { get; set; }
    public int? PrimaryPillarId { get; set; }
    public string? PrimaryPillarSlug { get; set; }
    public string? ImageUrl { get; set; }
}

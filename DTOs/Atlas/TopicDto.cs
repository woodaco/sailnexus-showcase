namespace SailNexus.DTOs.Atlas;

public class TopicDto
{
    public int Id { get; set; }
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconName { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public int EntryCount { get; set; }
}

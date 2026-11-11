namespace SailNexus.Models.Common;

public class DocumentationRecommendations
{
    public List<string> ImmediateActions { get; set; } = new();
    public List<string> ShortTermActions { get; set; } = new();
    public List<string> LongTermActions { get; set; } = new();
    public List<DocumentGap> MissingDocuments { get; set; } = new();
    public List<ScheduledMaintenance> UpcomingMaintenance { get; set; } = new();
    public List<SafetyRequirement> SafetyRequirements { get; set; } = new();
}

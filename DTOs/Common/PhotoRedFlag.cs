
namespace SailNexus.DTOs.Common;

public class PhotoRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> PhotoQualityIssues { get; set; } = new();

    public List<string> ConsistencyIssues { get; set; } = new();

    public PhotoMetadataAnalysis MetadataAnalysis { get; set; } = new();
}
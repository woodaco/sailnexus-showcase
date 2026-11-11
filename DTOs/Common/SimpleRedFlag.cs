
namespace SailNexus.DTOs.Common;

public class SimpleRedFlag
{
    public string Category { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public string? Recommendation { get; set; }
}

namespace SailNexus.DTOs.Boats;

public class QuestionCategory
{
    public string Category { get; set; } = "";

    public List<string> Questions { get; set; } = new();

    public string Purpose { get; set; } = "";

    public string Timing { get; set; } = "";
}
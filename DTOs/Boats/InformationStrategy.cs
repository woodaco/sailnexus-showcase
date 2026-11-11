
namespace SailNexus.DTOs.Boats;

public class InformationStrategy
{
    public List<string> InformationToGather { get; set; } = new();

    public List<string> InformationToShare { get; set; } = new();

    public List<string> InformationToWithhold { get; set; } = new();

    public List<string> QuestionsToAsk { get; set; } = new();
}

namespace SailNexus.DTOs.Common;

public class AuthenticityQuestion
{
    public string Question { get; set; } = "";

    public string Purpose { get; set; } = "";

    public string ExpectedAnswerType { get; set; } = "";

    public List<string> RedFlagResponses { get; set; } = new();

    public List<string> FollowUpQuestions { get; set; } = new();
}
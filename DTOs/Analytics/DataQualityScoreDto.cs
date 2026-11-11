namespace SailNexus.DTOs.Analytics;

public class DataQualityScoreDto
{
    public int Score { get; set; } // 0-100
    public string Grade { get; set; } = string.Empty; // A+, A, B, C, D, F
    public string Status { get; set; } = string.Empty; // Excellent, Good, Fair, Poor, Critical
    public Dictionary<string, int> ComponentScores { get; set; } = new(); // Completeness, Accuracy, etc.
}
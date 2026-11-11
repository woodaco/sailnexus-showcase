namespace SailNexus.DTOs.Scrapers;

public class LlmTextGenerationRequest
{
    public string Prompt { get; set; } = "";
    public int MaxTokens { get; set; } = 100;
    public float Temperature { get; set; } = 0.7f;
}
namespace SailNexus.DTOs.Scrapers;

public class DetectedField
{
    public string Name { get; set; } = string.Empty;
    public string Selector { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty; // text, price, date, url, etc.
    public double Confidence { get; set; }
    public string SampleValue { get; set; } = string.Empty;
    public List<string> AlternativeSelectors { get; set; } = new();
    public bool IsRequired { get; set; }
}
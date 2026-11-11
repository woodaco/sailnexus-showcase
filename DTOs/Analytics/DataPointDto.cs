namespace SailNexus.DTOs.Analytics;

public class DataPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public DateTime? Date { get; set; }
}
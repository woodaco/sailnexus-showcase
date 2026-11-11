namespace SailNexus.DTOs.Analytics;

public class ChartDataDto
{
    public string ChartType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<DataPointDto> Data { get; set; } = new();
}
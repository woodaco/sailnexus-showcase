namespace SailNexus.DTOs.Analytics;

public class InventoryForecastDto
{
    public string Region { get; set; } = string.Empty;
    public DateTime ForecastMonth { get; set; }
    public int PredictedInventory { get; set; }
    public int CurrentInventory { get; set; }
    public decimal ChangePercentage { get; set; }
    public string Trend { get; set; } = string.Empty;
}
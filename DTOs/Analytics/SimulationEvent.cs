namespace SailNexus.DTOs.Analytics;

public class SimulationEvent
{
    public DateTime Date { get; set; }
    public string EventType { get; set; } = string.Empty;
    public decimal Impact { get; set; }
    public string Description { get; set; } = string.Empty;
}
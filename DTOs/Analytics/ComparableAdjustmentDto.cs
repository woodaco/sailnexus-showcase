
namespace SailNexus.DTOs.Analytics;

public class ComparableAdjustmentDto
{
    public string Factor { get; set; } = "";

    public decimal Adjustment { get; set; }

    public string Reasoning { get; set; } = "";
}
namespace SailNexus.DTOs.Analytics;

public class BuyerPersonaDto
{
    public string PersonaName { get; set; } = string.Empty;
    public string BoatCategory { get; set; } = string.Empty;
    public decimal AverageBudget { get; set; }
    public List<string> KeyMotivations { get; set; } = new();
    public List<string> PreferredFeatures { get; set; } = new();
    public string BuyingBehavior { get; set; } = string.Empty;
}
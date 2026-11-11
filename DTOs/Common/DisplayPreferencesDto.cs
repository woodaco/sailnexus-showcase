namespace SailNexus.DTOs.Common;

public class DisplayPreferencesDto
{
    public string Theme { get; set; } = "light";
    public string MapType { get; set; } = "3d";
    public bool ShowPriceLabels { get; set; } = true;
    public bool CompactView { get; set; } = false;
}
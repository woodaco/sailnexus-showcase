namespace SailNexus.DTOs.Scrapers;

public class ScrapingBehavior
{
    public int DelayMin { get; set; } = 2000;
    public int DelayMax { get; set; } = 5000;
    public int MaxPages { get; set; } = 100;
    public int AntiDetectionLevel { get; set; } = 2;
    public bool UseProxy { get; set; } = false;
    public bool UseFlaresolverr { get; set; } = false;
    public int SessionRotationInterval { get; set; } = 50;
    public Dictionary<string, string> CustomHeaders { get; set; } = new();
    public string UserAgent { get; set; } = string.Empty;
    public int Timeout { get; set; } = 30000;
    public int MaxRetries { get; set; } = 3;
}
namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Strongly-typed configuration extracted from crawl4ai scraper config dictionaries.
/// Replaces fragile Dictionary&lt;string, object&gt; access with .ToString() == "true" patterns.
/// </summary>
public class Crawl4AiTypedConfig
{
    public bool SimulateUser { get; set; }
    public bool UseFlareSolver { get; set; }
    public int PageTimeout { get; set; } = 30000;
    public bool CaptureScreenshot { get; set; }
    public bool CapturePdf { get; set; }
    public bool ScanFullPage { get; set; }
    public bool AntiDetection { get; set; }

    /// <summary>
    /// Extracts a typed config from a raw dictionary, using BoolParsingHelper for parsing.
    /// </summary>
    public static Crawl4AiTypedConfig FromDictionary(Dictionary<string, object>? config)
    {
        if (config is null)
            return new Crawl4AiTypedConfig();

        return new Crawl4AiTypedConfig
        {
            SimulateUser = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("simulate_user")),
            UseFlareSolver = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("use_flare_solver")),
            PageTimeout = Infrastructure.BoolParsingHelper.ParseInt(config.GetValueOrDefault("page_timeout"), 30000),
            CaptureScreenshot = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("screenshot")),
            CapturePdf = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("pdf")),
            ScanFullPage = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("scan_full_page")),
            AntiDetection = Infrastructure.BoolParsingHelper.ParseBool(config.GetValueOrDefault("magic")),
        };
    }
}

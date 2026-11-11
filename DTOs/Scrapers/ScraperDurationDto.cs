namespace SailNexus.DTOs.Scrapers;

public class ScraperDurationDto
{
    public int TotalMinutes { get; set; }
    public int TotalSeconds { get; set; }
    public long TotalMilliseconds { get; set; }

    public static ScraperDurationDto FromTimeSpan(TimeSpan timeSpan)
    {
        return new ScraperDurationDto
        {
            TotalMinutes = (int)timeSpan.TotalMinutes,
            TotalSeconds = (int)timeSpan.TotalSeconds,
            TotalMilliseconds = (long)timeSpan.TotalMilliseconds
        };
    }
}
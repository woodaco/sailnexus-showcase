namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Console message information when capture_console_messages=True
/// </summary>
public class ConsoleMessageDto
{
    public string Type { get; set; } = ""; // "log", "error", "warning", "info", etc.
    public string Text { get; set; } = "";
    public string? Url { get; set; } // Source file URL
    public int? Line { get; set; } // Line number
    public int? Column { get; set; } // Column number
    public DateTime Timestamp { get; set; }
}

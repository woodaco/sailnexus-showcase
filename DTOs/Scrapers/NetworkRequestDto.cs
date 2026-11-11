namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Network request information when capture_network_requests=True
/// </summary>
public class NetworkRequestDto
{
    public string EventType { get; set; } = ""; // "request", "response", "request_failed"
    public string Url { get; set; } = "";
    public string? Method { get; set; } // HTTP method (GET, POST, etc.)
    public Dictionary<string, string>? Headers { get; set; }
    public string? PostData { get; set; }
    public string? ResourceType { get; set; } // document, stylesheet, image, script, etc.
    public bool? IsNavigationRequest { get; set; }
    public int? Status { get; set; } // Response status code
    public string? StatusText { get; set; }
    public Dictionary<string, object>? RequestTiming { get; set; }
    public string? FailureText { get; set; } // For failed requests
    public DateTime Timestamp { get; set; }
}

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Matches the actual Crawl4AI CrawlResult structure from the Python documentation
/// Fields must align exactly with crawl4ai/crawler/models.py CrawlResult class
/// </summary>
public class CrawlResultDto
{
    // === BASIC CRAWL INFO (matches CrawlResult exactly) ===
    public string Url { get; set; } = ""; // Final crawled URL (after redirects)
    public string Html { get; set; } = ""; // Original unmodified HTML
    public bool Success { get; set; }
    public string? CleanedHtml { get; set; } // Sanitized HTML (matches cleaned_html)
    public string? FitHtml { get; set; } // Preprocessed HTML (matches fit_html)
    public int? StatusCode { get; set; } // HTTP status code (matches status_code)
    public string? ErrorMessage { get; set; } // Error description (matches error_message)
    public string? SessionId { get; set; } // Session ID (matches session_id)
    public Dictionary<string, string>? ResponseHeaders { get; set; } // HTTP headers (matches response_headers)
    public double? Duration { get; set; } // Processing duration in milliseconds

    // === MEDIA AND LINKS (Dict structure as per Crawl4AI docs) ===
    public Dictionary<string, List<Dictionary<string, object>>>? Media { get; set; } // {"images": [], "videos": [], "audios": []}
    public Dictionary<string, List<Dictionary<string, object>>>? Links { get; set; } // {"internal": [], "external": []}

    // === DOWNLOADED FILES ===
    public List<string>? DownloadedFiles { get; set; }

    // === CAPTURES ===
    public string? Screenshot { get; set; } // Base64 encoded
    public string? Pdf { get; set; } // Base64 encoded (Python converts bytes to base64)
    public string? Mhtml { get; set; } // MHTML capture

    // === MARKDOWN (Union[str, MarkdownGenerationResult]) ===
    public object? Markdown { get; set; } // Can be string or MarkdownGenerationResult object

    // === EXTRACTION ===
    public string? ExtractedContent { get; set; } // JSON string from extraction strategies

    // === METADATA ===
    public Dictionary<string, object>? Metadata { get; set; } // Page-level metadata

    // === SSL CERTIFICATE ===
    public SslCertificateDto? SslCertificate { get; set; }

    // === DISPATCH RESULT (for concurrent crawling) ===
    public DispatchResultDto? DispatchResult { get; set; }

    // === NETWORK AND CONSOLE CAPTURE ===
    public List<NetworkRequestDto>? NetworkRequests { get; set; }
    public List<ConsoleMessageDto>? ConsoleMessages { get; set; }
}
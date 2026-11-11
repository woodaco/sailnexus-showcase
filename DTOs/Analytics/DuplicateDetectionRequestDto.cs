namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Request DTO for advanced duplicate detection from Python service
/// </summary>
public class DuplicateDetectionRequestDto
{
    public List<Dictionary<string, object>> Records { get; set; } = new();
    public bool PrioritizeCrossSource { get; set; } = true;
    public double ConfidenceThreshold { get; set; } = 0.8;
    public List<string> ComparisonFields { get; set; } = new();
    public Dictionary<string, object> DetectionOptions { get; set; } = new();
}

/// <summary>
/// Response DTO for advanced duplicate detection from Python service
/// </summary>
public class DuplicateDetectionResponseDto
{
    public bool Success { get; set; }
    public DuplicateDetectionDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// Duplicate detection results data
/// </summary>
public class DuplicateDetectionDataDto
{
    public int TotalRecords { get; set; }
    public int UniqueRecords { get; set; }
    public int DuplicatesFound { get; set; }
    public List<List<string>> DuplicateGroups { get; set; } = new();
    public int CrossSourceDuplicates { get; set; }
    public int SameSourceDuplicates { get; set; }
    public double ProcessingTimeMs { get; set; }
    public DuplicateDetectionSummaryDto DetectionSummary { get; set; } = new();
    public List<DuplicateMatchDto> DetailedMatches { get; set; } = new();
}

/// <summary>
/// Summary of duplicate detection methods used
/// </summary>
public class DuplicateDetectionSummaryDto
{
    public int PhoneticMatches { get; set; }
    public int SemanticMatches { get; set; }
    public int ExactMatches { get; set; }
    public int HighConfidenceMatches { get; set; }
    public int MediumConfidenceMatches { get; set; }
    public int LowConfidenceMatches { get; set; }
}

/// <summary>
/// Detailed information about a duplicate match
/// </summary>
public class DuplicateMatchDto
{
    public List<string> RecordIds { get; set; } = new();
    public string MatchType { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public Dictionary<string, object> MatchingFields { get; set; } = new();
    public string DetectionMethod { get; set; } = string.Empty;
    public List<string> Sources { get; set; } = new();
}
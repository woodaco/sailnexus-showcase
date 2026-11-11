using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Reflection-based shims over <see cref="ExtractedListingData"/> shared
/// between the Extraction and Callback narrow services. Carved from the
/// private statics on the pre-split god-class (T-0688 sub-slice 3).
/// </summary>
internal static class ExtractedListingDataHelpers
{
    /// <summary>
    /// Convert ExtractedListingData to a dictionary for JSON storage in
    /// ExtractionPipelineCapture.
    /// </summary>
    public static Dictionary<string, object> ConvertToDictionary(ExtractedListingData data)
    {
        var dict = new Dictionary<string, object>();

        // Use reflection to get all non-null properties
        var properties = typeof(ExtractedListingData).GetProperties();
        foreach (var prop in properties)
        {
            var value = prop.GetValue(data);
            if (value != null)
            {
                // Handle special cases
                if (value is IEnumerable<string> stringList)
                {
                    dict[prop.Name] = stringList.ToList();
                }
                else if (value is DateTime dt)
                {
                    dict[prop.Name] = dt.ToString("O");
                }
                else
                {
                    dict[prop.Name] = value;
                }
            }
        }

        return dict;
    }

    /// <summary>
    /// Count non-null fields in the extracted data for quality metrics.
    /// </summary>
    public static int CountNonNullFields(ExtractedListingData data)
    {
        return typeof(ExtractedListingData).GetProperties()
            .Count(p => p.GetValue(data) != null);
    }

    /// <summary>
    /// Standard quality-level bucketing used everywhere the manager constructs
    /// an ExtractionPipelineCapture from a quality score.
    /// </summary>
    public static string GetQualityLevel(double qualityScore) =>
        qualityScore >= 0.9 ? "EXCELLENT" :
        qualityScore >= 0.7 ? "GOOD" :
        qualityScore >= 0.5 ? "ACCEPTABLE" :
        qualityScore >= 0.3 ? "POOR" : "FAILED";
}

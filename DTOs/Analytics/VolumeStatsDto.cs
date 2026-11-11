
namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO for chart volume statistics used by DataVolumeChart
/// </summary>
public class VolumeStatsDto
{
    /// <summary>
    /// Labels for x-axis (day names: "Sun", "Mon", etc.)
    /// </summary>
    public List<string> Labels { get; set; } = new();

    /// <summary>
    /// Chart datasets containing the actual data
    /// </summary>
    public List<VolumeDatasetDto> Datasets { get; set; } = new();
}

/// <summary>
/// Individual dataset for the volume chart
/// </summary>
public class VolumeDatasetDto
{
    /// <summary>
    /// Label for the dataset (e.g., "Items Processed")
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Data values corresponding to each label
    /// </summary>
    public List<int> Data { get; set; } = new();

    /// <summary>
    /// Background color for chart bars
    /// </summary>
    public string BackgroundColor { get; set; } = "rgba(147, 51, 234, 0.8)";
}

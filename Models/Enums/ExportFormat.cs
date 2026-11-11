namespace SailNexus.Models.Enums;

/// <summary>
/// Supported data export formats
/// </summary>
public enum ExportFormat
{
    /// <summary>Comma-separated values</summary>
    Csv = 0,
    /// <summary>Excel spreadsheet (.xlsx)</summary>
    Excel = 1,
    /// <summary>PDF document</summary>
    Pdf = 2,
    /// <summary>JSON format</summary>
    Json = 3
}

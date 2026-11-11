using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for DOM replay capture data access following IDesign methodology.
/// Services should use this repository for data access rather than DbContext directly.
/// </summary>
public interface IDomReplayCaptureRepository
{
    /// <summary>
    /// Get DOM replay capture by ID with extracted elements
    /// </summary>
    Task<DomReplayCapture?> GetByIdWithElementsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get DOM replay capture by extraction capture ID with extracted elements
    /// </summary>
    Task<DomReplayCapture?> GetByExtractionCaptureIdWithElementsAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get minimal DOM replay capture info (projection, no large data) by extraction capture ID
    /// </summary>
    Task<DomReplayCaptureMinimalDto?> GetMinimalByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get screenshot base64 string for a capture
    /// </summary>
    Task<string?> GetScreenshotAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get thumbnail base64 string for a capture
    /// </summary>
    Task<string?> GetThumbnailAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get HTML and compression type for decompression
    /// </summary>
    Task<(string? FullHtmlBase64, string? CompressionType)> GetHtmlDataAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get extracted elements for a capture
    /// </summary>
    Task<List<ExtractedElement>> GetElementsByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get extracted elements by field name
    /// </summary>
    Task<List<ExtractedElement>> GetElementsByFieldNameAsync(int extractionCaptureId, string fieldName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get flagged elements for a capture
    /// </summary>
    Task<List<ExtractedElement>> GetFlaggedElementsAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get extracted element by ID
    /// </summary>
    Task<ExtractedElement?> GetElementByIdAsync(int elementId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Check if capture has DOM replay data
    /// </summary>
    Task<bool> ExistsForExtractionCaptureAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Create a new DOM replay capture
    /// </summary>
    Task<DomReplayCapture> CreateAsync(DomReplayCapture capture, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically replace the DOM replay capture for the given ExtractionCaptureId:
    /// deletes any existing capture (cascading its elements) and inserts the new
    /// capture with its elements inside a single database transaction. Throws on
    /// failure — never leaves a capture row with missing or partial elements.
    /// </summary>
    Task<DomReplayCapture> ReplaceAsync(DomReplayCapture capture, IEnumerable<ExtractedElement> elements, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the number of extracted elements currently persisted for an extraction capture.
    /// Used to guard against replacing a populated capture with an empty payload.
    /// </summary>
    Task<int> GetElementCountByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Add extracted elements to an existing capture
    /// </summary>
    Task AddExtractedElementsAsync(IEnumerable<ExtractedElement> elements, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update an extracted element
    /// </summary>
    Task UpdateElementAsync(ExtractedElement element, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete a DOM replay capture
    /// </summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Save all pending changes
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

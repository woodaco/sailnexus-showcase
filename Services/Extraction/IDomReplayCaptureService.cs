using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;
public interface IDomReplayCaptureService
{
    Task<DomReplayCaptureDto?> GetByIdAsync(int id);
    Task<DomReplayCaptureDto?> GetByCaptureIdAsync(int extractionCaptureId);

    Task<DomReplayCaptureMinimalDto?> GetMinimalByCaptureIdAsync(int extractionCaptureId);

    Task<DomReplayCaptureDto> CreateAsync(CreateDomReplayCaptureRequest request);
    Task<string?> GetScreenshotAsync(int extractionCaptureId);
    Task<string?> GetThumbnailAsync(int extractionCaptureId);
    Task<string?> GetDecompressedHtmlAsync(int extractionCaptureId);

    /// <summary>
    /// Get decompressed HTML with <c>data-sdfi-field</c> markers injected for
    /// every tracked element that can be located at retrieval time. This is
    /// what the DOM Replay Viewer consumes — it bypasses scrape-time matcher
    /// failures by re-running the matcher server-side on the fresh HTML.
    /// Falls back to plain decompressed HTML on any error.
    /// </summary>
    Task<string?> GetAnnotatedHtmlAsync(int extractionCaptureId);
    Task<List<ExtractedElementDto>> GetElementsAsync(int extractionCaptureId);
    Task<List<ExtractedElementDto>> GetElementsByFieldAsync(int extractionCaptureId, string fieldName);
    Task<List<ExtractedElementDto>> GetFlaggedElementsAsync(int extractionCaptureId);

    Task UpdateElementCorrectionAsync(int elementId, string correctedValue);

    Task DeleteAsync(int id);

    Task<bool> HasDomReplayAsync(int extractionCaptureId);
}

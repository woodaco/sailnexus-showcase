using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for DOM replay capture data access following IDesign methodology.
/// </summary>
public class DomReplayCaptureRepository : IDomReplayCaptureRepository
{
    private readonly SailboatNexusContext _context;

    public DomReplayCaptureRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<DomReplayCapture?> GetByIdWithElementsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .Include(c => c.ExtractedElements)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<DomReplayCapture?> GetByExtractionCaptureIdWithElementsAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .Include(c => c.ExtractedElements)
            .FirstOrDefaultAsync(c => c.ExtractionCaptureId == extractionCaptureId, cancellationToken);
    }

    public async Task<DomReplayCaptureMinimalDto?> GetMinimalByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .Where(c => c.ExtractionCaptureId == extractionCaptureId)
            .Select(c => new DomReplayCaptureMinimalDto
            {
                Id = c.Id,
                ExtractionCaptureId = c.ExtractionCaptureId,
                OriginalSize = c.OriginalSize,
                CompressedSize = c.CompressedSize,
                CompressionType = c.CompressionType,
                PageTitle = c.PageTitle,
                ViewportWidth = c.ViewportWidth,
                ViewportHeight = c.ViewportHeight,
                CapturedAt = c.CapturedAt,
                ExtractedElementCount = c.ExtractedElements.Count,
                HasScreenshot = c.ScreenshotBase64 != null && c.ScreenshotBase64 != "",
                HasThumbnail = c.ThumbnailBase64 != null && c.ThumbnailBase64 != ""
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string?> GetScreenshotAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .Where(c => c.ExtractionCaptureId == extractionCaptureId)
            .Select(c => c.ScreenshotBase64)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string?> GetThumbnailAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .Where(c => c.ExtractionCaptureId == extractionCaptureId)
            .Select(c => c.ThumbnailBase64)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(string? FullHtmlBase64, string? CompressionType)> GetHtmlDataAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        var result = await _context.DomReplayCaptures
            .Where(c => c.ExtractionCaptureId == extractionCaptureId)
            .Select(c => new { c.FullHtmlBase64, c.CompressionType })
            .FirstOrDefaultAsync(cancellationToken);

        return (result?.FullHtmlBase64, result?.CompressionType);
    }

    public async Task<List<ExtractedElement>> GetElementsByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractedElements
            .Where(e => e.DomReplayCapture != null && e.DomReplayCapture.ExtractionCaptureId == extractionCaptureId)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ExtractedElement>> GetElementsByFieldNameAsync(int extractionCaptureId, string fieldName, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractedElements
            .Where(e => e.DomReplayCapture != null &&
                        e.DomReplayCapture.ExtractionCaptureId == extractionCaptureId &&
                        e.FieldName == fieldName)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ExtractedElement>> GetFlaggedElementsAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractedElements
            .Where(e => e.DomReplayCapture != null &&
                        e.DomReplayCapture.ExtractionCaptureId == extractionCaptureId &&
                        e.IsFlagged)
            .ToListAsync(cancellationToken);
    }

    public async Task<ExtractedElement?> GetElementByIdAsync(int elementId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractedElements.FindAsync(elementId, cancellationToken);
    }

    public async Task<bool> ExistsForExtractionCaptureAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.DomReplayCaptures
            .AnyAsync(c => c.ExtractionCaptureId == extractionCaptureId, cancellationToken);
    }

    public async Task<DomReplayCapture> CreateAsync(DomReplayCapture capture, CancellationToken cancellationToken = default)
    {
        _context.DomReplayCaptures.Add(capture);
        await _context.SaveChangesAsync(cancellationToken);
        return capture;
    }

    public async Task<DomReplayCapture> ReplaceAsync(
        DomReplayCapture capture,
        IEnumerable<ExtractedElement> elements, CancellationToken cancellationToken = default)
    {
        var elementList = elements.ToList();

        // Delete any existing DOM replay for this extraction capture.
        // Cascade delete (configured in DomReplayCaptureMap) removes its
        // ExtractedElements as part of the same DELETE. We save the delete
        // first so the unique index on ExtractionCaptureId doesn't see a
        // duplicate on insert.
        var existing = await _context.DomReplayCaptures
            .FirstOrDefaultAsync(c => c.ExtractionCaptureId == capture.ExtractionCaptureId, cancellationToken);
        if (existing != null)
        {
            _context.DomReplayCaptures.Remove(existing);
            await _context.SaveChangesAsync(cancellationToken);
        }

        _context.DomReplayCaptures.Add(capture);
        foreach (var element in elementList)
        {
            element.DomReplayCapture = capture;
        }
        if (elementList.Count > 0)
        {
            _context.ExtractedElements.AddRange(elementList);
        }
        await _context.SaveChangesAsync(cancellationToken);

        return capture;
    }

    public async Task<int> GetElementCountByExtractionCaptureIdAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractedElements
            .CountAsync(e => e.DomReplayCapture != null &&
                             e.DomReplayCapture.ExtractionCaptureId == extractionCaptureId, cancellationToken);
    }

    public async Task AddExtractedElementsAsync(IEnumerable<ExtractedElement> elements, CancellationToken cancellationToken = default)
    {
        _context.ExtractedElements.AddRange(elements);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateElementAsync(ExtractedElement element, CancellationToken cancellationToken = default)
    {
        _context.ExtractedElements.Update(element);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var capture = await _context.DomReplayCaptures.FindAsync(id, cancellationToken);
        if (capture != null)
        {
            _context.DomReplayCaptures.Remove(capture);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}

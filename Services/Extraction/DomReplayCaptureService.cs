using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Repositories.Abstract;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Extraction;
public class DomReplayCaptureService : IDomReplayCaptureService
{
    private readonly IDomReplayCaptureRepository _repository;
    private readonly IExtractionPipelineCaptureRepository _pipelineCaptureRepository;
    private readonly IHtmlAnnotator _htmlAnnotator;
    private readonly ILogger<DomReplayCaptureService> _logger;

    // Case-insensitive JSON options for deserializing Python snake_case to C# PascalCase
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public DomReplayCaptureService(
        IDomReplayCaptureRepository repository,
        IExtractionPipelineCaptureRepository pipelineCaptureRepository,
        IHtmlAnnotator htmlAnnotator,
        ILogger<DomReplayCaptureService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _pipelineCaptureRepository = pipelineCaptureRepository ?? throw new ArgumentNullException(nameof(pipelineCaptureRepository));
        _htmlAnnotator = htmlAnnotator ?? throw new ArgumentNullException(nameof(htmlAnnotator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<DomReplayCaptureDto?> GetByIdAsync(int id)
    {
        var capture = await _repository.GetByIdWithElementsAsync(id);
        return capture != null ? MapToDto(capture) : null;
    }

    public async Task<DomReplayCaptureDto?> GetByCaptureIdAsync(int extractionCaptureId)
    {
        var capture = await _repository.GetByExtractionCaptureIdWithElementsAsync(extractionCaptureId);
        return capture != null ? MapToDto(capture) : null;
    }

    public async Task<DomReplayCaptureMinimalDto?> GetMinimalByCaptureIdAsync(int extractionCaptureId)
    {
        return await _repository.GetMinimalByExtractionCaptureIdAsync(extractionCaptureId);
    }

    public async Task<DomReplayCaptureDto> CreateAsync(CreateDomReplayCaptureRequest request)
    {
        var incomingElementCount = request.ExtractedElements?.Count ?? 0;

        // Guard: if the incoming payload has no elements but a populated DOM replay
        // already exists for this extraction capture, refuse to replace it. The
        // upsert is destructive (delete + insert with cascade), so replacing a
        // working capture with an empty one would silently erase the tracked
        // elements the user was viewing.
        if (incomingElementCount == 0)
        {
            var existingElementCount = await _repository
                .GetElementCountByExtractionCaptureIdAsync(request.ExtractionCaptureId);
            if (existingElementCount > 0)
            {
                _logger.LogWarning(
                    "Refusing to replace DOM replay for extraction capture {CaptureId}: " +
                    "incoming payload has 0 elements but existing capture has {ExistingCount}. " +
                    "Keeping existing capture.",
                    request.ExtractionCaptureId, existingElementCount);

                var preserved = await _repository
                    .GetByExtractionCaptureIdWithElementsAsync(request.ExtractionCaptureId);
                if (preserved == null)
                    throw new InvalidOperationException(
                        $"DOM replay for extraction capture {request.ExtractionCaptureId} " +
                        $"reported {existingElementCount} elements but could not be reloaded");
                return MapToDto(preserved);
            }
        }

        var capture = new DomReplayCapture
        {
            ExtractionCaptureId = request.ExtractionCaptureId,
            FullHtmlBase64 = request.FullHtmlBase64,
            ComputedStylesBase64 = request.ComputedStylesBase64,
            ViewportWidth = request.ViewportWidth,
            ViewportHeight = request.ViewportHeight,
            ScrollPositionJson = request.ScrollPositionJson,
            ScreenshotBase64 = request.ScreenshotBase64,
            ThumbnailBase64 = request.ThumbnailBase64,
            CompressionType = request.CompressionType,
            OriginalSize = request.OriginalSize,
            CompressedSize = request.CompressedSize,
            PageTitle = request.PageTitle,
            UserAgent = request.UserAgent,
            CapturedAt = request.CapturedAt ?? DateTime.UtcNow
        };

        // Prepare extracted elements — truncate fields to match DB column MaxLength constraints
        var elements = (request.ExtractedElements ?? new List<CreateExtractedElementRequest>())
            .Select(elRequest => new ExtractedElement
            {
                XPath = Truncate(elRequest.XPath, 1000),
                CssSelector = Truncate(elRequest.CssSelector, 500),
                ElementId = Truncate(elRequest.ElementId, 200),
                BoundingBoxJson = Truncate(elRequest.BoundingBoxJson ?? "{}", 200),
                FieldName = Truncate(elRequest.FieldName, 100),
                ExtractedValue = elRequest.ExtractedValue,
                Confidence = elRequest.Confidence,
                InnerHtml = elRequest.InnerHtml,
                OuterHtml = elRequest.OuterHtml,
                TextContent = elRequest.TextContent,
                ExtractedAtStage = Truncate(elRequest.ExtractedAtStage, 50),
                StepNumber = elRequest.StepNumber,
                IsFlagged = elRequest.IsFlagged,
                FlagReason = Truncate(elRequest.FlagReason, 500)
            }).ToList();

        // Delete-then-insert via two SaveChanges calls (no explicit transaction
        // needed — compatible with SqlServerRetryingExecutionStrategy).
        var created = await _repository.ReplaceAsync(capture, elements);

        await _pipelineCaptureRepository.MarkHasVisualCaptureAsync(request.ExtractionCaptureId);

        _logger.LogInformation(
            "Created DOM replay capture {Id} for extraction {CaptureId}, {Size} bytes, {Elements} elements",
            created.Id, request.ExtractionCaptureId, request.CompressedSize, incomingElementCount);

        // Reload with elements for return
        var result = await _repository.GetByIdWithElementsAsync(created.Id);
        if (result == null)
            throw new InvalidOperationException($"Failed to reload DOM capture {created.Id} after creation");
        return MapToDto(result);
    }

    public async Task<string?> GetScreenshotAsync(int extractionCaptureId)
    {
        return await _repository.GetScreenshotAsync(extractionCaptureId);
    }

    public async Task<string?> GetThumbnailAsync(int extractionCaptureId)
    {
        return await _repository.GetThumbnailAsync(extractionCaptureId);
    }

    public async Task<string?> GetDecompressedHtmlAsync(int extractionCaptureId)
    {
        var (fullHtmlBase64, compressionType) = await _repository.GetHtmlDataAsync(extractionCaptureId);

        if (string.IsNullOrEmpty(fullHtmlBase64))
            return null;

        try
        {
            var compressedBytes = Convert.FromBase64String(fullHtmlBase64);

            // Pre-decompression size gate - defense in depth against compression bombs
            const int maxCompressedSize = 10 * 1024 * 1024; // 10 MB
            if (compressedBytes.Length > maxCompressedSize)
            {
                _logger.LogWarning("Compressed HTML exceeds {MaxSize}MB limit for capture {CaptureId}",
                    maxCompressedSize / (1024 * 1024), extractionCaptureId);
                throw new InvalidOperationException($"Compressed HTML exceeds {maxCompressedSize / (1024 * 1024)}MB limit");
            }

            if (compressionType == "gzip")
            {
                const int maxDecompressedSize = 50 * 1024 * 1024; // 50 MB limit
                using var compressedStream = new MemoryStream(compressedBytes);
                using var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress);
                using var limitedStream = new MemoryStream();

                var buffer = new byte[8192];
                int totalRead = 0;
                int bytesRead;
                while ((bytesRead = await gzipStream.ReadAsync(buffer)) > 0)
                {
                    totalRead += bytesRead;
                    if (totalRead > maxDecompressedSize)
                    {
                        _logger.LogWarning("HTML decompression exceeded {MaxSize}MB limit for capture {CaptureId}",
                            maxDecompressedSize / (1024 * 1024), extractionCaptureId);
                        throw new InvalidOperationException($"Decompressed HTML exceeds {maxDecompressedSize / (1024 * 1024)}MB limit");
                    }
                    limitedStream.Write(buffer, 0, bytesRead);
                }
                return Encoding.UTF8.GetString(limitedStream.ToArray());
            }
            else if (compressionType == null || compressionType.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                // Uncompressed - decode directly
                return Encoding.UTF8.GetString(compressedBytes);
            }
            else
            {
                _logger.LogError("Unsupported compression type '{CompressionType}' for capture {CaptureId}",
                    compressionType, extractionCaptureId);
                throw new InvalidOperationException($"Unsupported compression type: {compressionType}");
            }
        }
        catch (InvalidOperationException)
        {
            throw; // Re-throw size limit exceptions
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to decompress HTML for capture {CaptureId}", extractionCaptureId);
            throw new InvalidOperationException($"HTML data is corrupt for capture {extractionCaptureId}", ex);
        }
    }

    public async Task<string?> GetAnnotatedHtmlAsync(int extractionCaptureId)
    {
        var html = await GetDecompressedHtmlAsync(extractionCaptureId);
        if (string.IsNullOrEmpty(html)) return html;

        var elements = await GetElementsAsync(extractionCaptureId);
        if (elements.Count == 0) return html;

        return _htmlAnnotator.Annotate(extractionCaptureId, html, elements);
    }

    public async Task<List<ExtractedElementDto>> GetElementsAsync(int extractionCaptureId)
    {
        var elements = await _repository.GetElementsByExtractionCaptureIdAsync(extractionCaptureId);
        return elements.Select(MapElementToDto).ToList();
    }

    public async Task<List<ExtractedElementDto>> GetElementsByFieldAsync(int extractionCaptureId, string fieldName)
    {
        var elements = await _repository.GetElementsByFieldNameAsync(extractionCaptureId, fieldName);
        return elements.Select(MapElementToDto).ToList();
    }

    public async Task<List<ExtractedElementDto>> GetFlaggedElementsAsync(int extractionCaptureId)
    {
        var elements = await _repository.GetFlaggedElementsAsync(extractionCaptureId);
        return elements.Select(MapElementToDto).ToList();
    }

    public async Task UpdateElementCorrectionAsync(int elementId, string correctedValue)
    {
        var element = await _repository.GetElementByIdAsync(elementId);

        if (element == null)
            throw new KeyNotFoundException($"Element {elementId} not found");

        element.CorrectedValue = correctedValue;
        element.WasCorrected = true;

        await _repository.UpdateElementAsync(element);

        _logger.LogInformation("Updated correction for element {ElementId}, field {FieldName}", elementId, element.FieldName);
    }

    public async Task DeleteAsync(int id)
    {
        await _repository.DeleteAsync(id);
        _logger.LogInformation("Deleted DOM replay capture {Id}", id);
    }

    public async Task<bool> HasDomReplayAsync(int extractionCaptureId)
    {
        return await _repository.ExistsForExtractionCaptureAsync(extractionCaptureId);
    }

    private DomReplayCaptureDto MapToDto(DomReplayCapture capture)
    {
        return new DomReplayCaptureDto
        {
            Id = capture.Id,
            ExtractionCaptureId = capture.ExtractionCaptureId,
            FullHtmlBase64 = capture.FullHtmlBase64,
            ComputedStylesBase64 = capture.ComputedStylesBase64,
            ViewportWidth = capture.ViewportWidth,
            ViewportHeight = capture.ViewportHeight,
            ScrollPositionJson = capture.ScrollPositionJson,
            ScreenshotBase64 = capture.ScreenshotBase64,
            ThumbnailBase64 = capture.ThumbnailBase64,
            CompressionType = capture.CompressionType,
            OriginalSize = capture.OriginalSize,
            CompressedSize = capture.CompressedSize,
            PageTitle = capture.PageTitle,
            UserAgent = capture.UserAgent,
            CapturedAt = capture.CapturedAt,
            ExtractedElements = capture.ExtractedElements?.Select(MapElementToDto).ToList() ?? new()
        };
    }

    private ExtractedElementDto MapElementToDto(ExtractedElement element)
    {
        var dto = new ExtractedElementDto
        {
            Id = element.Id,
            DomReplayCaptureId = element.DomReplayCaptureId,
            XPath = element.XPath,
            CssSelector = element.CssSelector,
            ElementId = element.ElementId,
            FieldName = element.FieldName,
            ExtractedValue = element.ExtractedValue,
            Confidence = element.Confidence,
            InnerHtml = element.InnerHtml,
            OuterHtml = element.OuterHtml,
            TextContent = element.TextContent,
            ExtractedAtStage = element.ExtractedAtStage,
            StepNumber = element.StepNumber,
            IsFlagged = element.IsFlagged,
            FlagReason = element.FlagReason,
            WasCorrected = element.WasCorrected,
            CorrectedValue = element.CorrectedValue
        };

        // Parse bounding box (Python sends lowercase keys like x, y, width, height)
        if (!string.IsNullOrEmpty(element.BoundingBoxJson))
        {
            try
            {
                dto.BoundingBox = JsonSerializer.Deserialize<BoundingBoxDto>(element.BoundingBoxJson, _jsonOptions) ?? new();
            }
            catch
            {
                dto.BoundingBox = new BoundingBoxDto();
            }
        }

        return dto;
    }

    private static string Truncate(string? value, int maxLength)
        => value is null ? "" : value.Length <= maxLength ? value : value[..maxLength];
}

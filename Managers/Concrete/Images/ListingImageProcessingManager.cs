using Hangfire;
using SailNexus.DTOs.Boats;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Implementation of <see cref="IListingImageProcessingManager"/>. Lifted
/// from <c>ImageManager.Listings.cs</c> as part of T-0688.
/// </summary>
public sealed class ListingImageProcessingManager : IListingImageProcessingManager
{
    private readonly IImageRepository _imageRepository;
    private readonly IContentAddressablePaths _imagePaths;
    private readonly IContentAddressableImageDownloader _imageDownloader;
    private readonly IContentAddressableImageWriter _imageWriter;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAuditTrailService _auditTrailService;
    private readonly ILogger<ListingImageProcessingManager> _logger;

    public ListingImageProcessingManager(
        IImageRepository imageRepository,
        IContentAddressablePaths imagePaths,
        IContentAddressableImageDownloader imageDownloader,
        IContentAddressableImageWriter imageWriter,
        IBackgroundJobClient backgroundJobClient,
        IAuditTrailService auditTrailService,
        ILogger<ListingImageProcessingManager> logger)
    {
        _imageRepository = imageRepository;
        _imagePaths = imagePaths;
        _imageDownloader = imageDownloader;
        _imageWriter = imageWriter;
        _backgroundJobClient = backgroundJobClient;
        _auditTrailService = auditTrailService;
        _logger = logger;
    }

    public async Task<ImageProcessingResponse> ProcessListingImagesAsync(int listingId, CancellationToken cancellationToken = default)
    {
        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null) throw new ArgumentException("Listing not found");

        var imagesToProcess = listing.Images
            .Where(img => img.IsActive && !img.IsStored && !string.IsNullOrEmpty(img.Url))
            .ToList();

        if (!imagesToProcess.Any())
        {
            return new ImageProcessingResponse
            {
                ListingId = listingId,
                DownloadResult = new ImageDownloadResultResponse { DownloadedImages = 0, SkippedImages = listing.Images.Count(i => i.IsStored), FailedImages = 0 },
                ProcessingResult = new ImageProcessingResultResponse { ProcessedImages = 0, SkippedImages = listing.Images.Count(i => i.IsStored), FailedImages = 0 },
                UploadResult = new ImageUploadResultResponse { UploadedImages = 0, FailedUploads = 0, TotalBytesUploaded = 0 }
            };
        }

        int downloaded = 0, failed = 0, deduplicated = 0;
        long totalBytes = 0;

        foreach (var image in imagesToProcess)
        {
            var result = await _imageDownloader.DownloadAndStoreAsync(image.Url);

            if (result.Success)
            {
                image.ContentHash = result.ContentHash;
                image.StoragePath = result.StoragePath;
                image.IsStored = true;
                image.SizeInBytes = result.SizeBytes;
                image.Width = result.Width;
                image.Height = result.Height;
                image.FileFormat = result.FileFormat;
                image.MimeType = result.MimeType;
                image.ProcessedDate = DateTime.UtcNow;
                image.LastUpdatedDate = DateTime.UtcNow;
                image.StorageError = null;

                downloaded++;
                totalBytes += result.SizeBytes;
                if (result.IsDuplicate) deduplicated++;
            }
            else
            {
                image.StorageError = result.Error;
                image.LastUpdatedDate = DateTime.UtcNow;
                failed++;
            }
        }

        await _imageRepository.SaveChangesAsync(cancellationToken);

        var primaryImage = listing.Images
            .Where(img => img.IsActive && img.IsStored && !string.IsNullOrEmpty(img.ContentHash))
            .OrderBy(img => img.IsPrimary ? 0 : 1)
            .ThenBy(img => img.DisplayOrder)
            .FirstOrDefault();

        if (primaryImage != null && listing.MainImageUrl != _imagePaths.GetImageUrl(primaryImage.ContentHash!, "original"))
        {
            listing.MainImageUrl = _imagePaths.GetImageUrl(primaryImage.ContentHash!, "original");
            await _imageRepository.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Processed {Downloaded} images for listing {ListingId} ({Dedup} deduplicated, {Failed} failed)",
            downloaded, listingId, deduplicated, failed);

        return new ImageProcessingResponse
        {
            ListingId = listingId,
            DownloadResult = new ImageDownloadResultResponse
            {
                DownloadedImages = downloaded,
                SkippedImages = deduplicated,
                FailedImages = failed
            },
            ProcessingResult = new ImageProcessingResultResponse
            {
                ProcessedImages = downloaded,
                SkippedImages = deduplicated,
                FailedImages = failed
            },
            UploadResult = new ImageUploadResultResponse
            {
                UploadedImages = downloaded,
                FailedUploads = failed,
                TotalBytesUploaded = totalBytes
            }
        };
    }

    public Task<BulkProcessImagesResponse> BulkProcessImagesAsync(List<int> listingIds, int? maxConcurrent)
    {
        var results = new List<ImageProcessingResponse>();

        foreach (var listingId in listingIds)
        {
            _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
                job => job.ProcessListingImagesAsync(listingId));
        }

        return Task.FromResult(new BulkProcessImagesResponse
        {
            ProcessedListings = 0,
            Results = results,
            TotalImagesProcessed = 0,
            TotalErrors = 0
        });
    }

    public async Task UploadImagesAsync(int listingId, List<IFormFile> images, string userId)
    {
        if (listingId <= 0) throw new ArgumentException("Invalid listing ID");
        ImageUploadValidation.ValidateUploadBatch(images);

        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null) throw new ArgumentException("Listing not found");

        var displayOrder = listing.Images.Count > 0 ? listing.Images.Max(img => img.DisplayOrder) + 1 : 0;

        foreach (var imageFile in images)
        {
            var extension = ImageUploadValidation.ValidateUploadFile(imageFile);

            using var memoryStream = new MemoryStream();
            await imageFile.CopyToAsync(memoryStream);
            var imageBytes = memoryStream.ToArray();

            var mimeType = ImageUploadValidation.ResolveMimeType(extension);

            var result = await _imageWriter.StoreImageAsync(imageBytes, mimeType);

            if (result.Success)
            {
                var listingImage = new Models.Listings.ListingImage
                {
                    Url = $"uploaded:{imageFile.FileName}",
                    BoatListingId = listingId,
                    BoatListing = listing,
                    ContentHash = result.ContentHash,
                    StoragePath = result.StoragePath,
                    IsStored = true,
                    SizeInBytes = result.SizeBytes,
                    Width = result.Width,
                    Height = result.Height,
                    FileFormat = result.FileFormat,
                    MimeType = result.MimeType,
                    DisplayOrder = displayOrder++,
                    IsPrimary = !listing.Images.Any(img => img.IsActive && img.IsPrimary),
                    ProcessedDate = DateTime.UtcNow,
                    CreatedDate = DateTime.UtcNow,
                    IsActive = true
                };

                await _imageRepository.AddListingImageAsync(listingImage);
            }
        }

        await _auditTrailService.LogActionAsync("UPLOAD_IMAGES", "BoatListing", listingId, userId, null,
            new { ImageCount = images.Count }, $"Uploaded {images.Count} images");
    }
}

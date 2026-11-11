using Hangfire;
using SailNexus.DTOs.Boats;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Models.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Implementation of <see cref="IBoatImageManager"/>. Lifted from
/// <c>ImageManager.Boats.cs</c> as part of T-0688.
/// </summary>
public sealed class BoatImageManager : IBoatImageManager
{
    private readonly IImageRepository _imageRepository;
    private readonly IContentAddressablePaths _imagePaths;
    private readonly IContentAddressableImageDownloader _imageDownloader;
    private readonly IContentAddressableImageWriter _imageWriter;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAuditTrailService _auditTrailService;
    private readonly ILogger<BoatImageManager> _logger;

    public BoatImageManager(
        IImageRepository imageRepository,
        IContentAddressablePaths imagePaths,
        IContentAddressableImageDownloader imageDownloader,
        IContentAddressableImageWriter imageWriter,
        IBackgroundJobClient backgroundJobClient,
        IAuditTrailService auditTrailService,
        ILogger<BoatImageManager> logger)
    {
        _imageRepository = imageRepository;
        _imagePaths = imagePaths;
        _imageDownloader = imageDownloader;
        _imageWriter = imageWriter;
        _backgroundJobClient = backgroundJobClient;
        _auditTrailService = auditTrailService;
        _logger = logger;
    }

    public async Task<ImageAnalysisJobResponse> AnalyzeBoatModelImagesAsync(int boatId)
    {
        var boat = await _imageRepository.GetBoatWithImagesAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        var activeImages = boat.Images.Where(img => img.IsActive).ToList();
        var pendingCount = activeImages.Count(img => !img.IsAnalyzed);
        var analyzedCount = activeImages.Count(img => img.IsAnalyzed);

        if (pendingCount == 0)
        {
            return new ImageAnalysisJobResponse
            {
                ListingId = boatId,
                IsQueued = false,
                ImagesPendingAnalysis = 0,
                ImagesAlreadyAnalyzed = analyzedCount,
                Message = "All images are already analyzed"
            };
        }

        var jobId = _backgroundJobClient.Enqueue<BoatImageAnalysisJob>(
            job => job.AnalyzeBoatImagesAsync(boatId));

        return new ImageAnalysisJobResponse
        {
            ListingId = boatId,
            JobId = jobId,
            IsQueued = true,
            ImagesPendingAnalysis = pendingCount,
            ImagesAlreadyAnalyzed = analyzedCount,
            Message = $"Enqueued analysis for {pendingCount} images"
        };
    }

    public async Task<List<BoatImageDto>> GetBoatImagesAsync(int boatId)
    {
        var images = await _imageRepository.GetImagesByBoatIdAsync(boatId);
        return images.Select(img =>
        {
            var isStored = img.IsStored && !string.IsNullOrEmpty(img.ContentHash);
            var primaryUrl = isStored
                ? _imagePaths.GetImageUrl(img.ContentHash!, "original")
                : $"/api/images/proxy/{img.Id}";
            var proxyFallback = $"/api/images/proxy/{img.Id}";

            return new BoatImageDto
            {
                Id = img.Id,
                BoatId = img.BoatId,
                Url = primaryUrl,
                LocalPath = img.LocalPath,
                AltText = img.AltText,
                DisplayOrder = img.DisplayOrder,
                IsPrimary = img.IsPrimary,
                ImageType = img.ImageType,
                Width = img.Width,
                Height = img.Height,
                SizeInBytes = img.SizeInBytes,
                FileFormat = img.FileFormat,
                CreatedDate = img.CreatedDate,
                LastUpdatedDate = img.LastUpdatedDate,
                IsActive = img.IsActive,
                ContentHash = img.ContentHash,
                IsStored = img.IsStored,
                ProcessedSizes = isStored ? new ProcessedImageUrlsResponse
                {
                    Thumbnail = _imagePaths.GetImageUrl(img.ContentHash!, "thumbnail"),
                    Small = _imagePaths.GetImageUrl(img.ContentHash!, "small"),
                    Medium = _imagePaths.GetImageUrl(img.ContentHash!, "medium"),
                    Large = _imagePaths.GetImageUrl(img.ContentHash!, "large"),
                    Original = _imagePaths.GetImageUrl(img.ContentHash!, "original")
                } : new ProcessedImageUrlsResponse
                {
                    Thumbnail = proxyFallback,
                    Small = proxyFallback,
                    Medium = proxyFallback,
                    Large = proxyFallback,
                    Original = proxyFallback
                },
                QualityScore = img.QualityScore,
                AiGeneratedAltText = img.AiGeneratedAltText,
                IsPrimaryCandidate = img.IsPrimaryCandidate,
                AnalysisConfidence = img.AnalysisConfidence,
                IsAnalyzed = img.IsAnalyzed,
                FocalPointX = img.FocalPointX,
                FocalPointY = img.FocalPointY
            };
        }).ToList();
    }

    public async Task<BoatImageDto> CreateBoatImageAsync(int boatId, string url, string? altText, string? imageType, int displayOrder)
    {
        var boat = await _imageRepository.GetBoatWithImagesAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        var image = new BoatImage
        {
            BoatId = boatId,
            Url = url,
            AltText = altText,
            ImageType = imageType,
            DisplayOrder = displayOrder,
            IsPrimary = !boat.Images.Any(img => img.IsActive),
            Boat = boat
        };

        var created = await _imageRepository.AddAsync(image);
        await _auditTrailService.LogActionAsync("CREATE_BOAT_IMAGE", "Boat", boatId, "System", null,
            new { ImageId = created.Id, Url = url }, "Created boat image");

        return new BoatImageDto
        {
            Id = created.Id,
            BoatId = created.BoatId,
            Url = created.ContentUrl ?? $"/api/images/proxy/{created.Id}",
            LocalPath = created.LocalPath,
            AltText = created.AltText,
            DisplayOrder = created.DisplayOrder,
            IsPrimary = created.IsPrimary,
            ImageType = created.ImageType,
            Width = created.Width,
            Height = created.Height,
            SizeInBytes = created.SizeInBytes,
            FileFormat = created.FileFormat,
            CreatedDate = created.CreatedDate,
            LastUpdatedDate = created.LastUpdatedDate,
            IsActive = created.IsActive,
            QualityScore = created.QualityScore,
            AiGeneratedAltText = created.AiGeneratedAltText,
            IsPrimaryCandidate = created.IsPrimaryCandidate,
            AnalysisConfidence = created.AnalysisConfidence,
            IsAnalyzed = created.IsAnalyzed,
            FocalPointX = created.FocalPointX,
            FocalPointY = created.FocalPointY
        };
    }

    public async Task<BoatImageDto> UpdateBoatImageAsync(int imageId, string? altText, string? imageType, int? displayOrder, bool? isPrimary)
    {
        var image = await _imageRepository.GetByIdAsync(imageId);
        if (image == null) throw new ArgumentException("Boat image not found");

        if (altText != null) image.AltText = altText;
        if (imageType != null) image.ImageType = imageType;
        if (displayOrder.HasValue) image.DisplayOrder = displayOrder.Value;
        if (isPrimary.HasValue) image.IsPrimary = isPrimary.Value;

        image.LastUpdatedDate = DateTime.UtcNow;

        var updated = await _imageRepository.UpdateAsync(image);
        await _auditTrailService.LogActionAsync("UPDATE_BOAT_IMAGE", "BoatImage", imageId, "System", null,
            new { AltText = altText, ImageType = imageType, DisplayOrder = displayOrder, IsPrimary = isPrimary }, "Updated boat image");

        return new BoatImageDto
        {
            Id = updated.Id,
            BoatId = updated.BoatId,
            Url = updated.ContentUrl ?? $"/api/images/proxy/{updated.Id}",
            LocalPath = updated.LocalPath,
            AltText = updated.AltText,
            DisplayOrder = updated.DisplayOrder,
            IsPrimary = updated.IsPrimary,
            ImageType = updated.ImageType,
            Width = updated.Width,
            Height = updated.Height,
            SizeInBytes = updated.SizeInBytes,
            FileFormat = updated.FileFormat,
            CreatedDate = updated.CreatedDate,
            LastUpdatedDate = updated.LastUpdatedDate,
            IsActive = updated.IsActive,
            QualityScore = updated.QualityScore,
            AiGeneratedAltText = updated.AiGeneratedAltText,
            IsPrimaryCandidate = updated.IsPrimaryCandidate,
            AnalysisConfidence = updated.AnalysisConfidence,
            IsAnalyzed = updated.IsAnalyzed,
            FocalPointX = updated.FocalPointX,
            FocalPointY = updated.FocalPointY
        };
    }

    public async Task<bool> DeleteBoatImageAsync(int imageId)
    {
        var image = await _imageRepository.GetByIdAsync(imageId);
        if (image == null) return false;

        image.IsActive = false;
        await _imageRepository.UpdateAsync(image);

        await _auditTrailService.LogActionAsync("DELETE_BOAT_IMAGE", "BoatImage", imageId, "System", null, null, "Deleted boat image");
        return true;
    }

    public async Task<bool> SetPrimaryBoatImageAsync(int boatId, int imageId)
    {
        var images = await _imageRepository.GetImagesByBoatIdAsync(boatId);
        var targetImage = images.FirstOrDefault(img => img.Id == imageId);

        if (targetImage == null) return false;

        foreach (var image in images)
        {
            if (image.IsPrimary && image.Id != imageId)
            {
                image.IsPrimary = false;
                image.LastUpdatedDate = DateTime.UtcNow;
                await _imageRepository.UpdateAsync(image);
            }
        }

        targetImage.IsPrimary = true;
        targetImage.LastUpdatedDate = DateTime.UtcNow;
        await _imageRepository.UpdateAsync(targetImage);

        await _auditTrailService.LogActionAsync("SET_PRIMARY_BOAT_IMAGE", "Boat", boatId, "System", null,
            new { ImageId = imageId }, "Set primary boat image");
        return true;
    }

    public async Task<int> ProcessBoatImagesAsync(int boatId)
    {
        var boat = await _imageRepository.GetBoatWithImagesAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        var processedCount = 0;
        foreach (var image in boat.Images.Where(img => img.IsActive && !img.IsStored && string.IsNullOrEmpty(img.StorageError)))
        {
            var result = await _imageDownloader.DownloadAndStoreAsync(image.Url);
            if (result.Success)
            {
                image.ContentHash = result.ContentHash;
                image.StoragePath = result.StoragePath;
                image.IsStored = true;
                image.MimeType = result.MimeType;
                image.ProcessedDate = DateTime.UtcNow;
                image.StorageError = null;
                image.LocalPath = $"wwwroot/images/content/{result.StoragePath}";
                image.Width = result.Width;
                image.Height = result.Height;
                image.SizeInBytes = result.SizeBytes;
                image.FileFormat = result.FileFormat;
                image.LastUpdatedDate = DateTime.UtcNow;
                await _imageRepository.UpdateAsync(image);
                processedCount++;
            }
            else
            {
                image.StorageError = result.Error ?? "Download failed";
                image.LastUpdatedDate = DateTime.UtcNow;
                await _imageRepository.UpdateAsync(image);
            }
        }

        await _auditTrailService.LogActionAsync("PROCESS_BOAT_IMAGES", "Boat", boatId, "System", null,
            new { ProcessedCount = processedCount }, $"Processed {processedCount} boat images");
        return processedCount;
    }

    public async Task UploadBoatImagesAsync(int boatId, List<IFormFile> images, string userId)
    {
        if (boatId <= 0) throw new ArgumentException("Invalid boat ID");
        ImageUploadValidation.ValidateUploadBatch(images);

        var boat = await _imageRepository.GetBoatWithImagesAsync(boatId);
        if (boat == null) throw new ArgumentException("Boat not found");

        var displayOrder = boat.Images.Count > 0 ? boat.Images.Max(img => img.DisplayOrder) + 1 : 0;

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
                await CreateBoatImageAsync(boatId, _imagePaths.GetImageUrl(result.ContentHash!, "original"),
                    null, "User Upload", displayOrder++);
            }
        }

        await _auditTrailService.LogActionAsync("UPLOAD_BOAT_IMAGES", "Boat", boatId, userId, null,
            new { ImageCount = images.Count }, $"Uploaded {images.Count} boat images");
    }
}

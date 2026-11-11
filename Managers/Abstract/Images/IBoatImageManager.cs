using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Images;

/// <summary>
/// Catalog-side boat-model image surface (distinct from listing images,
/// which are scraped marketplace ads). Lifted from the god
/// <c>IImageManager</c> as part of the T-0688 image-trio split.
/// </summary>
public interface IBoatImageManager
{
    Task<List<BoatImageDto>> GetBoatImagesAsync(int boatId);
    Task<BoatImageDto> CreateBoatImageAsync(int boatId, string url, string? altText, string? imageType, int displayOrder);
    Task<BoatImageDto> UpdateBoatImageAsync(int imageId, string? altText, string? imageType, int? displayOrder, bool? isPrimary);
    Task<bool> DeleteBoatImageAsync(int imageId);
    Task<bool> SetPrimaryBoatImageAsync(int boatId, int imageId);
    Task<int> ProcessBoatImagesAsync(int boatId);
    Task UploadBoatImagesAsync(int boatId, List<IFormFile> images, string userId);
    Task<ImageAnalysisJobResponse> AnalyzeBoatModelImagesAsync(int boatId);
}

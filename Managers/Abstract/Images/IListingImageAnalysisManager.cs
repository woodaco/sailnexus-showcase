using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Images;

/// <summary>
/// LLM-based image classification / reorder surface for listing images.
/// Lifted from the god <c>IImageManager</c> as part of the T-0688
/// image-trio split. Enqueues background analysis jobs and reports status;
/// the actual LLM round-trips live in <c>ImageAnalysisJob</c>.
/// </summary>
public interface IListingImageAnalysisManager
{
    Task<ImageAnalysisJobResponse> AnalyzeAndReorderImagesAsync(int listingId);
    Task<ImageAnalysisStatusResponse> GetImageAnalysisStatusAsync(int listingId);
}

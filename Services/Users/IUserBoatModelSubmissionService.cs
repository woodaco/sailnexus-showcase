using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;

namespace SailNexus.Services.Users;

/// <summary>
/// User-side boat-model submission lifecycle + boat-model matcher.
/// Narrow slice of the former IUserSubmissionService god-interface
/// (T-0688 Wave D). Backs the /api/submissions/boats/* surface on
/// UserBoatModelSubmissionsController.
/// </summary>
public interface IUserBoatModelSubmissionService
{
    Task<List<BoatModelSuggestionDto>> GetBoatModelSuggestionsAsync(BoatModelMatchRequest request);

    Task<BoatMatchingResult> AnalyzeBoatMatchAsync(BoatMatchingInput input);

    /// <summary>
    /// Submit a new boat model.
    /// </summary>
    Task<SubmissionResultDto> SubmitBoatModelAsync(UserSubmittedBoatModelRequest request, int userId);

    Task<PagedResult<BoatDto>> GetUserBoatModelsAsync(int userId, int page = 1, int pageSize = 20, string? status = null);

    /// <summary>
    /// Get a specific boat model by ID (user must own it).
    /// </summary>
    Task<BoatDto?> GetUserBoatModelByIdAsync(int boatId, int userId);

    Task<SubmissionResultDto> UpdateUserBoatModelAsync(int boatId, UserSubmittedBoatModelRequest request, int userId);

    Task<bool> DeleteUserBoatModelAsync(int boatId, int userId);

    /// <summary>
    /// Upload images for a user-submitted boat model.
    /// </summary>
    Task<List<string>> UploadBoatModelImagesAsync(int boatId, List<Microsoft.AspNetCore.Http.IFormFile> images, int userId);
}

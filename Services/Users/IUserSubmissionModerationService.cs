using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Services.Users;

/// <summary>
/// Admin moderation of user-submitted listings and boat models.
/// Narrow slice of the former IUserSubmissionService god-interface
/// (T-0688 Wave D). Backs the /api/submissions/admin/* and
/// /api/moderation/bulk-* surfaces on
/// UserSubmissionsModerationController.
/// </summary>
public interface IUserSubmissionModerationService
{
    Task<bool> ApproveSubmissionAsync(int entityId, bool isListing, int adminUserId, string? notes = null);

    Task<bool> RejectSubmissionAsync(int entityId, bool isListing, int adminUserId, string notes);

    Task<PagedResult<PendingSubmissionDto>> GetPendingSubmissionsAsync(int page = 1, int pageSize = 20, bool listingsOnly = false, bool? systemDiscoveredOnly = null);
}

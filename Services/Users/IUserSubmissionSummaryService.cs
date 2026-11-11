using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Users;

/// <summary>
/// Cross-cutting aggregated view of a user's submission state (listing
/// counts by status + boat-model counts by status + trust flags).
/// Narrow slice of the former IUserSubmissionService god-interface
/// (T-0688 Wave D). Spans listings + boat models, so kept distinct from
/// the per-domain Listing / BoatModel submission services. Backs
/// /api/submissions/summary on UserSubmissionsController.
/// </summary>
public interface IUserSubmissionSummaryService
{
    Task<UserSubmissionSummaryDto> GetUserSubmissionSummaryAsync(int userId);
}

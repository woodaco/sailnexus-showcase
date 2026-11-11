using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Users;

/// <summary>
/// Aggregated submission-state view for a single user: listing counts
/// by status + boat-model counts by status + verified-submitter flag +
/// approvals-until-trusted countdown. Narrow implementation of
/// <see cref="IUserSubmissionSummaryService"/> — one of the four
/// services that replaced the <c>UserSubmissionService</c> god-class
/// (T-0688 Wave D). Spans both listings and boat models so it stays
/// distinct from the per-domain submission services.
/// </summary>
public class UserSubmissionSummaryService : IUserSubmissionSummaryService
{
    private readonly SailboatNexusContext _context;

    public UserSubmissionSummaryService(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<UserSubmissionSummaryDto> GetUserSubmissionSummaryAsync(int userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null)
        {
            return new UserSubmissionSummaryDto();
        }

        var listingCounts = await _context.BoatListings
            .Where(l => l.SubmittedByUserId == userId && !l.IsDeleted)
            .GroupBy(l => l.SubmissionStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        var boatModelCounts = await _context.Boats
            .Where(b => b.SubmittedByUserId == userId)
            .GroupBy(b => b.SubmissionStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        return new UserSubmissionSummaryDto
        {
            TotalListings = listingCounts.Values.Sum(),
            ApprovedListings = listingCounts.GetValueOrDefault("Approved", 0),
            PendingListings = listingCounts.GetValueOrDefault("Pending", 0),
            RejectedListings = listingCounts.GetValueOrDefault("Rejected", 0),
            TotalBoatModels = boatModelCounts.Values.Sum(),
            ApprovedBoatModels = boatModelCounts.GetValueOrDefault("Approved", 0),
            IsVerifiedSubmitter = user.IsVerifiedSubmitter,
            ApprovalsUntilTrusted = Math.Max(0, UserSubmissionQuality.ApprovalsForTrust - user.ApprovedSubmissionCount)
        };
    }
}

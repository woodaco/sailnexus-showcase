using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Users;

/// <summary>
/// Pure quality-scoring + auto-approval logic shared across the
/// user-submission service family. Internal static helpers (T-0688
/// Wave A/B/C convention: scoring + trust math stays static, not
/// interfaces). <see cref="ShouldAutoApproveAsync"/> is the only async
/// method here because it reads the submitter's verified-submitter
/// flag + approved-submission count from the user record.
/// </summary>
internal static class UserSubmissionQuality
{
    /// <summary>
    /// After this many approved submissions, the user is auto-trusted
    /// for future submissions. Manual <see cref="Models.User.IsVerifiedSubmitter"/>
    /// also bypasses this gate.
    /// </summary>
    public const int ApprovalsForTrust = 3;

    public static async Task<bool> ShouldAutoApproveAsync(SailboatNexusContext context, int userId)
    {
        var user = await context.Users.FindAsync(userId);
        if (user == null)
        {
            return false;
        }

        // Manual trust flag overrides
        if (user.IsVerifiedSubmitter)
        {
            return true;
        }

        // After N approved submissions, auto-approve
        return user.ApprovedSubmissionCount >= ApprovalsForTrust;
    }

    public static decimal CalculateSubmissionQualityScore(UserSubmittedListingRequest request)
    {
        var score = 0.0m;

        // Required fields complete (25%)
        score += 0.25m;

        // Description quality (15%)
        if (request.Description?.Length > 100) score += 0.08m;
        if (request.Description?.Length > 500) score += 0.07m;

        // Matched to existing boat model (15%)
        if (request.MatchedBoatId.HasValue) score += 0.15m;

        // Specifications completeness (20%)
        if (request.Beam.HasValue) score += 0.03m;
        if (request.Draft.HasValue) score += 0.03m;
        if (request.Displacement.HasValue) score += 0.03m;
        if (request.EngineHorsepower.HasValue) score += 0.03m;
        if (request.EngineHours.HasValue) score += 0.03m;
        if (!string.IsNullOrEmpty(request.HullMaterial)) score += 0.02m;
        if (!string.IsNullOrEmpty(request.RigType)) score += 0.02m;
        if (request.Berths.HasValue) score += 0.01m;

        // Location completeness (10%)
        score += 0.10m; // Required, so always present

        // Contact info (10%)
        score += 0.05m; // Required email
        if (!string.IsNullOrEmpty(request.ContactPhone)) score += 0.05m;

        // Condition specified (5%)
        if (!string.IsNullOrEmpty(request.Condition)) score += 0.05m;

        return Math.Min(1.0m, score);
    }

    public static decimal CalculateBoatModelQualityScore(UserSubmittedBoatModelRequest request)
    {
        var score = 0.0m;

        // Required fields (20%)
        score += 0.20m;

        // Production timeline (10%)
        if (request.YearIntroduced.HasValue) score += 0.05m;
        if (request.YearDiscontinued.HasValue) score += 0.05m;

        // Dimensions (15%)
        if (request.LengthWaterline.HasValue) score += 0.03m;
        if (request.Beam.HasValue) score += 0.04m;
        if (request.Draft.HasValue) score += 0.04m;
        if (request.Displacement.HasValue) score += 0.04m;

        // Designer/Builder (15%)
        if (!string.IsNullOrEmpty(request.Designer)) score += 0.10m;
        if (!string.IsNullOrEmpty(request.Builder)) score += 0.05m;

        // Hull/Rig configuration (10%)
        if (!string.IsNullOrEmpty(request.HullType)) score += 0.03m;
        if (!string.IsNullOrEmpty(request.HullMaterial)) score += 0.02m;
        if (!string.IsNullOrEmpty(request.RigType)) score += 0.03m;
        if (!string.IsNullOrEmpty(request.KeelType)) score += 0.02m;

        // Sail area (10%)
        if (request.SailAreaTotal.HasValue) score += 0.10m;

        // Accommodations (5%)
        if (request.Berths.HasValue) score += 0.02m;
        if (request.Cabins.HasValue) score += 0.02m;
        if (request.Heads.HasValue) score += 0.01m;

        // External sources (15%)
        if (!string.IsNullOrEmpty(request.SailboatDataUrl)) score += 0.08m;
        if (!string.IsNullOrEmpty(request.WikipediaUrl)) score += 0.04m;
        if (!string.IsNullOrEmpty(request.OfficialWebsite)) score += 0.03m;

        return Math.Min(1.0m, score);
    }

    /// <summary>
    /// Calculates a quality score for inline boat model creations based
    /// on data completeness. Score ranges from 0.55 (essential only) to
    /// 0.75 (fully detailed).
    /// </summary>
    public static decimal CalculateInlineModelQualityScore(InlineBoatModelRequest request)
    {
        // Base score for essential fields (make, model, length)
        decimal score = 0.55m;

        // +0.05 for designer
        if (!string.IsNullOrWhiteSpace(request.Designer))
            score += 0.05m;

        // +0.03 each for beam and draft
        if (request.Beam.HasValue && request.Beam > 0)
            score += 0.03m;
        if (request.Draft.HasValue && request.Draft > 0)
            score += 0.03m;

        // +0.02 each for hull type, rig type, keel type
        if (!string.IsNullOrWhiteSpace(request.HullType))
            score += 0.02m;
        if (!string.IsNullOrWhiteSpace(request.RigType))
            score += 0.02m;
        if (!string.IsNullOrWhiteSpace(request.KeelType))
            score += 0.02m;

        // +0.01 each for additional specs (displacement, accommodations)
        if (request.Displacement.HasValue && request.Displacement > 0)
            score += 0.01m;
        if (request.Berths.HasValue && request.Berths > 0)
            score += 0.01m;
        if (request.Cabins.HasValue && request.Cabins > 0)
            score += 0.01m;

        // Cap at 0.75 for inline creations (full models can reach higher)
        return Math.Min(score, 0.75m);
    }
}

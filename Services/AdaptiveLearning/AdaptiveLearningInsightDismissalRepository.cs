using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning;

public sealed class AdaptiveLearningInsightDismissalRepository : IAdaptiveLearningInsightDismissalRepository
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AdaptiveLearningInsightDismissalRepository> _logger;

    public AdaptiveLearningInsightDismissalRepository(
        SailboatNexusContext context,
        ILogger<AdaptiveLearningInsightDismissalRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<AdaptiveLearningInsightDismissal> RecordAsync(
        string insightId,
        LearningInsightKind kind,
        LearningInsightAction action,
        string aspNetUserId,
        string? email,
        LearningInsightDismissalCategory category,
        string? notes,
        int? relatedRuleId,
        DateTime? expiresAt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(insightId))
            throw new ArgumentException("insightId is required", nameof(insightId));
        if (string.IsNullOrWhiteSpace(aspNetUserId))
            throw new ArgumentException("aspNetUserId is required", nameof(aspNetUserId));

        // Upsert. UNIQUE constraint on (UserId, InsightId, Action) means
        // a re-record just refreshes the existing row.
        var existing = await _context.AdaptiveLearningInsightDismissals
            .FirstOrDefaultAsync(
                d => d.DismissedByAspNetUserId == aspNetUserId
                  && d.InsightId == insightId
                  && d.Action == action,
                cancellationToken);

        if (existing is not null)
        {
            existing.Kind = kind;
            existing.DismissalCategory = category;
            existing.DismissedByEmail = email;
            existing.DismissedAt = DateTime.UtcNow;
            existing.Notes = notes;
            existing.RelatedRuleId = relatedRuleId ?? existing.RelatedRuleId;
            existing.ExpiresAt = expiresAt;
            await _context.SaveChangesAsync(cancellationToken);
            return existing;
        }

        var row = new AdaptiveLearningInsightDismissal
        {
            InsightId = insightId,
            Kind = kind,
            Action = action,
            DismissalCategory = category,
            DismissedByAspNetUserId = aspNetUserId,
            DismissedByEmail = email,
            DismissedAt = DateTime.UtcNow,
            Notes = notes,
            RelatedRuleId = relatedRuleId,
            ExpiresAt = expiresAt,
        };
        _context.AdaptiveLearningInsightDismissals.Add(row);
        await _context.SaveChangesAsync(cancellationToken);
        return row;
    }

    public async Task<HashSet<string>> GetDismissedIdsAsync(
        string aspNetUserId,
        LearningInsightKind kind,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        // A row suppresses its insight if:
        //   - Action != Dismissed (Accepted / CreatedRule are permanent), OR
        //   - Action == Dismissed AND (ExpiresAt is null OR ExpiresAt > now)
        var ids = await _context.AdaptiveLearningInsightDismissals
            .AsNoTracking()
            .Where(d => d.DismissedByAspNetUserId == aspNetUserId && d.Kind == kind)
            .Where(d => d.Action != LearningInsightAction.Dismissed
                        || d.ExpiresAt == null
                        || d.ExpiresAt > nowUtc)
            .Select(d => d.InsightId)
            .ToListAsync(cancellationToken);

        return new HashSet<string>(ids, StringComparer.Ordinal);
    }

    public async Task<int> CleanupExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        // ExecuteDeleteAsync emits a single DELETE; no entity tracking,
        // no per-row materialization. Cleanup runs daily so it stays fast.
        var deleted = await _context.AdaptiveLearningInsightDismissals
            .Where(d => d.ExpiresAt != null && d.ExpiresAt < nowUtc)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted > 0)
        {
            _logger.LogInformation(
                "AdaptiveLearning dismissal cleanup removed {Count} expired rows", deleted);
        }
        return deleted;
    }
}

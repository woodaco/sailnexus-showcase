using SailNexus.Models.Fixtures;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Data access for fixtures promoted from approved moderation.
/// Follows IDesign: services use this repo, never DbContext directly.
/// </summary>
public interface IPromotedFixtureRepository
{
    /// <summary>
    /// Insert a new promotion row in Pending status. The caller is expected to
    /// enqueue the FixturePromotionJob after this returns.
    /// </summary>
    Task<PromotedFixture> CreatePendingAsync(
        int boatListingId,
        int extractionCaptureId,
        int? extractionReviewId,
        string site,
        string fixtureName,
        string sourceUrl,
        int? promotedByUserId, CancellationToken cancellationToken = default);

    Task<PromotedFixture?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Return the single active (Pending or Captured) promotion for a listing,
    /// or null. Unique filtered index enforces at most one.
    /// </summary>
    Task<PromotedFixture?> GetActiveByListingIdAsync(int boatListingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Batched invalidation lookup for the ListingRemoved hook.
    /// Returns only active rows (Pending or Captured).
    /// </summary>
    Task<List<PromotedFixture>> GetActiveByListingIdsAsync(IEnumerable<int> boatListingIds, CancellationToken cancellationToken = default);

    Task MarkCapturedAsync(int id, long htmlSizeBytes, CancellationToken cancellationToken = default);

    Task MarkFailedAsync(int id, string error, CancellationToken cancellationToken = default);

    Task MarkInvalidatedAsync(int id, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Admin UI list endpoint.
    /// </summary>
    Task<(List<PromotedFixture> Items, int TotalCount)> GetPagedAsync(
        PromotedFixtureStatus? status,
        string? site,
        int page,
        int pageSize, CancellationToken cancellationToken = default);
}

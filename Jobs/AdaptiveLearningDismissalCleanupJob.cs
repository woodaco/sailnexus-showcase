using Hangfire;
using SailNexus.Services.AdaptiveLearning;

namespace SailNexus.Jobs;

/// <summary>
/// Deletes expired <c>AdaptiveLearningInsightDismissal</c> rows. Scheduled
/// daily at 03:00 UTC. Without this, the dismissals table grows forever.
/// </summary>
[Queue("learning")]
public sealed class AdaptiveLearningDismissalCleanupJob
{
    public const string JobId = "adaptive-learning-dismissal-cleanup";

    private readonly IAdaptiveLearningInsightDismissalRepository _repo;
    private readonly ILogger<AdaptiveLearningDismissalCleanupJob> _logger;

    public AdaptiveLearningDismissalCleanupJob(
        IAdaptiveLearningInsightDismissalRepository repo,
        ILogger<AdaptiveLearningDismissalCleanupJob> logger)
    {
        _repo = repo;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var removed = await _repo.CleanupExpiredAsync(DateTime.UtcNow, cancellationToken);
            if (removed > 0)
            {
                _logger.LogInformation(
                    "AdaptiveLearningDismissalCleanupJob removed {Count} expired rows", removed);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AdaptiveLearningDismissalCleanupJob failed");
        }
    }
}

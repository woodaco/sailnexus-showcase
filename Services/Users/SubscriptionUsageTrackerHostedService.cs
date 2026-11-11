using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;

namespace SailNexus.Services.Users;

/// <summary>
/// Periodically refreshes the usage-metrics cache for every active subscriber,
/// replacing the in-class <c>_usageTrackingTimer</c> that the SubscriptionManagementService
/// god-class started in its constructor. Identical interval/behavior:
/// every <c>Subscription:UsageTrackingIntervalMinutes</c> (default 5) it walks
/// every active subscription, counts UserFavorites / AlertSubscriptions /
/// SavedSearches in a fresh DI scope, and writes the result to the singleton
/// <see cref="ISubscriptionUsageTracker"/>.
///
/// Disabled when Stripe is not configured (the old class refused to construct
/// the Timer at all in that case).
/// </summary>
public sealed class SubscriptionUsageTrackerHostedService : BackgroundService
{
    private readonly ILogger<SubscriptionUsageTrackerHostedService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISubscriptionUsageTracker _tracker;
    private readonly TimeSpan _interval;
    private readonly bool _enabled;

    public SubscriptionUsageTrackerHostedService(
        ILogger<SubscriptionUsageTrackerHostedService> logger,
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory,
        ISubscriptionUsageTracker tracker)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _tracker = tracker;
        _interval = TimeSpan.FromMinutes(
            configuration.GetValue<int>("Subscription:UsageTrackingIntervalMinutes", 5));

        // Mirror the god-class gate: only run when Stripe is configured.
        var stripeSecret = configuration["Stripe:SecretKey"]
            ?? configuration["Stripe:TestSecretKey"]
            ?? configuration["Stripe:LiveSecretKey"];
        var webhookSecret = configuration["Stripe:WebhookSecret"];
        var publishableKey = configuration["Stripe:PublishableKey"];
        _enabled = !string.IsNullOrEmpty(stripeSecret)
            && !string.IsNullOrEmpty(webhookSecret)
            && !string.IsNullOrEmpty(publishableKey);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled)
        {
            _logger.LogInformation(
                "Subscription usage tracker disabled (Stripe not configured)");
            return;
        }

        // First tick fires one interval after start, matching the original
        // `new Timer(callback, null, interval, interval)` semantics.
        try
        {
            await Task.Delay(_interval, stoppingToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in usage tracking background task");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var activeSubscriptions = await context.UserSubscriptions
            .ActiveSubscriptions()
            .Select(s => new { s.UserId, s.AspNetUserId })
            .Distinct()
            .ToListAsync(ct);

        foreach (var subscription in activeSubscriptions)
        {
            try
            {
                var user = await context.Users
                    .FirstOrDefaultAsync(u => u.AspNetUserId == subscription.AspNetUserId, ct);
                if (user == null) continue;

                var metrics = new UserUsageMetrics
                {
                    UserId = subscription.AspNetUserId,
                    FavoritesUsed = await context.UserFavorites
                        .CountAsync(uf => uf.UserId == user.Id, ct),
                    AlertsUsed = await context.AlertSubscriptions
                        .CountAsync(s => s.UserId == user.Id && s.IsActive, ct),
                    SavedSearchesUsed = await context.SavedSearches
                        .CountAsync(ss => ss.UserId == user.Id, ct),
                    LastUpdated = DateTime.UtcNow
                };

                _tracker.Set(subscription.AspNetUserId, metrics);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error updating usage metrics for user {UserId}", subscription.UserId);
            }
        }
    }
}

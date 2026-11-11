using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Health;

/// <summary>
/// Aggregated subsystem health check for the clustering + adaptive-learning
/// subsystems. Reports three independent sub-probes:
/// <list type="bullet">
///   <item><c>clustering</c> — Healthy when an active clustering
///   <see cref="SemanticAnalysisResult"/> exists; Degraded otherwise (no
///   recluster has run yet — admin UI will show empty cards).</item>
///   <item><c>adaptive_learning_rules</c> — Healthy when at least one
///   <see cref="AdaptiveLearningRule"/> row exists.</item>
///   <item><c>adaptive_learning_apps_30d</c> — Healthy when at least one
///   <see cref="AdaptiveLearningRuleApplication"/> happened in the last
///   30 days; Degraded otherwise (pipeline is silent).</item>
/// </list>
/// Overall status is the worst of the sub-probes.
/// </summary>
public sealed class SubsystemHealthCheck : IHealthCheck
{
    private static readonly TimeSpan ApplicationFreshnessWindow = TimeSpan.FromDays(30);

    private readonly SailboatNexusContext _db;
    private readonly ILogger<SubsystemHealthCheck> _logger;

    public SubsystemHealthCheck(
        SailboatNexusContext db,
        ILogger<SubsystemHealthCheck> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object>();
        var status = HealthStatus.Healthy;
        var reasons = new List<string>();

        try
        {
            var activeAnalysisId = await _db.SemanticAnalysisResults
                .AsNoTracking()
                .Where(r => r.IsActiveAnalysis && r.AnalysisType == SemanticAnalysisType.Clustering)
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync(cancellationToken);
            data["clustering_active_analysis_id"] = activeAnalysisId.HasValue
                ? activeAnalysisId.Value.ToString()
                : "none";
            if (activeAnalysisId is null)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add("no active clustering analysis");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "subsystem health: clustering probe failed");
            status = Worse(status, HealthStatus.Unhealthy);
            reasons.Add($"clustering probe error: {ex.Message}");
            data["clustering_error"] = ex.Message;
        }

        try
        {
            var ruleCount = await _db.AdaptiveLearningRules
                .AsNoTracking()
                .CountAsync(cancellationToken);
            data["adaptive_learning_rule_count"] = ruleCount;
            if (ruleCount == 0)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add("no adaptive learning rules");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "subsystem health: rule-count probe failed");
            status = Worse(status, HealthStatus.Unhealthy);
            reasons.Add($"rule-count probe error: {ex.Message}");
            data["adaptive_learning_rule_count_error"] = ex.Message;
        }

        try
        {
            var since = DateTime.UtcNow - ApplicationFreshnessWindow;
            var recentApps = await _db.Set<AdaptiveLearningRuleApplication>()
                .AsNoTracking()
                .Where(a => a.AppliedAt >= since)
                .CountAsync(cancellationToken);
            data["adaptive_learning_apps_30d"] = recentApps;
            if (recentApps == 0)
            {
                status = Worse(status, HealthStatus.Degraded);
                reasons.Add("no rule applications in last 30d");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "subsystem health: apps-30d probe failed");
            status = Worse(status, HealthStatus.Unhealthy);
            reasons.Add($"apps-30d probe error: {ex.Message}");
            data["adaptive_learning_apps_30d_error"] = ex.Message;
        }

        var description = reasons.Count == 0
            ? "clustering + adaptive learning subsystems populated"
            : string.Join("; ", reasons);
        return new HealthCheckResult(status, description, data: data);
    }

    private static HealthStatus Worse(HealthStatus a, HealthStatus b)
        => (HealthStatus)Math.Max((int)a, (int)b);
}

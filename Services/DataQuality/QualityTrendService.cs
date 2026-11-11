using SailNexus.Constants;

namespace SailNexus.Services.DataQuality;

public class QualityTrendService : IQualityTrendService
{
    // Severity labels for default alert rules.
    private const string SeverityCritical = "Critical";
    private const string SeverityHigh = "High";
    private const string SeverityMedium = "Medium";

    // Minimum sample size required to compute trend for a metric.
    private const int MinTrendSampleSize = 2;

    // Trend direction labels
    private const string TrendImproving = "Improving";
    private const string TrendDeclining = "Declining";
    private const string TrendStable = "Stable";

    // Threshold above which a trend percentage change is surfaced as an insight.
    private const double TrendInsightPercentThreshold = 10;

    private readonly ILogger<QualityTrendService> _logger;
    private readonly IConfiguration _configuration;

    public QualityTrendService(ILogger<QualityTrendService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    public Task<QualityTrendAnalysis> AnalyzeQualityTrends(
        List<QualityMetricsSnapshot> snapshots,
        int trendPeriodDays = 30)
    {
        try
        {
            if (snapshots.Count == 0)
            {
                throw new ArgumentException("No snapshots provided for trend analysis");
            }

            var analysis = new QualityTrendAnalysis
            {
                AnalysisPeriodStart = snapshots.Min(s => s.Timestamp),
                AnalysisPeriodEnd = snapshots.Max(s => s.Timestamp),
                SnapshotsAnalyzed = snapshots.Count,
                MetricTrends = new Dictionary<string, TrendData>()
            };

            var allMetrics = snapshots.SelectMany(s => s.Metrics.Keys).Distinct().ToList();

            foreach (var metricName in allMetrics)
            {
                var metricValues = snapshots
                    .Where(s => s.Metrics.ContainsKey(metricName))
                    .OrderBy(s => s.Timestamp)
                    .Select(s => new DataPoint
                    {
                        Timestamp = s.Timestamp,
                        Value = s.Metrics[metricName]
                    })
                    .ToList();

                if (metricValues.Count >= MinTrendSampleSize)
                {
                    var trendData = CalculateTrendData(metricValues);
                    analysis.MetricTrends[metricName] = trendData;
                }
            }

            // Generate insights
            analysis.Insights = GenerateTrendInsights(analysis.MetricTrends);
            analysis.Recommendations = GenerateTrendRecommendations(analysis.MetricTrends);

            return Task.FromResult(analysis);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing quality trends");
            throw;
        }
    }

    public Task<QualityAlertConfiguration> GetAlertConfiguration()
    {
        try
        {
            var config = new QualityAlertConfiguration
            {
                Enabled = _configuration.GetValue<bool>("QualityAlerts:Enabled", true),
                AlertRules = new List<QualityAlertRule>(),
                NotificationSettings = new QualityAlertNotificationSettings
                {
                    EmailEnabled = _configuration.GetValue<bool>("QualityAlerts:Email:Enabled", true),
                    EmailRecipients = _configuration.GetSection(ConfigurationKeys.QualityAlertsEmailRecipients)
                        .Get<List<string>>() ?? new List<string>(),
                    SlackEnabled = _configuration.GetValue<bool>("QualityAlerts:Slack:Enabled", false),
                    SlackWebhookUrl = _configuration.GetValue<string>("QualityAlerts:Slack:WebhookUrl") ?? ""
                }
            };

            config.AlertRules = GetDefaultAlertRules();

            return Task.FromResult(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving alert configuration");
            throw;
        }
    }

    // Private helpers

    private TrendData CalculateTrendData(List<DataPoint> values)
    {
        var trendData = new TrendData
        {
            DataPoints = values,
            StartValue = values.First().Value,
            EndValue = values.Last().Value,
            MinValue = values.Min(v => v.Value),
            MaxValue = values.Max(v => v.Value),
            AverageValue = values.Average(v => v.Value)
        };

        trendData.Change = trendData.EndValue - trendData.StartValue;
        trendData.PercentageChange = trendData.StartValue != 0
            ? (trendData.Change / trendData.StartValue) * 100
            : 0;

        trendData.Direction = trendData.Change switch
        {
            > 0 => TrendImproving,
            < 0 => TrendDeclining,
            _ => TrendStable
        };

        return trendData;
    }

    private List<string> GenerateTrendInsights(Dictionary<string, TrendData> trends)
    {
        var insights = new List<string>();

        foreach (var trend in trends)
        {
            var data = trend.Value;
            if (Math.Abs(data.PercentageChange) > TrendInsightPercentThreshold)
            {
                insights.Add($"{trend.Key} has {data.Direction.ToLower()} by {Math.Abs(data.PercentageChange):F1}% over the analysis period");
            }
        }

        return insights;
    }

    private List<string> GenerateTrendRecommendations(Dictionary<string, TrendData> trends)
    {
        var recommendations = new List<string>();

        foreach (var trend in trends.Where(t => t.Value.Direction == TrendDeclining))
        {
            recommendations.Add($"Address declining {trend.Key} - implement improvement initiatives");
        }

        foreach (var trend in trends.Where(t => t.Value.Direction == TrendImproving))
        {
            recommendations.Add($"Continue successful practices for {trend.Key} improvement");
        }

        return recommendations;
    }

    private List<QualityAlertRule> GetDefaultAlertRules()
    {
        return new List<QualityAlertRule>
        {
            new()
            {
                Name = "Critical Quality Drop",
                MetricName = "OverallQuality",
                Condition = "LessThan",
                ThresholdValue = 60.0,
                Severity = SeverityCritical,
                Enabled = true,
                Description = "Alert when overall quality drops below 60%"
            },
            new()
            {
                Name = "High Error Rate",
                MetricName = "ValidationErrorLimit",
                Condition = "GreaterThan",
                ThresholdValue = 5.0,
                Severity = SeverityHigh,
                Enabled = true,
                Description = "Alert when validation errors exceed 5 per listing"
            },
            new()
            {
                Name = "Low Completeness",
                MetricName = "Completeness",
                Condition = "LessThan",
                ThresholdValue = 70.0,
                Severity = SeverityMedium,
                Enabled = true,
                Description = "Alert when data completeness drops below 70%"
            }
        };
    }
}

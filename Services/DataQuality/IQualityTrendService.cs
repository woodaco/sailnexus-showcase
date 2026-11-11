namespace SailNexus.Services.DataQuality;

/// <summary>
/// Trend-analysis + alert-configuration capability for data-quality metrics.
/// Computes time-series trends across historical metric snapshots and exposes
/// the active alert-rule configuration.
/// </summary>
public interface IQualityTrendService
{
    /// <summary>
    /// Analyze quality trends over time
    /// </summary>
    /// <param name="snapshots">Historical quality snapshots</param>
    /// <param name="trendPeriodDays">Analysis period in days</param>
    /// <returns>Quality trend analysis</returns>
    Task<QualityTrendAnalysis> AnalyzeQualityTrends(List<QualityMetricsSnapshot> snapshots, int trendPeriodDays = 30);

    Task<QualityAlertConfiguration> GetAlertConfiguration();
}

// Supporting DTOs for trends + alert configuration.

public class QualityTrendAnalysis
{
    public DateTime AnalysisPeriodStart { get; set; }
    public DateTime AnalysisPeriodEnd { get; set; }
    public int SnapshotsAnalyzed { get; set; }
    public Dictionary<string, TrendData> MetricTrends { get; set; } = new();
    public List<string> Insights { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class TrendData
{
    public List<DataPoint> DataPoints { get; set; } = new();
    public double StartValue { get; set; }
    public double EndValue { get; set; }
    public double Change { get; set; }
    public double PercentageChange { get; set; }
    public string Direction { get; set; } = "";
    public double MinValue { get; set; }
    public double MaxValue { get; set; }
    public double AverageValue { get; set; }
}

public class DataPoint
{
    public DateTime Timestamp { get; set; }
    public double Value { get; set; }
}

public class QualityAlertConfiguration
{
    public bool Enabled { get; set; }
    public List<QualityAlertRule> AlertRules { get; set; } = new();
    public QualityAlertNotificationSettings NotificationSettings { get; set; } = new();
}

public class QualityAlertRule
{
    public string Name { get; set; } = "";
    public string MetricName { get; set; } = "";
    public string Condition { get; set; } = "";
    public double ThresholdValue { get; set; }
    public string Severity { get; set; } = "";
    public bool Enabled { get; set; }
    public string Description { get; set; } = "";
}

/// <summary>
/// Lightweight email/Slack notification settings for quality-alert rules.
/// Distinct from per-user channel preferences
/// (<see cref="SailNexus.Models.Notifications.NotificationPreferences"/>).
/// </summary>
public class QualityAlertNotificationSettings
{
    public bool EmailEnabled { get; set; }
    public List<string> EmailRecipients { get; set; } = new();
    public bool SlackEnabled { get; set; }
    public string SlackWebhookUrl { get; set; } = "";
}

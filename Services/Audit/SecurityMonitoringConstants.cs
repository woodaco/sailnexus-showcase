namespace SailNexus.Services.Audit;

/// <summary>
/// Shared constants for the SecurityMonitoring family of services.
/// Extracted from the old SecurityMonitoringService god-class so the
/// new narrow services (Event logger, Alert dispatcher, Threat detector,
/// Geography, IP blocking) all share the same tuning knobs.
/// </summary>
internal static class SecurityMonitoringConstants
{
    // Constants for geographical anomaly detection
    public const double EarthRadiusKm = 6371.0;
    public const double MaxReasonableTravelSpeedKmh = 1200.0; // Typical commercial aircraft speed
    public const int DefaultLoginHistoryDays = 30;

    // Security recommendation thresholds
    public const int CriticalEventThreshold = 10;
    public const int FailedLoginThreshold = 100;
    public const int SuspiciousIpThreshold = 5;
    public const int PerIpEventThreshold = 10;
    public const int AttackerIpClusterThreshold = 5;

    // Time windows for auto-block / frequency-trigger heuristics
    public static readonly TimeSpan FailedAttemptsWindow = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan EventBurstWindow = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan RecentEventLookback = TimeSpan.FromHours(1);
    public static readonly TimeSpan MetricsCacheTtl = TimeSpan.FromHours(24);
    public static readonly TimeSpan AlertLookbackWindow = TimeSpan.FromHours(24);
    public static readonly TimeSpan ReputationLookbackWindow = TimeSpan.FromHours(24);
    public static readonly TimeSpan FailedLoginBaselineWindow = TimeSpan.FromDays(7);

    // Anomaly / scoring thresholds
    public const double LoginSpikeMultiplier = 3.0;
    public const double DefaultFailedLoginBaseline = 1.0;
    public const double PathScanIpRatioThreshold = 0.1;
    public const int TopAttackerIpsDashboardLimit = 10;
    public const int TopAttackerIpsReportLimit = 20;
    public const int RecentEventsPerIpLimit = 10;
    public const int TopFailedUsernamesLimit = 10;
    public const int TopGeoIpsLimit = 50;
    public const int TopGeoIpsDisplayLimit = 10;
    public const int HoursPerDay = 24;

    // IP reputation scoring
    public const int FailedLoginsLowThreshold = 5;
    public const int FailedLoginsHighThreshold = 10;
    public const int FailedLoginsRiskBump = 30;
    public const int SuspiciousActivityRiskBump = 20;
    public const int ScanningPathThreshold = 20;
    public const int ScanningRiskBump = 20;
    public const int BadReputationRiskCutoff = 50;

    // Anomaly score (dashboard)
    public const int CriticalEventWeight = 10;
    public const int HighEventWeight = 5;
    public const double MaxAnomalyScore = 100.0;

    // Geo anomaly scoring
    public const int NoHistoryAnomalyScore = 50;
    public const int FlagAnomalyThreshold = 50;
    public const int HighSeverityAnomalyThreshold = 80;
    public const int ImpossibleTravelAnomalyScore = 90;
    public const double ImpossibleTravelMinTimeHours = 0.001;
    public const double ImpossibleTravelMinDistanceKm = 10.0;
    public const int NewCountryScore = 30;
    public const int RareCountryScore = 20;
    public const int UncommonCountryScore = 10;
    public const double RareCountryRatio = 0.1;
    public const double UncommonCountryRatio = 0.25;
    public const double DistanceBucket10000Km = 10000.0;
    public const double DistanceBucket5000Km = 5000.0;
    public const double DistanceBucket1000Km = 1000.0;
    public const double DistanceBucket500Km = 500.0;
    public const double DistanceBucket100Km = 100.0;
    public const int Distance10000KmScore = 40;
    public const int Distance5000KmScore = 30;
    public const int Distance1000KmScore = 20;
    public const int Distance500KmScore = 10;
    public const int Distance100KmScore = 5;
    public const int NoCoordinateHistoryScore = 20;
    public const int ProxyScore = 15;
    public const int HostingScore = 10;
    public const int DifferentTimezoneScore = 15;

    // Compliance heuristics
    public const int PciFailedLoginThreshold = 100;
    public const int PciCriticalEventThreshold = 5;
    public const int GdprDataAccessThreshold = 50;
    public const int CredentialStuffingThreshold = 50;
    public const int DirectoryScanPathThreshold = 20;
}

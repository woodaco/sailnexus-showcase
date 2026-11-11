using SailNexus.Models.Security;
using SailNexus.Services.Location;

namespace SailNexus.Services.Audit;

/// <summary>
/// Geographical anomaly detection surface — login location recording,
/// history lookup, geo-anomaly scoring and the cross-event geographical
/// anomaly scan used by <see cref="ISecurityThreatDetector"/>. Extracted
/// from the old <c>SecurityMonitoringService.Geography</c> partial-class
/// fragment in T-0688.
/// </summary>
public interface ISecurityGeographyService
{
    /// <summary>
    /// Record a login location for the given user/IP, score it against
    /// the user's history and emit a <c>geo_anomaly_detected</c> event
    /// if the score crosses the configured flag threshold.
    /// </summary>
    Task<LoginLocation> RecordLoginLocationAsync(string userId, string ipAddress, string? userAgent, bool isSuccessful);

    /// <summary>
    /// Return the user's persisted login-location history for the given
    /// number of days (default 30).
    /// </summary>
    Task<List<LoginLocation>> GetUserLoginHistoryAsync(string userId, int days = 30);

    /// <summary>
    /// Score a candidate login location against the user's historical
    /// locations (0-100). Used standalone by callers that have already
    /// resolved the IP geolocation.
    /// </summary>
    Task<int> ScoreGeoAnomalyAsync(IpGeolocationResult currentLocation, List<LoginLocation> historicalLocations);

    /// <summary>
    /// Scan a slice of recent events for geographical anomalies
    /// (impossible travel, unusual country, VPN/proxy/hosting) and
    /// append findings to the supplied anomaly list.
    /// </summary>
    Task DetectGeographicalAnomaliesAsync(List<SecurityEvent> events, List<SecurityAnomaly> anomalies, DateTime now);
}

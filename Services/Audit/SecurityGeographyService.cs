using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Security;
using SailNexus.Services.Location;

namespace SailNexus.Services.Audit;

/// <summary>
/// Concrete implementation of <see cref="ISecurityGeographyService"/>.
/// Hosts the geographical anomaly detection, login-location recording
/// and geo-anomaly scoring logic extracted from the old
/// <c>SecurityMonitoringService.Geography</c> partial-class fragment.
/// </summary>
public sealed class SecurityGeographyService : ISecurityGeographyService
{
    private readonly ILogger<SecurityGeographyService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IIpGeolocationService _ipGeolocationService;

    public SecurityGeographyService(
        ILogger<SecurityGeographyService> logger,
        IServiceProvider serviceProvider,
        IIpGeolocationService ipGeolocationService)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _ipGeolocationService = ipGeolocationService;
    }

    // Lazily resolved to break the EventLogger → AlertService → IpBlockingService →
    // EventLogger cycle that RecordLoginLocationAsync would otherwise rejoin
    // when it emits a geo_anomaly_detected event.
    private ISecurityEventLogger GetEventLogger() =>
        _serviceProvider.GetRequiredService<ISecurityEventLogger>();

    public async Task DetectGeographicalAnomaliesAsync(List<SecurityEvent> events, List<SecurityAnomaly> anomalies, DateTime now)
    {
        try
        {
            var loginEvents = events
                .Where(e => (e.EventType == "successful_login" || e.EventType == "failed_login") &&
                           !string.IsNullOrEmpty(e.UserId) &&
                           !string.IsNullOrEmpty(e.IpAddress))
                .GroupBy(e => e.UserId!)
                .ToList();

            foreach (var userGroup in loginEvents)
            {
                var userId = userGroup.Key;
                var userLogins = userGroup.OrderBy(e => e.Timestamp).ToList();

                if (userLogins.Count < 2)
                    continue;

                // Get geolocation for each IP
                var geolocatedLogins = new List<(SecurityEvent Event, IpGeolocationResult Location)>();

                foreach (var login in userLogins)
                {
                    var location = await _ipGeolocationService.GetLocationAsync(login.IpAddress!);
                    if (location != null && location.Latitude != 0 && location.Longitude != 0)
                    {
                        geolocatedLogins.Add((login, location));
                    }
                }

                if (geolocatedLogins.Count < 2)
                    continue;

                for (int i = 1; i < geolocatedLogins.Count; i++)
                {
                    var previous = geolocatedLogins[i - 1];
                    var current = geolocatedLogins[i];

                    var isImpossible = IsImpossibleTravel(
                        previous.Location.Latitude, previous.Location.Longitude, previous.Event.Timestamp,
                        current.Location.Latitude, current.Location.Longitude, current.Event.Timestamp);

                    if (isImpossible)
                    {
                        var distanceKm = CalculateDistanceKm(
                            previous.Location.Latitude, previous.Location.Longitude,
                            current.Location.Latitude, current.Location.Longitude);

                        var timeDiffHours = (current.Event.Timestamp - previous.Event.Timestamp).TotalHours;
                        var requiredSpeedKmh = distanceKm / Math.Max(0.001, timeDiffHours);

                        anomalies.Add(new SecurityAnomaly
                        {
                            Type = "impossible_travel",
                            Description = $"Impossible travel detected for user {userId}: " +
                                         $"{previous.Location.GetFormattedLocation()} to {current.Location.GetFormattedLocation()} " +
                                         $"({distanceKm:F0} km in {timeDiffHours:F2} hours, would require {requiredSpeedKmh:F0} km/h)",
                            Severity = SecurityEventSeverity.Critical,
                            DetectedAt = now,
                            AffectedIps = new List<string> { previous.Event.IpAddress!, current.Event.IpAddress! }
                        });

                        _logger.LogWarning(
                            "Impossible travel detected for user {UserId}: {FromLocation} to {ToLocation} ({Distance:F0} km in {Hours:F2} hours)",
                            userId,
                            previous.Location.GetFormattedLocation(),
                            current.Location.GetFormattedLocation(),
                            distanceKm,
                            timeDiffHours);
                    }
                }

                // Check for unusual country logins (get user's historical countries)
                var historicalLocations = await GetUserLoginHistoryAsync(userId, SecurityMonitoringConstants.DefaultLoginHistoryDays);
                var historicalCountries = historicalLocations
                    .Where(l => !string.IsNullOrEmpty(l.CountryCode))
                    .Select(l => l.CountryCode!)
                    .Distinct()
                    .ToHashSet();

                foreach (var (login, location) in geolocatedLogins)
                {
                    if (!string.IsNullOrEmpty(location.CountryCode) &&
                        historicalCountries.Count > 0 &&
                        !historicalCountries.Contains(location.CountryCode))
                    {
                        var anomalyScore = await ScoreGeoAnomalyAsync(location, historicalLocations);

                        if (anomalyScore >= SecurityMonitoringConstants.FlagAnomalyThreshold) // Only flag significant anomalies
                        {
                            anomalies.Add(new SecurityAnomaly
                            {
                                Type = "unusual_country",
                                Description = $"Login from unusual country for user {userId}: " +
                                             $"{location.GetFormattedLocation()} (country {location.CountryCode} not in user's history, anomaly score: {anomalyScore})",
                                Severity = anomalyScore >= SecurityMonitoringConstants.HighSeverityAnomalyThreshold ? SecurityEventSeverity.High : SecurityEventSeverity.Medium,
                                DetectedAt = now,
                                AffectedIps = new List<string> { login.IpAddress! }
                            });

                            _logger.LogWarning(
                                "Unusual country login for user {UserId}: {Location} (anomaly score: {Score})",
                                userId,
                                location.GetFormattedLocation(),
                                anomalyScore);
                        }
                    }

                    // Check for VPN/proxy usage
                    if (location.IsProxy || location.IsHosting)
                    {
                        anomalies.Add(new SecurityAnomaly
                        {
                            Type = "vpn_proxy_detected",
                            Description = $"VPN/proxy/hosting IP detected for user {userId}: " +
                                         $"{login.IpAddress} from {location.GetFormattedLocation()} (ISP: {location.Isp})",
                            Severity = SecurityEventSeverity.Medium,
                            DetectedAt = now,
                            AffectedIps = new List<string> { login.IpAddress! }
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting geographical anomalies");
        }
    }

    public static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);

        var lat1Rad = ToRadians(lat1);
        var lat2Rad = ToRadians(lat2);

        // Haversine formula
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1Rad) * Math.Cos(lat2Rad) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return SecurityMonitoringConstants.EarthRadiusKm * c;
    }

    public static bool IsImpossibleTravel(
        double lat1, double lon1, DateTime time1,
        double lat2, double lon2, DateTime time2)
    {
        var distanceKm = CalculateDistanceKm(lat1, lon1, lat2, lon2);

        var timeDiffHours = Math.Abs((time2 - time1).TotalHours);

        // Avoid division by zero - if times are very close, any significant distance is suspicious
        if (timeDiffHours < SecurityMonitoringConstants.ImpossibleTravelMinTimeHours) // Less than ~3.6 seconds
        {
            return distanceKm > SecurityMonitoringConstants.ImpossibleTravelMinDistanceKm; // More than 10km in < 4 seconds is impossible
        }

        var requiredSpeedKmh = distanceKm / timeDiffHours;

        // Consider travel impossible if it would require faster than commercial aircraft speed
        // We add a buffer for airport travel time, etc.
        return requiredSpeedKmh > SecurityMonitoringConstants.MaxReasonableTravelSpeedKmh;
    }

    public async Task<List<LoginLocation>> GetUserLoginHistoryAsync(string userId, int days = 30)
    {
        if (string.IsNullOrEmpty(userId))
            return new List<LoginLocation>();

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var cutoffDate = DateTime.UtcNow.AddDays(-days);

            var loginHistory = await context.LoginLocations
                .Where(l => l.UserId == userId &&
                           l.LoginTime >= cutoffDate &&
                           l.IsSuccessful)
                .OrderByDescending(l => l.LoginTime)
                .ToListAsync();

            return loginHistory;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving login history for user {UserId}", userId);
            return new List<LoginLocation>();
        }
    }

    public async Task<int> ScoreGeoAnomalyAsync(
        IpGeolocationResult currentLocation,
        List<LoginLocation> historicalLocations)
    {
        await Task.Yield(); // Make method async

        if (historicalLocations.Count == 0)
        {
            return SecurityMonitoringConstants.NoHistoryAnomalyScore; // No history, moderate risk
        }

        var score = 0;

        // Factor 1: Country match (0-30 points)
        var historicalCountries = historicalLocations
            .Where(l => !string.IsNullOrEmpty(l.CountryCode))
            .Select(l => l.CountryCode!)
            .ToList();

        if (!string.IsNullOrEmpty(currentLocation.CountryCode))
        {
            var countryMatchCount = historicalCountries.Count(c => c == currentLocation.CountryCode);
            var countryMatchRatio = (double)countryMatchCount / historicalLocations.Count;

            if (countryMatchRatio == 0)
            {
                score += SecurityMonitoringConstants.NewCountryScore; // New country, never seen before
            }
            else if (countryMatchRatio < SecurityMonitoringConstants.RareCountryRatio)
            {
                score += SecurityMonitoringConstants.RareCountryScore; // Rare country
            }
            else if (countryMatchRatio < SecurityMonitoringConstants.UncommonCountryRatio)
            {
                score += SecurityMonitoringConstants.UncommonCountryScore; // Uncommon country
            }
        }

        // Factor 2: Distance from usual locations (0-40 points)
        if (currentLocation.Latitude != 0 && currentLocation.Longitude != 0)
        {
            var locationsWithCoords = historicalLocations
                .Where(l => l.Latitude.HasValue && l.Longitude.HasValue)
                .ToList();

            if (locationsWithCoords.Count > 0)
            {
                var distances = locationsWithCoords
                    .Select(l => CalculateDistanceKm(
                        currentLocation.Latitude, currentLocation.Longitude,
                        (double)l.Latitude!.Value, (double)l.Longitude!.Value))
                    .ToList();

                var minDistance = distances.Min();
                var avgDistance = distances.Average();

                // Score based on minimum distance from any historical location
                if (minDistance > SecurityMonitoringConstants.DistanceBucket10000Km)
                    score += SecurityMonitoringConstants.Distance10000KmScore;
                else if (minDistance > SecurityMonitoringConstants.DistanceBucket5000Km)
                    score += SecurityMonitoringConstants.Distance5000KmScore;
                else if (minDistance > SecurityMonitoringConstants.DistanceBucket1000Km)
                    score += SecurityMonitoringConstants.Distance1000KmScore;
                else if (minDistance > SecurityMonitoringConstants.DistanceBucket500Km)
                    score += SecurityMonitoringConstants.Distance500KmScore;
                else if (minDistance > SecurityMonitoringConstants.DistanceBucket100Km)
                    score += SecurityMonitoringConstants.Distance100KmScore;
            }
            else
            {
                score += SecurityMonitoringConstants.NoCoordinateHistoryScore; // No coordinate history to compare
            }
        }

        // Factor 3: VPN/Proxy/Hosting (0-15 points)
        if (currentLocation.IsProxy)
            score += SecurityMonitoringConstants.ProxyScore;
        else if (currentLocation.IsHosting)
            score += SecurityMonitoringConstants.HostingScore;

        // Factor 4: Timezone consistency (0-15 points)
        if (!string.IsNullOrEmpty(currentLocation.Timezone))
        {
            var historicalTimezones = historicalLocations
                .Where(l => !string.IsNullOrEmpty(l.Timezone))
                .Select(l => l.Timezone!)
                .Distinct()
                .ToHashSet();

            if (historicalTimezones.Count > 0 && !historicalTimezones.Contains(currentLocation.Timezone))
            {
                score += SecurityMonitoringConstants.DifferentTimezoneScore;
            }
        }

        return Math.Min((int)SecurityMonitoringConstants.MaxAnomalyScore, score);
    }

    public async Task<LoginLocation> RecordLoginLocationAsync(
        string userId,
        string ipAddress,
        string? userAgent,
        bool isSuccessful)
    {
        var location = await _ipGeolocationService.GetLocationAsync(ipAddress);
        var historicalLocations = await GetUserLoginHistoryAsync(userId, SecurityMonitoringConstants.DefaultLoginHistoryDays);

        var anomalyScore = 0;
        string? anomalyReason = null;

        if (location != null && historicalLocations.Count > 0)
        {
            anomalyScore = await ScoreGeoAnomalyAsync(location, historicalLocations);

            var lastLogin = historicalLocations.FirstOrDefault();
            if (lastLogin != null &&
                lastLogin.Latitude.HasValue && lastLogin.Longitude.HasValue &&
                location.Latitude != 0 && location.Longitude != 0)
            {
                var isImpossible = IsImpossibleTravel(
                    (double)lastLogin.Latitude.Value, (double)lastLogin.Longitude.Value, lastLogin.LoginTime,
                    location.Latitude, location.Longitude, DateTime.UtcNow);

                if (isImpossible)
                {
                    var distance = CalculateDistanceKm(
                        (double)lastLogin.Latitude.Value, (double)lastLogin.Longitude.Value,
                        location.Latitude, location.Longitude);

                    anomalyScore = Math.Max(anomalyScore, SecurityMonitoringConstants.ImpossibleTravelAnomalyScore);
                    anomalyReason = $"Impossible travel detected: {distance:F0} km since last login {(DateTime.UtcNow - lastLogin.LoginTime).TotalMinutes:F0} minutes ago";
                }
            }

            if (anomalyScore >= SecurityMonitoringConstants.FlagAnomalyThreshold && string.IsNullOrEmpty(anomalyReason))
            {
                anomalyReason = $"High anomaly score based on location analysis";
            }
        }

        var loginLocation = new LoginLocation
        {
            UserId = userId,
            IpAddress = ipAddress,
            Latitude = location != null ? (decimal?)location.Latitude : null,
            Longitude = location != null ? (decimal?)location.Longitude : null,
            City = location?.City,
            Region = location?.Region,
            RegionCode = location?.RegionCode,
            Country = location?.Country,
            CountryCode = location?.CountryCode,
            Timezone = location?.Timezone,
            Isp = location?.Isp,
            IsVpnOrProxy = location?.IsProxy ?? false,
            IsHosting = location?.IsHosting ?? false,
            IsMobile = location?.IsMobile ?? false,
            UserAgent = userAgent,
            IsSuccessful = isSuccessful,
            IsFlaggedAsAnomaly = anomalyScore >= SecurityMonitoringConstants.FlagAnomalyThreshold,
            AnomalyScore = anomalyScore,
            AnomalyReason = anomalyReason,
            LoginTime = DateTime.UtcNow
        };

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            context.LoginLocations.Add(loginLocation);
            await context.SaveChangesAsync();

            _logger.LogInformation(
                "Recorded login location for user {UserId}: {Location} (anomaly score: {Score})",
                userId,
                location?.GetFormattedLocation() ?? "Unknown",
                anomalyScore);

            // If flagged as anomaly, log security event
            if (loginLocation.IsFlaggedAsAnomaly)
            {
                await GetEventLogger().LogSecurityEventAsync(new SecurityEvent
                {
                    EventType = "geo_anomaly_detected",
                    Severity = anomalyScore >= SecurityMonitoringConstants.HighSeverityAnomalyThreshold ? SecurityEventSeverity.High : SecurityEventSeverity.Medium,
                    Description = anomalyReason ?? $"Geographical anomaly detected (score: {anomalyScore})",
                    UserId = userId,
                    IpAddress = ipAddress,
                    AdditionalData = new Dictionary<string, object>
                    {
                        ["anomaly_score"] = anomalyScore,
                        ["location"] = location?.GetFormattedLocation() ?? "Unknown",
                        ["country_code"] = location?.CountryCode ?? "Unknown",
                        ["is_vpn_proxy"] = loginLocation.IsVpnOrProxy
                    }
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording login location for user {UserId}", userId);
        }

        return loginLocation;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }
}

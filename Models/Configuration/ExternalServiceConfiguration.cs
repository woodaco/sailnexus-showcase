using SailNexus.Constants;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for external service URLs and rate limiting.
/// All external service endpoints should be defined here, not hardcoded.
/// </summary>
public class ExternalServiceConfiguration
{
    public int Id { get; set; }

    #region Geocoding Service

    /// <summary>
    /// Base URL for Nominatim geocoding service.
    /// Default: https://nominatim.openstreetmap.org/
    /// </summary>
    public string NominatimBaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";

    /// <summary>
    /// Minimum interval between Nominatim requests in milliseconds.
    /// Default: 1100ms (respects 1 req/sec limit).
    /// </summary>
    public int NominatimRequestIntervalMs { get; set; } = 1100;

    #endregion

    #region IP Geolocation Service

    /// <summary>
    /// Base URL for IP geolocation service.
    /// Default: http://ip-api.com/
    /// </summary>
    public string IpApiBaseUrl { get; set; } = "http://ip-api.com/";

    /// <summary>
    /// Minimum interval between IP-API requests in milliseconds.
    /// Default: 1400ms (~43 req/min).
    /// </summary>
    public int IpApiRequestIntervalMs { get; set; } = 1400;

    #endregion

    #region Boat Data Sources

    /// <summary>
    /// URL for sailboat data reference.
    /// Default: https://sailboatdata.com/
    /// </summary>
    public string SailboatDataUrl { get; set; } = "https://sailboatdata.com/";

    /// <summary>
    /// URL for yacht survey data.
    /// Default: https://www.yachtsurvey.com/
    /// </summary>
    public string YachtSurveyUrl { get; set; } = "https://www.yachtsurvey.com/";

    /// <summary>
    /// URL for bluewater boats information.
    /// Default: https://bluewaterboats.org/
    /// </summary>
    public string BluewaterBoatsUrl { get; set; } = "https://bluewaterboats.org/";

    /// <summary>
    /// URL for sailing magazine reviews.
    /// Default: https://www.sailingmagazine.net/
    /// </summary>
    public string SailingMagazineUrl { get; set; } = "https://www.sailingmagazine.net/";

    #endregion

    #region LLM Service

    /// <summary>
    /// Fallback URL for local LLM server instance (LM Studio).
    /// Default: http://localhost:1234
    /// </summary>
    public string LocalLlmFallbackUrl { get; set; } = LlmDefaults.LocalLlmUrl;

    #endregion

    #region Request Timeouts

    /// <summary>
    /// Default timeout for external service requests in seconds.
    /// Default: 30 seconds.
    /// </summary>
    public int DefaultRequestTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Timeout for geocoding requests in seconds.
    /// Default: 10 seconds.
    /// </summary>
    public int GeocodingTimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// Timeout for IP geolocation requests in seconds.
    /// Default: 10 seconds.
    /// </summary>
    public int IpGeolocationTimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// Timeout for boat data scraping in seconds.
    /// Default: 30 seconds.
    /// </summary>
    public int BoatDataScrapingTimeoutSeconds { get; set; } = 30;

    #endregion

    #region Service Health

    /// <summary>
    /// Timeout for health check requests in seconds.
    /// Default: 5 seconds.
    /// </summary>
    public int HealthCheckTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Timeout for service discovery requests in seconds.
    /// Default: 15 seconds.
    /// </summary>
    public int ServiceDiscoveryTimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// Seconds to wait between service readiness polls.
    /// Default: 5 seconds.
    /// </summary>
    public int ServiceReadinessPollSeconds { get; set; } = 5;

    /// <summary>
    /// Default minutes to wait for service to become ready.
    /// Default: 2 minutes.
    /// </summary>
    public int DefaultServiceReadyTimeoutMinutes { get; set; } = 2;

    /// <summary>
    /// Minutes before service endpoint cache is stale.
    /// Default: 5 minutes.
    /// </summary>
    public int ServiceEndpointCacheMinutes { get; set; } = 5;

    /// <summary>
    /// Minutes before service status is considered unknown.
    /// Default: 10 minutes.
    /// </summary>
    public int ServiceStatusUnknownThresholdMinutes { get; set; } = 10;

    #endregion

    #region Location Intelligence

    /// <summary>
    /// Estimated cost per meal during travel in dollars.
    /// Default: 15 dollars per meal.
    /// </summary>
    public decimal TravelMealCostDollars { get; set; } = 15m;

    /// <summary>
    /// Hours of driving between meals.
    /// Default: 4 hours.
    /// </summary>
    public int HoursBetweenMeals { get; set; } = 4;

    /// <summary>
    /// Maximum driving hours per day before overnight stay.
    /// Default: 8 hours.
    /// </summary>
    public int MaxDrivingHoursPerDay { get; set; } = 8;

    /// <summary>
    /// Hours for daily trip calculation including stops.
    /// Default: 10 hours.
    /// </summary>
    public int DailyTripHoursWithStops { get; set; } = 10;

    /// <summary>
    /// Hours per stop for trip calculations.
    /// Default: 2 hours.
    /// </summary>
    public int HoursPerStop { get; set; } = 2;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}

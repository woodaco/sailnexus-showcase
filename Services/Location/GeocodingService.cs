using SailNexus.DTOs.Location;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.Services.Location;

/// <summary>
/// Geocoding service using OpenStreetMap Nominatim API.
/// Rate limited to 1 request per second as per Nominatim usage policy.
/// </summary>
public class GeocodingService : IGeocodingService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GeocodingService> _logger;
    private readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private DateTime _lastRequestTime = DateTime.MinValue;
    private const int MinRequestIntervalMs = 1100; // 1.1 seconds to be safe

    // Nominatim API + client identity. Per Nominatim usage policy, a
    // descriptive User-Agent is required.
    private const string NominatimBaseUrl = "https://nominatim.openstreetmap.org/";
    private const string UserAgentHeader = "User-Agent";
    private const string AcceptHeader = "Accept";
    private const string UserAgentValue = "SailNexus/1.0 (sailboat marketplace aggregator)";
    private const string AcceptJsonValue = "application/json";

    // Default country used when caller does not specify one.
    private const string DefaultCountry = "USA";

    // Batch logging cadence for GeocodeBatchAsync.
    private const int BatchLogInterval = 10;

    // Confidence scoring constants. Importance is a 0..1 score from Nominatim;
    // we scale to 0..100 and apply place-type boosts.
    private const int ImportanceScale = 100;
    private const int MaxConfidence = 100;
    private const int MinConfidence = 0;
    private const int CityTownBoost = 20;
    private const int VillageHamletBoost = 10;

    // Nominatim place-type strings (the "type" field on /search results).
    private const string PlaceTypeCity = "city";
    private const string PlaceTypeTown = "town";
    private const string PlaceTypeVillage = "village";
    private const string PlaceTypeHamlet = "hamlet";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly Dictionary<string, string> StateMapping = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Alabama"] = "AL",
        ["Alaska"] = "AK",
        ["Arizona"] = "AZ",
        ["Arkansas"] = "AR",
        ["California"] = "CA",
        ["Colorado"] = "CO",
        ["Connecticut"] = "CT",
        ["Delaware"] = "DE",
        ["Florida"] = "FL",
        ["Georgia"] = "GA",
        ["Hawaii"] = "HI",
        ["Idaho"] = "ID",
        ["Illinois"] = "IL",
        ["Indiana"] = "IN",
        ["Iowa"] = "IA",
        ["Kansas"] = "KS",
        ["Kentucky"] = "KY",
        ["Louisiana"] = "LA",
        ["Maine"] = "ME",
        ["Maryland"] = "MD",
        ["Massachusetts"] = "MA",
        ["Michigan"] = "MI",
        ["Minnesota"] = "MN",
        ["Mississippi"] = "MS",
        ["Missouri"] = "MO",
        ["Montana"] = "MT",
        ["Nebraska"] = "NE",
        ["Nevada"] = "NV",
        ["New Hampshire"] = "NH",
        ["New Jersey"] = "NJ",
        ["New Mexico"] = "NM",
        ["New York"] = "NY",
        ["North Carolina"] = "NC",
        ["North Dakota"] = "ND",
        ["Ohio"] = "OH",
        ["Oklahoma"] = "OK",
        ["Oregon"] = "OR",
        ["Pennsylvania"] = "PA",
        ["Rhode Island"] = "RI",
        ["South Carolina"] = "SC",
        ["South Dakota"] = "SD",
        ["Tennessee"] = "TN",
        ["Texas"] = "TX",
        ["Utah"] = "UT",
        ["Vermont"] = "VT",
        ["Virginia"] = "VA",
        ["Washington"] = "WA",
        ["West Virginia"] = "WV",
        ["Wisconsin"] = "WI",
        ["Wyoming"] = "WY",
        ["District of Columbia"] = "DC"
    };

    public GeocodingService(HttpClient httpClient, ILogger<GeocodingService> logger)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(NominatimBaseUrl);
        _httpClient.DefaultRequestHeaders.Add(UserAgentHeader, UserAgentValue);
        _httpClient.DefaultRequestHeaders.Add(AcceptHeader, AcceptJsonValue);
        _logger = logger;
    }

    public async Task<GeocodingResult?> GeocodeAddressAsync(string? city, string? state, string? country = DefaultCountry)
    {
        if (string.IsNullOrWhiteSpace(city) && string.IsNullOrWhiteSpace(state))
        {
            _logger.LogDebug("Cannot geocode: both city and state are empty");
            return null;
        }

        var addressParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(city)) addressParts.Add(city);
        if (!string.IsNullOrWhiteSpace(state)) addressParts.Add(state);
        if (!string.IsNullOrWhiteSpace(country)) addressParts.Add(country);

        var address = string.Join(", ", addressParts);
        return await GeocodeAddressAsync(address);
    }

    public async Task<GeocodingResult?> GeocodeAddressAsync(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            _logger.LogDebug("Cannot geocode: address string is empty or whitespace");
            return null;
        }

        await EnforceRateLimitAsync();

        try
        {
            var encodedAddress = Uri.EscapeDataString(address);
            var url = $"search?q={encodedAddress}&format=json&limit=1&addressdetails=1";

            _logger.LogDebug("Geocoding address: {Address}", address);
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Geocoding request failed for {Address}: {StatusCode}", address, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
            var results = JsonSerializer.Deserialize<NominatimSearchResult[]>(content, JsonOptions);

            if (results == null || results.Length == 0)
            {
                _logger.LogDebug("No geocoding results for: {Address}", address);
                return null;
            }

            var first = results[0];
            return new GeocodingResult
            {
                Latitude = decimal.Parse(first.Lat),
                Longitude = decimal.Parse(first.Lon),
                DisplayName = first.DisplayName,
                Confidence = CalculateConfidence(first),
                PlaceType = first.Type,
                PlaceId = first.PlaceId,
                BoundingBox = first.BoundingBox?.Select(decimal.Parse).ToArray()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error geocoding address: {Address}", address);
            return null;
        }
    }

    public async Task<ReverseGeocodingResult?> ReverseGeocodeAsync(decimal latitude, decimal longitude)
    {
        await EnforceRateLimitAsync();

        try
        {
            var url = $"reverse?lat={latitude}&lon={longitude}&format=json&addressdetails=1";

            _logger.LogDebug("Reverse geocoding: {Lat}, {Lon}", latitude, longitude);
            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Reverse geocoding request failed for {Lat}, {Lon}: {StatusCode}", latitude, longitude, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<NominatimReverseResult>(content, JsonOptions);

            if (result?.Address == null)
            {
                _logger.LogDebug("No reverse geocoding results for: {Lat}, {Lon}", latitude, longitude);
                return null;
            }

            var addr = result.Address;
            return new ReverseGeocodingResult
            {
                City = addr.City ?? addr.Town ?? addr.Village ?? addr.Municipality,
                State = addr.State,
                StateCode = GetStateCode(addr.State),
                Country = addr.Country,
                CountryCode = addr.CountryCode?.ToUpperInvariant(),
                PostalCode = addr.Postcode,
                Street = addr.Road,
                Neighborhood = addr.Neighbourhood ?? addr.Suburb,
                County = addr.County,
                FormattedAddress = result.DisplayName
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reverse geocoding: {Lat}, {Lon}", latitude, longitude);
            return null;
        }
    }

    public async Task<Dictionary<string, GeocodingResult?>> GeocodeBatchAsync(
        IEnumerable<(string? City, string? State, string? Country)> addresses,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<string, GeocodingResult?>();

        foreach (var (city, state, country) in addresses)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var key = $"{city ?? ""}, {state ?? ""}, {country ?? DefaultCountry}".Trim(',', ' ');
            if (string.IsNullOrWhiteSpace(key) || results.ContainsKey(key))
                continue;

            var result = await GeocodeAddressAsync(city, state, country);
            results[key] = result;

            if (results.Count % BatchLogInterval == 0)
            {
                _logger.LogInformation("Geocoded {Count} addresses so far", results.Count);
            }
        }

        return results;
    }

    private async Task EnforceRateLimitAsync()
    {
        await _rateLimiter.WaitAsync();
        try
        {
            var elapsed = (DateTime.UtcNow - _lastRequestTime).TotalMilliseconds;
            if (elapsed < MinRequestIntervalMs)
            {
                var delay = MinRequestIntervalMs - (int)elapsed;
                await Task.Delay(delay);
            }
            _lastRequestTime = DateTime.UtcNow;
        }
        finally
        {
            _rateLimiter.Release();
        }
    }

    private static int CalculateConfidence(NominatimSearchResult result)
    {
        var baseConfidence = (int)(result.Importance * ImportanceScale);

        // Boost for specific place types
        if (result.Type == PlaceTypeCity || result.Type == PlaceTypeTown)
            baseConfidence = Math.Min(MaxConfidence, baseConfidence + CityTownBoost);
        else if (result.Type == PlaceTypeVillage || result.Type == PlaceTypeHamlet)
            baseConfidence = Math.Min(MaxConfidence, baseConfidence + VillageHamletBoost);

        return Math.Clamp(baseConfidence, MinConfidence, MaxConfidence);
    }

    private static string? GetStateCode(string? stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName))
            return null;

        return StateMapping.TryGetValue(stateName, out var code) ? code : null;
    }

    // Nominatim API response models
    private class NominatimSearchResult
    {
        [JsonPropertyName("place_id")]
        public long PlaceId { get; set; }

        [JsonPropertyName("lat")]
        public string Lat { get; set; } = "";

        [JsonPropertyName("lon")]
        public string Lon { get; set; } = "";

        [JsonPropertyName("display_name")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("class")]
        public string? Class { get; set; }

        [JsonPropertyName("importance")]
        public double Importance { get; set; }

        [JsonPropertyName("boundingbox")]
        public string[]? BoundingBox { get; set; }
    }

    private class NominatimReverseResult
    {
        [JsonPropertyName("place_id")]
        public long PlaceId { get; set; }

        [JsonPropertyName("display_name")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("address")]
        public NominatimAddress? Address { get; set; }
    }

    private class NominatimAddress
    {
        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("town")]
        public string? Town { get; set; }

        [JsonPropertyName("village")]
        public string? Village { get; set; }

        [JsonPropertyName("municipality")]
        public string? Municipality { get; set; }

        [JsonPropertyName("county")]
        public string? County { get; set; }

        [JsonPropertyName("state")]
        public string? State { get; set; }

        [JsonPropertyName("country")]
        public string? Country { get; set; }

        [JsonPropertyName("country_code")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("postcode")]
        public string? Postcode { get; set; }

        [JsonPropertyName("road")]
        public string? Road { get; set; }

        [JsonPropertyName("neighbourhood")]
        public string? Neighbourhood { get; set; }

        [JsonPropertyName("suburb")]
        public string? Suburb { get; set; }
    }
}

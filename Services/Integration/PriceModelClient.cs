using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.Services.Integration;

/// <summary>
/// HTTP typed-client implementation of <see cref="IPriceModelClient"/>.
/// Auth + base address are configured on the registration site
/// (<c>Extensions/ServiceCollectionExtensions.cs</c>) — this class only
/// handles the request/response contract. On any failure it returns null
/// so the market-analysis cascade can fall through to the heuristic tier.
/// </summary>
public sealed class PriceModelClient : IPriceModelClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PriceModelClient> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PriceModelClient(HttpClient httpClient, ILogger<PriceModelClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<PythonPricePrediction?> PredictAsync(
        PythonPricePredictionFeatures features,
        CancellationToken ct)
    {
        try
        {
            var body = new
            {
                make = features.Make,
                model = features.Model,
                year = features.Year,
                length_ft = features.LengthFt,
                hull_material = features.HullMaterial,
                engine_hours = features.EngineHours,
                location_region = features.LocationRegion,
                days_on_market = features.DaysOnMarket,
                condition = features.Condition,
                equipment_flags = features.EquipmentFlags ?? (IReadOnlyList<string>)Array.Empty<string>(),
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "/api/v1/ml/price-predict", body, JsonOptions, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "Python price-predict returned {Status}; cascade will fall through",
                    (int)response.StatusCode);
                return null;
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            return new PythonPricePrediction(
                PredictedPrice: ReadDecimal(root, "predicted_price"),
                ConfidenceLower: ReadDecimal(root, "confidence_lower"),
                ConfidenceUpper: ReadDecimal(root, "confidence_upper"),
                ConfidenceScore: ReadDecimal(root, "confidence_score"),
                ModelVersion: ReadString(root, "model_version") ?? "unknown",
                RSquared: ReadNullableDouble(root, "r_squared"),
                ComparableCount: ReadInt(root, "comparable_count"));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python price-predict HTTP call failed: {Error}", ex.Message);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Python price-predict timed out: {Error}", ex.Message);
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Python price-predict returned malformed JSON: {Error}", ex.Message);
            return null;
        }
    }

    public async Task<PythonTrainingResult?> RetrainAsync(string csvPath, CancellationToken ct)
    {
        try
        {
            // W1-17: stream the CSV over multipart upload. The previous
            // JSON-with-path contract relied on a shared /tmp volume between
            // backend and python-scraper that docker-compose never wired up,
            // so retrain was silently failing in every environment.
            if (!File.Exists(csvPath))
            {
                _logger.LogWarning("Training CSV not found at {Path}; retrain skipped.", csvPath);
                return null;
            }

            using var form = new MultipartFormDataContent();
            await using var fileStream = File.OpenRead(csvPath);
            using var fileContent = new StreamContent(fileStream);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/csv");
            form.Add(fileContent, "training_csv", Path.GetFileName(csvPath));

            using var response = await _httpClient.PostAsync(
                "/api/v1/ml/price-model/retrain", form, ct);

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning(
                    "Python price-model retrain returned {Status}: {Body}",
                    (int)response.StatusCode, err);
                return null;
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            return new PythonTrainingResult(
                ModelVersion: ReadString(root, "model_version") ?? "unknown",
                RSquared: ReadNullableDouble(root, "r_squared") ?? 0.0,
                Mae: ReadNullableDouble(root, "mae") ?? 0.0,
                MedianAbsPctErr: ReadNullableDouble(root, "median_abs_pct_err") ?? 0.0,
                NTrain: ReadInt(root, "n_train"),
                NVal: ReadInt(root, "n_val"),
                NTest: ReadInt(root, "n_test"),
                TrainedAt: ReadDateTime(root, "trained_at") ?? DateTime.UtcNow);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python price-model retrain HTTP call failed: {Error}", ex.Message);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Python price-model retrain timed out: {Error}", ex.Message);
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Python price-model retrain returned malformed JSON: {Error}", ex.Message);
            return null;
        }
    }

    private static decimal ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number) return 0m;
        return v.TryGetDecimal(out var d) ? d : 0m;
    }

    private static int ReadInt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    private static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? ReadNullableDouble(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v)) return null;
        return v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;
    }

    private static DateTime? ReadDateTime(JsonElement el, string name)
    {
        var s = ReadString(el, name);
        if (string.IsNullOrEmpty(s)) return null;
        return DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out var dt) ? dt : null;
    }
}

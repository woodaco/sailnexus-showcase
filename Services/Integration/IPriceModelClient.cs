namespace SailNexus.Services.Integration;

/// <summary>
/// Typed HTTP client for the Python price-prediction ML service.
/// Inference is tier-2 of the market-analysis cascade; callers must
/// treat a null return as "model unavailable" and fall back to the
/// heuristic tier.
/// </summary>
public interface IPriceModelClient
{
    /// <summary>
    /// Single-boat point prediction with confidence interval.
    /// Returns null on any non-2xx, timeout, or model-not-loaded (503) response.
    /// </summary>
    Task<PythonPricePrediction?> PredictAsync(PythonPricePredictionFeatures features, CancellationToken ct);

    /// <summary>
    /// Kick off an offline retrain on the Python side. The Python service
    /// reads the CSV at <paramref name="csvPath"/> (must be a path reachable
    /// inside the scraper container), fits + persists the model, and returns
    /// a summary.
    /// </summary>
    Task<PythonTrainingResult?> RetrainAsync(string csvPath, CancellationToken ct);
}

public record PythonPricePredictionFeatures(
    string Make,
    string Model,
    int Year,
    double LengthFt,
    string? HullMaterial,
    int? EngineHours,
    string? LocationRegion,
    int? DaysOnMarket,
    string? Condition,
    IReadOnlyList<string>? EquipmentFlags);

public record PythonPricePrediction(
    decimal PredictedPrice,
    decimal ConfidenceLower,
    decimal ConfidenceUpper,
    decimal ConfidenceScore,
    string ModelVersion,
    double? RSquared,
    int ComparableCount);

public record PythonTrainingResult(
    string ModelVersion,
    double RSquared,
    double Mae,
    double MedianAbsPctErr,
    int NTrain,
    int NVal,
    int NTest,
    DateTime TrainedAt);

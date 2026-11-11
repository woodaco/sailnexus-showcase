namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Latest training snapshot of the Python price-prediction model.
/// Persisted under <c>analytics:price-model:status</c> by
/// <see cref="SailNexus.Jobs.PriceModelRetrainJob"/> after each successful
/// retrain; surfaced by <c>GET /api/admin/analytics/price-model/status</c>
/// (W7-5). All fields nullable because we may be queried before the first
/// retrain has finished.
/// </summary>
public sealed class PriceModelStatus
{
    public string? ModelVersion { get; set; }
    public DateTime? TrainedAt { get; set; }
    public double? R2 { get; set; }
    public double? Mae { get; set; }
    public int? NTrain { get; set; }
}

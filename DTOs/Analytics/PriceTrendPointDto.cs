namespace SailNexus.DTOs.Analytics;

/// <summary>
/// One data point on the boat price-trends time series surfaced by
/// <c>GET /api/boats/price-trends</c>. Replaces the legacy anonymous
/// <c>{ date, price }</c> shape (T-0677) so the endpoint can ride the
/// canonical <c>ApiResponse&lt;PagedResult&lt;T&gt;&gt;</c> envelope.
/// </summary>
public sealed record PriceTrendPointDto(string Date, int Price);

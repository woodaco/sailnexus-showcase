namespace SailNexus.DTOs.Market;

public sealed record MarketQuery(
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? MinLengthFt,
    decimal? MaxLengthFt,
    string? Make,
    string? Model,
    IReadOnlyList<string> Locations,
    int TopCount);

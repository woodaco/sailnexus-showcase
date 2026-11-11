namespace SailNexus.DTOs.Market;

public sealed record TopMakeModelStat(
    string Make,
    string Model,
    int Count,
    decimal MedianPrice,
    decimal? PriceChangePct90d);

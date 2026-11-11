namespace SailNexus.DTOs.Market;

public sealed record TopLocationStat(
    string Location,
    int Count,
    decimal AveragePrice,
    int MedianDaysOnMarket);

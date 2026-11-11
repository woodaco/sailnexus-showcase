using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Location;
using SailNexus.Services.Listings;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Side-by-side listing comparison (2-5 listings) with Best/Worst/Average
/// metrics. Behavior-preserving lift from
/// <c>BoatListingsManager.Comparison.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingComparisonManager : IBoatListingComparisonManager
{
    private readonly IListingRepository _listingRepository;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly IGeoSpatialEngine _geoSpatialEngine;
    private readonly ILogger<BoatListingComparisonManager> _logger;

    public BoatListingComparisonManager(
        IListingRepository listingRepository,
        IDealAnalysisEngine dealAnalysisEngine,
        IGeoSpatialEngine geoSpatialEngine,
        ILogger<BoatListingComparisonManager> logger)
    {
        _listingRepository = listingRepository;
        _dealAnalysisEngine = dealAnalysisEngine;
        _geoSpatialEngine = geoSpatialEngine;
        _logger = logger;
    }

    public async Task<BoatListingComparisonResult> CompareBoatsAsync(BoatListingComparisonRequest request, CancellationToken ct = default)
    {
        if (request.BoatIds == null || request.BoatIds.Count < 2 || request.BoatIds.Count > 5)
        {
            throw new ArgumentException("Please provide 2-5 boat IDs for comparison.");
        }

        // S22 (FIND-085): compare is anonymous, so it reads the public catalogue only; a
        // non-public id is treated exactly like an unknown one.
        var boats = (await _listingRepository.GetByIdsAsync(request.BoatIds))
            .Where(b => ListingVisibility.IsVisibleTo(b, ListingViewer.Anonymous))
            .ToList();

        if (boats.Count != request.BoatIds.Count)
        {
            throw new ArgumentException("One or more boat IDs are invalid or inactive.");
        }

        // Map boats SEQUENTIALLY — MapToComparisonListingDto → MapToDto →
        // DealAnalysisEngine.CalculateDealScoreAsync queries the scoped
        // SailboatNexusContext (MarketTrends). Fanning out via Task.WhenAll
        // tripped EF's ConcurrencyDetector ("A second operation was started
        // on this context instance before a previous operation completed.").
        // Comparison is capped to 5 boats, so the sequential wall is
        // dominated by the one MarketTrends roundtrip per boat anyway.
        var listings = new List<BoatListingDto>(boats.Count);
        foreach (var boat in boats)
        {
            var searchRequest = new BoatListingSearchRequest();
            listings.Add(await BoatListingMappingHelpers.MapToDtoAsync(
                boat, searchRequest, _dealAnalysisEngine, _geoSpatialEngine, _logger));
        }

        var comparison = new BoatListingComparisonResult
        {
            Listings = listings,
            Metrics = await CalculateComparisonMetrics(boats)
        };

        return comparison;
    }

    private Task<Dictionary<string, ComparisonMetric>> CalculateComparisonMetrics(List<BoatListing> listings)
    {
        var metrics = new Dictionary<string, ComparisonMetric>();

        // Price comparison
        var minPriceListingId = listings.MinBy(l => l.Price)!.Id;
        var maxPriceListingId = listings.MaxBy(l => l.Price)!.Id;

        metrics["Price"] = new ComparisonMetric
        {
            Name = "Price",
            Unit = "USD",
            Values = listings.ToDictionary(l => l.Id, l => (object?)l.Price),
            BestListingId = minPriceListingId,
            WorstListingId = maxPriceListingId,
            AverageValue = listings.Average(l => l.Price)
        };

        // Length comparison
        var lengths = listings.Where(l => l.LengthOverall > 0).ToList();
        if (lengths.Any())
        {
            var minLengthListing = lengths.MinBy(l => l.LengthOverall)!;
            var maxLengthListing = lengths.MaxBy(l => l.LengthOverall)!;

            metrics["Length"] = new ComparisonMetric
            {
                Name = "Length Overall",
                Unit = "ft",
                Values = listings.ToDictionary(l => l.Id, l => (object?)l.LengthOverall),
                BestListingId = maxLengthListing.Id,
                WorstListingId = minLengthListing.Id,
                AverageValue = lengths.Average(l => l.LengthOverall)
            };
        }

        // Price per foot comparison
        var pricePerFootListings = listings.Where(l => l.PricePerFoot.HasValue).ToList();
        if (pricePerFootListings.Any())
        {
            var minPricePerFootListing = pricePerFootListings.MinBy(l => l.PricePerFoot)!;
            var maxPricePerFootListing = pricePerFootListings.MaxBy(l => l.PricePerFoot)!;

            metrics["PricePerFoot"] = new ComparisonMetric
            {
                Name = "Price Per Foot",
                Unit = "USD/ft",
                Values = listings.ToDictionary(l => l.Id, l => (object?)l.PricePerFoot),
                BestListingId = minPricePerFootListing.Id,
                WorstListingId = maxPricePerFootListing.Id,
                AverageValue = pricePerFootListings.Average(l => l.PricePerFoot!.Value)
            };
        }

        // Year comparison
        var yearListings = listings.Where(l => l.Year.HasValue).ToList();
        if (yearListings.Any())
        {
            var oldestListing = yearListings.MinBy(l => l.Year)!;
            var newestListing = yearListings.MaxBy(l => l.Year)!;

            metrics["Year"] = new ComparisonMetric
            {
                Name = "Year",
                Unit = "",
                Values = listings.ToDictionary(l => l.Id, l => (object?)l.Year),
                BestListingId = newestListing.Id,
                WorstListingId = oldestListing.Id,
                AverageValue = yearListings.Average(l => l.Year!.Value)
            };
        }

        return Task.FromResult(metrics);
    }
}

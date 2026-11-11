using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Side-by-side comparison of 2-10 boat-model rows with Best/Worst/Average
/// metrics. Behavior-preserving lift from
/// <c>BoatsManager.{DeleteAndCompare,FilterOptions}.cs</c> as part of
/// T-0688 (Wave G).
/// </summary>
public sealed class BoatModelComparisonManager : IBoatModelComparisonManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatModelComparisonManager> _logger;

    public BoatModelComparisonManager(
        IBoatRepository boatRepository,
        SailboatNexusContext context,
        ILogger<BoatModelComparisonManager> logger)
    {
        _boatRepository = boatRepository;
        _context = context;
        _logger = logger;
    }

    public async Task<BoatComparisonResult> CompareBoatsAsync(BoatComparisonRequest request, CancellationToken ct = default)
    {
        try
        {
            if (request.BoatIds.Count < 2)
            {
                throw new ArgumentException("At least 2 boats are required for comparison.");
            }

            if (request.BoatIds.Count > 10)
            {
                throw new ArgumentException("Maximum 10 boats can be compared at once.");
            }

            var boats = await _boatRepository.GetByIdsAsync(request.BoatIds);
            if (boats.Count != request.BoatIds.Count())
            {
                throw new ArgumentException("One or more boats not found.");
            }

            var boatDtos = new List<BoatDto>();
            foreach (var boat in boats)
            {
                boatDtos.Add(await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct));
            }
            var metrics = CalculateComparisonMetrics(boats, request.ComparisonFields);

            return new BoatComparisonResult
            {
                Boats = boatDtos,
                Metrics = metrics
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing boats: {@Request}", request);
            throw;
        }
    }

    private static Dictionary<string, ComparisonMetric> CalculateComparisonMetrics(List<Boat> boats, List<string>? comparisonFields)
    {
        var metrics = new Dictionary<string, ComparisonMetric>();

        // Default comparison fields if not specified
        var fieldsToCompare = comparisonFields ?? new List<string>
        {
            "LengthOverall", "Beam", "Draft", "Displacement", "Ballast", "SailArea",
            "ComfortRatio", "CapsizeScreeningFormula", "HullSpeed", "Berths", "Cabins"
        };

        foreach (var field in fieldsToCompare)
        {
            var metric = new ComparisonMetric { Name = field };

            switch (field)
            {
                case "LengthOverall":
                    metric.Unit = "ft";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.LengthOverall;
                    }
                    break;
                case "Beam":
                    metric.Unit = "ft";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Beam;
                    }
                    break;
                case "Draft":
                    metric.Unit = "ft";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Draft;
                    }
                    break;
                case "Displacement":
                    metric.Unit = "lbs";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Displacement;
                    }
                    break;
                case "Ballast":
                    metric.Unit = "lbs";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Ballast;
                    }
                    break;
                case "SailArea":
                    metric.Unit = "sq ft";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.SailArea;
                    }
                    break;
                case "ComfortRatio":
                    metric.Unit = "";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.ComfortRatio;
                    }
                    break;
                case "CapsizeScreeningFormula":
                    metric.Unit = "";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.CapsizeScreeningFormula;
                    }
                    break;
                case "HullSpeed":
                    metric.Unit = "knots";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.HullSpeed;
                    }
                    break;
                case "Berths":
                    metric.Unit = "";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Berths;
                    }
                    break;
                case "Cabins":
                    metric.Unit = "";
                    foreach (var boat in boats)
                    {
                        metric.Values[boat.Id] = boat.Cabins;
                    }
                    break;
            }

            // Calculate best/worst/average for numeric fields
            var numericValues = metric.Values.Values.OfType<decimal?>().Where(v => v.HasValue).Select(v => v!.Value).ToList();
            if (numericValues.Any())
            {
                metric.AverageValue = numericValues.Average();

                var maxValue = numericValues.Max();
                var minValue = numericValues.Min();

                var bestValueMatch = metric.Values.FirstOrDefault(kvp =>
                    kvp.Value is decimal d && d == (field == "CapsizeScreeningFormula" ? minValue : maxValue));
                metric.BestBoatId = bestValueMatch.Key;

                var worstValueMatch = metric.Values.FirstOrDefault(kvp =>
                    kvp.Value is decimal d && d == (field == "CapsizeScreeningFormula" ? maxValue : minValue));
                metric.WorstBoatId = worstValueMatch.Key;
            }

            metrics[field] = metric;
        }

        return metrics;
    }
}

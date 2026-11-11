using Microsoft.EntityFrameworkCore;
using SailNexus.DTOs.Boats;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Aggregate spec-field coverage stats across the boat-model catalog —
/// behavior-preserving lift from <c>BoatsManager.Stats.cs</c> +
/// the GetFieldPopulatedCountAsync helper from
/// <c>BoatsManager.FilterOptions.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatModelCoverageManager : IBoatModelCoverageManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly ICacheService _cacheService;
    private readonly ILogger<BoatModelCoverageManager> _logger;

    public BoatModelCoverageManager(
        IBoatRepository boatRepository,
        ICacheService cacheService,
        ILogger<BoatModelCoverageManager> logger)
    {
        _boatRepository = boatRepository;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<BoatDataCoverageStats> GetBoatDataCoverageAsync(CancellationToken ct = default)
    {
        try
        {
            return await _cacheService.GetOrSetAsync(
                "boats:coverage",
                async () =>
                {
                    var totalBoats = await _boatRepository.GetQueryable()
                        .Where(b => b.IsActive)
                        .CountAsync(ct);

                    var boatsWithBasicSpecs = await _boatRepository.GetQueryable()
                        .Where(b => b.IsActive && b.LengthOverall.HasValue && b.Beam.HasValue && b.Draft.HasValue)
                        .CountAsync(ct);

                    var boatsWithPerformanceData = await _boatRepository.GetQueryable()
                        .Where(b => b.IsActive && b.ComfortRatio.HasValue && b.CapsizeScreeningFormula.HasValue)
                        .CountAsync(ct);

                    var boatsWithDesignerInfo = await _boatRepository.GetQueryable()
                        .Where(b => b.IsActive && !string.IsNullOrEmpty(b.Designer))
                        .CountAsync(ct);

                    var boatsWithHistoricalNotes = await _boatRepository.GetQueryable()
                        .Where(b => b.IsActive && !string.IsNullOrEmpty(b.HistoricalNotes))
                        .CountAsync(ct);

                    var fieldCoverage = new Dictionary<string, CoverageMetric>();

                    var fields = new[]
                    {
                        nameof(Boat.LengthOverall),
                        nameof(Boat.Beam),
                        nameof(Boat.Draft),
                        nameof(Boat.Displacement),
                        nameof(Boat.Designer),
                        nameof(Boat.Builder),
                        nameof(Boat.ComfortRatio),
                        nameof(Boat.CapsizeScreeningFormula)
                    };

                    foreach (var field in fields)
                    {
                        var populatedCount = await GetFieldPopulatedCountAsync(field, ct);
                        fieldCoverage[field] = new CoverageMetric
                        {
                            FieldName = field,
                            TotalRecords = totalBoats,
                            PopulatedRecords = populatedCount,
                            CoveragePercentage = totalBoats > 0 ? (decimal)populatedCount / totalBoats * 100 : 0
                        };
                    }

                    var overallCoverage = totalBoats > 0 ? (decimal)boatsWithBasicSpecs / totalBoats * 100 : 0;

                    return new BoatDataCoverageStats
                    {
                        TotalBoats = totalBoats,
                        BoatsWithBasicSpecs = boatsWithBasicSpecs,
                        BoatsWithPerformanceData = boatsWithPerformanceData,
                        BoatsWithDesignerInfo = boatsWithDesignerInfo,
                        BoatsWithHistoricalNotes = boatsWithHistoricalNotes,
                        OverallCoveragePercentage = overallCoverage,
                        FieldCoverage = fieldCoverage
                    };
                },
                TimeSpan.FromHours(2));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat data coverage stats");
            throw;
        }
    }

    private async Task<int> GetFieldPopulatedCountAsync(string fieldName, CancellationToken ct = default)
    {
        var query = _boatRepository.GetQueryable().Where(b => b.IsActive);

        return fieldName switch
        {
            nameof(Boat.LengthOverall) => await query.CountAsync(b => b.LengthOverall.HasValue, ct),
            nameof(Boat.Beam) => await query.CountAsync(b => b.Beam.HasValue, ct),
            nameof(Boat.Draft) => await query.CountAsync(b => b.Draft.HasValue, ct),
            nameof(Boat.Displacement) => await query.CountAsync(b => b.Displacement.HasValue, ct),
            nameof(Boat.Designer) => await query.CountAsync(b => !string.IsNullOrEmpty(b.Designer), ct),
            nameof(Boat.Builder) => await query.CountAsync(b => !string.IsNullOrEmpty(b.Builder), ct),
            nameof(Boat.ComfortRatio) => await query.CountAsync(b => b.ComfortRatio.HasValue, ct),
            nameof(Boat.CapsizeScreeningFormula) => await query.CountAsync(b => b.CapsizeScreeningFormula.HasValue, ct),
            _ => 0
        };
    }
}

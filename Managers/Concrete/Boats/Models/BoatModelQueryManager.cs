using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Search;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Read-side queries against the canonical boat-model catalog —
/// behavior-preserving lift from <c>BoatsManager.{Crud,FilterOptions}.cs</c>
/// as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatModelQueryManager : IBoatModelQueryManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly IBoatSearchFilterService _filterService;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatModelQueryManager> _logger;

    public BoatModelQueryManager(
        IBoatRepository boatRepository,
        IBoatSearchFilterService filterService,
        SailboatNexusContext context,
        ILogger<BoatModelQueryManager> logger)
    {
        _boatRepository = boatRepository;
        _filterService = filterService;
        _context = context;
        _logger = logger;
    }

    public async Task<PagedResult<BoatDto>> GetBoatsAsync(BoatSearchRequest searchRequest, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("Getting boats with search request: {@SearchRequest}", searchRequest);

            // Start with all boats query - include Images for DTO mapping
            var query = _boatRepository.GetQueryable()
                .Include(b => b.Images)
                .Where(b => b.IsActive);

            // Apply all filters and sorting via dedicated service
            query = _filterService.ApplyAllFilters(query, searchRequest);
            query = _filterService.ApplySorting(query, searchRequest.SortBy, searchRequest.SortDirection);

            // Get total count before pagination
            var totalCount = await query.CountAsync(ct);

            // Apply pagination
            var boats = await query
                .Skip((searchRequest.Page - 1) * searchRequest.PageSize)
                .Take(searchRequest.PageSize)
                .ToListAsync(ct);

            // Convert to DTOs
            var boatDtos = new List<BoatDto>();
            foreach (var boat in boats)
            {
                boatDtos.Add(await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct));
            }

            _logger.LogDebug("Retrieved {Count} boats out of {Total} total", boatDtos.Count, totalCount);

            return new PagedResult<BoatDto>
            {
                Items = boatDtos,
                TotalCount = totalCount,
                Page = searchRequest.Page,
                PageSize = searchRequest.PageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / searchRequest.PageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boats with search request: {@SearchRequest}", searchRequest);
            throw;
        }
    }

    public async Task<BoatDto?> GetBoatByIdAsync(int id, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatRepository.GetByIdAsync(id);
            return boat != null ? await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat by ID: {BoatId}", id);
            throw;
        }
    }

    public async Task<BoatDto?> GetBoatByMakeModelAsync(string make, string model, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatRepository.GetByMakeAndModelAsync(make, model);
            return boat != null ? await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat by make/model: {Make} {Model}", make, model);
            throw;
        }
    }

    public async Task<List<BoatDto>> GetBoatsByMakeAsync(string make, CancellationToken ct = default)
    {
        try
        {
            var boats = await _boatRepository.GetByMakeAsync(make);
            var boatDtos = new List<BoatDto>();
            foreach (var boat in boats)
            {
                boatDtos.Add(await BoatModelMappingHelpers.MapToDtoAsync(boat, _context, ct));
            }
            return boatDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boats by make: {Make}", make);
            throw;
        }
    }

    public async Task<FilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default)
    {
        try
        {
            var boats = await _boatRepository.GetQueryable()
                .Where(b => b.IsActive)
                .ToListAsync(ct);

            var makes = boats.Select(b => b.Make).Distinct().OrderBy(x => x).ToList();
            var rigTypes = boats.Where(b => !string.IsNullOrEmpty(b.RiggingTypeDetailed))
                .Select(b => b.RiggingTypeDetailed!).Distinct().OrderBy(x => x).ToList();
            var designers = boats.Where(b => !string.IsNullOrEmpty(b.Designer))
                .Select(b => b.Designer!).Distinct().OrderBy(x => x).ToList();
            var builders = boats.Where(b => !string.IsNullOrEmpty(b.Builder))
                .Select(b => b.Builder!).Distinct().OrderBy(x => x).ToList();
            var categories = boats.Where(b => !string.IsNullOrEmpty(b.Category))
                .Select(b => b.Category!).Distinct().OrderBy(x => x).ToList();
            var keelTypes = boats.Where(b => !string.IsNullOrEmpty(b.KeelType))
                .Select(b => b.KeelType!).Distinct().OrderBy(x => x).ToList();

            var lengthRange = new LengthRangeDto();
            if (boats.Any(b => b.LengthOverall.HasValue))
            {
                var lengths = boats.Where(b => b.LengthOverall.HasValue).Select(b => b.LengthOverall!.Value);
                lengthRange = new LengthRangeDto { Min = lengths.Min(), Max = lengths.Max(), Average = lengths.Average() };
            }

            var yearRange = new YearRangeDto();
            if (boats.Any(b => b.YearIntroduced.HasValue))
            {
                var years = boats.Where(b => b.YearIntroduced.HasValue).Select(b => b.YearIntroduced!.Value);
                yearRange = new YearRangeDto { Min = years.Min(), Max = years.Max(), MostCommon = years.GroupBy(y => y).MaxBy(g => g.Count())!.Key };
            }

            return new FilterOptionsDto
            {
                Makes = makes,
                RigTypes = rigTypes,
                Designers = designers,
                Builders = builders,
                Categories = categories,
                KeelTypes = keelTypes,
                LengthRange = lengthRange,
                YearRange = yearRange
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat filter options");
            throw;
        }
    }
}

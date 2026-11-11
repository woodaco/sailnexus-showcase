using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface IBoatRepository : IGenericRepository<Boat>
{
    /// <summary>Queryable with Images eagerly loaded for display scenarios.</summary>
    IQueryable<Boat> GetQueryableWithImages();

    Task<Boat?> GetByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByMakeAsync(string make, CancellationToken cancellationToken = default);

    IQueryable<BoatListing> GetQueryableBoatListings();

    Task<List<Boat>> GetByMakesAsync(IEnumerable<string> makes, CancellationToken cancellationToken = default);

    Task<List<Boat>> FindSimilarBoatsAsync(
        decimal? lengthOverall = null,
        decimal? displacement = null,
        decimal? sailArea = null,
        string? rigType = null,
        string? hullType = null,
        int maxResults = 50, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByBoatTypeAsync(string boatType, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByLengthRangeAsync(decimal minLength, decimal maxLength, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByDesignerAsync(string designer, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByBuilderAsync(string builder, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetByYearRangeAsync(int? minYear = null, int? maxYear = null, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetPopularModelsAsync(int limit = 50, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetHighQualityModelsAsync(decimal minQualityScore = 0.8m, int limit = 100, CancellationToken cancellationToken = default);

    Task<List<Boat>> SearchBoatModelsAsync(string searchTerm, int limit = 50, CancellationToken cancellationToken = default);

    Task<BoatModelStats> GetBoatModelStatsAsync(int boatId, CancellationToken cancellationToken = default);

    Task<List<string>> GetAllMakesAsync(CancellationToken cancellationToken = default);

    Task<List<string>> GetModelsByMakeAsync(string make, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetModelsNeedingEnrichmentAsync(decimal maxQualityScore = 0.5m, int limit = 100, CancellationToken cancellationToken = default);
}

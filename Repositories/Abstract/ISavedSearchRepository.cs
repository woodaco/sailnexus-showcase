using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface ISavedSearchRepository : IGenericRepository<SavedSearch>
{
    Task<List<SavedSearch>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
}

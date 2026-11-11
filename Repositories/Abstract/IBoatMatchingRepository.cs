using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface IBoatMatchingRepository
{
    Task<List<Boat>> FindByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default);
    Task<List<Boat>> FindByMakeOrModelPrefixAsync(string makePrefix, string modelPrefix, CancellationToken cancellationToken = default);
    Task<List<Boat>> FindByDesignerAsync(string designer, CancellationToken cancellationToken = default);
    Task<List<Boat>> FindByLengthToleranceAsync(decimal lengthOverall, decimal tolerance, CancellationToken cancellationToken = default);
    Task<Boat?> GetByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default);
    Task<int> CreateBoatAsync(Boat boat, CancellationToken cancellationToken = default);
}

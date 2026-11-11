namespace SailNexus.Services.Configuration;

public interface IDatabaseSeedService
{
    Task<bool> EnsureDatabaseCreatedAsync(CancellationToken cancellationToken = default);
    Task<bool> SeedTestDataAsync(CancellationToken cancellationToken = default);
    Task<int> GetBoatCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetFavoriteCountAsync(CancellationToken cancellationToken = default);
}

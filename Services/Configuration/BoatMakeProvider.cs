using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Configuration;

public class BoatMakeProvider : IBoatMakeProvider
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<BoatMakeProvider> _logger;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);
    private const string CacheKey = "boat:known-makes";

    /// <summary>
    /// Fallback list used only when the database query fails.
    /// </summary>
    private static readonly IReadOnlyList<string> FallbackMakes = new[]
    {
        "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria", "Dufour", "Hanse",
        "Island Packet", "Tartan", "Sabre", "Pacific Seacraft", "Hallberg-Rassy",
        "Oyster", "Hylas", "Amel", "Fountaine Pajot", "Lagoon"
    };

    public BoatMakeProvider(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<BoatMakeProvider> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> GetKnownMakesAsync()
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();

            return await cacheService.GetOrSetAsync(
                CacheKey,
                async () =>
                {
                    var makes = await context.BoatListings
                        .Where(b => !string.IsNullOrEmpty(b.Make))
                        .Select(b => b.Make!)
                        .Distinct()
                        .OrderBy(m => m)
                        .ToListAsync();

                    if (makes.Count > 0)
                    {
                        return (IReadOnlyList<string>)makes;
                    }

                    _logger.LogWarning("No boat makes found in database, using fallback list");
                    return FallbackMakes;
                },
                CacheDuration);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load boat makes from database, using fallback list");
            return FallbackMakes;
        }
    }
}

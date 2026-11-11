using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Configuration;

public class DatabaseSeedService : IDatabaseSeedService
{
    private const string SeedLockKey = "seed:lock";
    private static readonly TimeSpan SeedLockTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SeedLockWaitTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SeedLockPollInterval = TimeSpan.FromMilliseconds(500);

    private readonly SailboatNexusContext _context;
    private readonly ILogger<DatabaseSeedService> _logger;
    private readonly ICacheService? _cache;

    public DatabaseSeedService(
        SailboatNexusContext context,
        ILogger<DatabaseSeedService> logger,
        ICacheService? cache = null)
    {
        _context = context;
        _logger = logger;
        _cache = cache;
    }

    public async Task<bool> EnsureDatabaseCreatedAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Ensuring database is created...");

            var created = await _context.Database.EnsureCreatedAsync(cancellationToken);

            if (created)
            {
                _logger.LogInformation("Database was created successfully");
            }
            else
            {
                _logger.LogInformation("Database already exists");
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to ensure database creation");
            return false;
        }
    }

    public async Task<bool> SeedTestDataAsync(CancellationToken cancellationToken = default)
    {
        var lockAcquired = false;
        try
        {
            lockAcquired = await TryAcquireSeedLockAsync(cancellationToken);

            if (!lockAcquired)
            {
                _logger.LogInformation(
                    "Another instance is seeding; waiting up to {Timeout}s for completion",
                    (int)SeedLockWaitTimeout.TotalSeconds);

                if (!await WaitForSeedLockReleaseAsync(cancellationToken))
                {
                    _logger.LogWarning(
                        "Seed lock still held after {Timeout}s; proceeding under assumption data is seeded",
                        (int)SeedLockWaitTimeout.TotalSeconds);
                }
            }

            _logger.LogInformation("Seeding test data...");

            // Idempotent guard: if any of the canonical seed rows are present, skip insert.
            var seedExternalIds = new[] { "TEST001", "TEST002", "TEST003" };
            var alreadySeeded = await _context.BoatListings
                .AnyAsync(b => seedExternalIds.Contains(b.ExternalListingId), cancellationToken);

            if (alreadySeeded)
            {
                var existingBoats = await _context.BoatListings.CountAsync(cancellationToken);
                _logger.LogInformation("Test data already exists ({Count} boats)", existingBoats);
                return true;
            }

            var testBoats = new List<BoatListing>
            {
                new BoatListing
                {
                    Title = "Beautiful Catalina 34 - Perfect Cruiser",
                    Make = "Catalina",
                    Model = "34",
                    Year = 1995,
                    Price = 45000,
                    LengthOverall = 34.2m,
                    Beam = 11.8m,
                    Draft = 5.5m,
                    City = "San Diego",
                    State = "CA",
                    Country = "USA",
                    Source = "Test Data",
                    SourceUrl = "https://example.com/boat1",
                    ExternalListingId = "TEST001",
                    Description = "Well maintained Catalina 34 ready for cruising. Recent engine work and new sails.",
                    IsActive = true,
                    FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                    LastSeenDate = DateTime.UtcNow,
                    LastUpdatedDate = DateTime.UtcNow
                },
                new BoatListing
                {
                    Title = "Classic Hunter 36 - Spacious and Comfortable",
                    Make = "Hunter",
                    Model = "36",
                    Year = 2001,
                    Price = 62000,
                    LengthOverall = 36.0m,
                    Beam = 12.0m,
                    Draft = 6.0m,
                    City = "Newport Beach",
                    State = "CA",
                    Country = "USA",
                    Source = "Test Data",
                    SourceUrl = "https://example.com/boat2",
                    ExternalListingId = "TEST002",
                    Description = "Hunter 36 with roller furling and wheel steering. Great for weekend getaways.",
                    IsActive = true,
                    FirstSeenDate = DateTime.UtcNow.AddDays(-20),
                    LastSeenDate = DateTime.UtcNow,
                    LastUpdatedDate = DateTime.UtcNow
                },
                new BoatListing
                {
                    Title = "Beneteau Oceanis 373 - Blue Water Ready",
                    Make = "Beneteau",
                    Model = "Oceanis 373",
                    Year = 2003,
                    Price = 78000,
                    LengthOverall = 37.3m,
                    Beam = 12.5m,
                    Draft = 6.2m,
                    City = "Annapolis",
                    State = "MD",
                    Country = "USA",
                    Source = "Test Data",
                    SourceUrl = "https://example.com/boat3",
                    ExternalListingId = "TEST003",
                    Description = "Beneteau Oceanis 373 equipped for offshore sailing. Recent survey available.",
                    IsActive = true,
                    FirstSeenDate = DateTime.UtcNow.AddDays(-15),
                    LastSeenDate = DateTime.UtcNow,
                    LastUpdatedDate = DateTime.UtcNow
                }
            };

            await _context.BoatListings.AddRangeAsync(testBoats, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Successfully seeded {Count} test boats", testBoats.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed test data");
            return false;
        }
        finally
        {
            if (lockAcquired)
            {
                await ReleaseSeedLockAsync();
            }
        }
    }

    public async Task<int> GetBoatCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.BoatListings.CountAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get boat count");
            return -1;
        }
    }

    public async Task<int> GetFavoriteCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.UserFavorites.CountAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get favorite count");
            return -1;
        }
    }

    private async Task<bool> TryAcquireSeedLockAsync(CancellationToken cancellationToken)
    {
        if (_cache is null)
        {
            return true;
        }

        try
        {
            if (await _cache.ExistsAsync(SeedLockKey, cancellationToken))
            {
                return false;
            }

            await _cache.SetAsync(SeedLockKey, DateTime.UtcNow.ToString("O"), SeedLockTtl, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to acquire seed lock; proceeding without distributed lock");
            return true;
        }
    }

    private async Task<bool> WaitForSeedLockReleaseAsync(CancellationToken cancellationToken)
    {
        if (_cache is null)
        {
            return true;
        }

        var deadline = DateTime.UtcNow + SeedLockWaitTimeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!await _cache.ExistsAsync(SeedLockKey, cancellationToken))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error polling seed lock; aborting wait");
                return false;
            }

            try
            {
                await Task.Delay(SeedLockPollInterval, cancellationToken);
            }
            catch (TaskCanceledException)
            {
                throw;
            }
        }

        return false;
    }

    private async Task ReleaseSeedLockAsync()
    {
        if (_cache is null)
        {
            return;
        }

        try
        {
            await _cache.RemoveAsync(SeedLockKey);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to release seed lock; will expire via TTL");
        }
    }
}

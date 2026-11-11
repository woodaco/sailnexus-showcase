using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Configuration;
using SailNexus.Models.Listings;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Tests.Unit;

/// <summary>
/// Provides common test fixtures and factory methods for creating test data
/// </summary>
public static class TestFixtures
{
    #region User Test Data

    public static User CreateTestUser(int id = 1, string email = "test@example.com")
    {
        return new User
        {
            Id = id,
            Email = email,
            FirstName = "Test",
            LastName = "User",
            AspNetUserId = Guid.NewGuid().ToString(),
            CreatedDate = DateTime.UtcNow,
            IsActive = true
        };
    }

    public static List<User> CreateTestUsers(int count)
    {
        return Enumerable.Range(1, count)
            .Select(i => CreateTestUser(i, $"user{i}@example.com"))
            .ToList();
    }

    #endregion

    #region Boat Test Data

    public static BoatListing CreateTestBoatListing(int id = 1, string make = "Catalina", decimal price = 75000m)
    {
        return new BoatListing
        {
            Id = id,
            Title = $"Test {make} 34",
            Make = make,
            Model = "34",
            Year = 2005,
            LengthOverall = 34.0m,
            Price = price,
            SourceUrl = $"https://test.com/boat/{id}",
            Source = "Test Source"
        };
    }

    public static List<BoatListing> CreateTestBoatListings(int count)
    {
        var makes = new[] { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria" };
        return Enumerable.Range(1, count)
            .Select(i => CreateTestBoatListing(i, makes[i % makes.Length], 50000m + i * 10000m))
            .ToList();
    }

    #endregion

    #region Scraper Test Data

    public static ScraperConfiguration CreateTestScraperConfiguration(int id = 1, string name = "Test Scraper")
    {
        return new ScraperConfiguration
        {
            Id = id,
            Name = name,
            Description = "Test scraper configuration",
            TargetUrl = "https://test-scraper.com",
            IsActive = true,
            IntervalMinutes = 60
        };
    }

    public static ScraperRun CreateTestScraperRun(int id = 1, int configId = 1, ScraperRunStatus status = ScraperRunStatus.Running)
    {
        return new ScraperRun
        {
            Id = id,
            ScraperConfigurationId = configId,
            Status = status,
            StartTime = DateTime.UtcNow,
            ItemsFound = 100,
            ItemsProcessed = 50,
            ItemsErrored = 0
        };
    }

    #endregion

    #region Alert Test Data

    public static AlertSubscription CreateTestAlertSubscription(int id = 1, int userId = 1)
    {
        var criteria = new Models.Alerts.Criteria.SavedSearchWatchCriteria
        {
            Makes = new List<string> { "Catalina" },
            MinPrice = 50000,
            MaxPrice = 100000,
            MinLength = 30,
            MaxLength = 40,
            TriggerOnNewListing = true,
            TriggerOnUpdatedListing = true
        };
        return new AlertSubscription
        {
            Id = id,
            UserId = userId,
            Kind = AlertSubscriptionKind.SavedSearchWatch,
            Name = "Test Catalina watch",
            CriteriaJson = SailNexus.Services.Alerts.CriteriaSerializer.Serialize(criteria),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion

    #region Configuration Test Data

    public static SystemSettings CreateTestSystemSettings()
    {
        return new SystemSettings
        {
            Id = 1,
            ApplicationName = "SailNexus Test",
            Environment = "Test",
            MaxConcurrentScrapers = 3,
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public static LlmServer CreateTestLlmServer(int id = 1, LlmServerHealthStatus healthStatus = LlmServerHealthStatus.Healthy)
    {
        return new LlmServer
        {
            Id = id,
            Name = $"Test LLM Server {id}",
            Url = $"http://llm{id}:1234",
            IsEnabled = true,
            HealthStatus = healthStatus,
            Priority = id,
            MaxConcurrentRequests = 1
        };
    }

    #endregion

    #region Mock Factory Methods

    public static IMemoryCache CreateMockMemoryCache()
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IMemoryCache>();
    }

    public static Mock<IOptions<T>> CreateMockOptions<T>(T value) where T : class
    {
        var mock = new Mock<IOptions<T>>();
        mock.Setup(o => o.Value).Returns(value);
        return mock;
    }

    public static SailboatNexusContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"TestDb_{Guid.NewGuid()}")
            .Options;

        var context = new SailboatNexusContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    #endregion

    #region Seeding Methods

    public static async Task SeedUsersAsync(SailboatNexusContext context, int count = 5)
    {
        var users = CreateTestUsers(count);
        await context.Users.AddRangeAsync(users);
        await context.SaveChangesAsync();
    }

    public static async Task SeedBoatListingsAsync(SailboatNexusContext context, int count = 10)
    {
        var boats = CreateTestBoatListings(count);
        await context.BoatListings.AddRangeAsync(boats);
        await context.SaveChangesAsync();
    }

    public static async Task SeedScraperConfigurationsAsync(SailboatNexusContext context, int count = 3)
    {
        var configs = Enumerable.Range(1, count)
            .Select(i => CreateTestScraperConfiguration(i, $"Scraper {i}"))
            .ToList();
        await context.ScraperConfigurations.AddRangeAsync(configs);
        await context.SaveChangesAsync();
    }

    #endregion
}

using Moq;
using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for UserPreferencesManager — the slice of the former
/// RecommendationManager god-class that owns user-preference CRUD and the
/// user-interaction tracking write path.
///
/// Migrated from the legacy RecommendationManagerTests during T-0688 Wave E.
/// </summary>
public class UserPreferencesManagerTests : TestBase
{
    private readonly Mock<IUserService> _mockUserService;
    private readonly RecommendationDealHelpers _dealHelpers;
    private readonly Mock<ILogger<UserPreferencesManager>> _mockLogger;
    private readonly UserPreferencesManager _sut;

    public UserPreferencesManagerTests()
    {
        _mockUserService = new Mock<IUserService>();
        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _dealHelpers = new RecommendationDealHelpers(DbContext, _mockUserService.Object, CreateMockLogger<RecommendationDealHelpers>().Object);
        _mockLogger = CreateMockLogger<UserPreferencesManager>();

        _sut = new UserPreferencesManager(
            DbContext,
            _mockUserService.Object,
            _dealHelpers,
            _mockLogger.Object);
    }

    [Fact]
    public async Task TrackUserInteractionAsync_WithValidInteraction_ShouldPersistToDatabase()
    {
        var userId = "user123";
        var user = TestFixtures.CreateTestUser(1, "user123@test.com");
        user.AspNetUserId = userId;
        await DbContext.Users.AddAsync(user);
        await DbContext.SaveChangesAsync();

        _mockUserService.Setup(x => x.GetUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var interaction = new Models.Analytics.UserInteraction
        {
            BoatId = 1,
            InteractionType = "view",
            InteractionDate = DateTime.UtcNow,
            IpAddress = "",
            UserAgent = ""
        };

        await _sut.TrackUserInteractionAsync(userId, interaction);

        var savedInteraction = DbContext.UserInteractions.FirstOrDefault();
        Assert.NotNull(savedInteraction);
        Assert.Equal("view", savedInteraction.InteractionType);
    }

    [Fact]
    public async Task GetUserPreferencesAsync_WithExistingPreferences_ShouldReturnPreferences()
    {
        var userId = "user123";
        var user = TestFixtures.CreateTestUser(1, "user123@test.com");
        await DbContext.Users.AddAsync(user);

        var preferences = new UserPreferences
        {
            UserId = 1,
            MinPrice = 50000,
            MaxPrice = 100000,
            MinLength = 30,
            MaxLength = 40,
            ExperienceLevel = 5
        };
        await DbContext.UserPreferences.AddAsync(preferences);
        await DbContext.SaveChangesAsync();

        _mockUserService.Setup(x => x.GetUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await _sut.GetUserPreferencesAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(50000, result.MinPrice);
        Assert.Equal(100000, result.MaxPrice);
    }

    [Fact]
    public async Task GetUserPreferencesAsync_WithNoPreferences_ShouldReturnDefaultPreferences()
    {
        var userId = "user123";
        _mockUserService.Setup(x => x.GetUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await _sut.GetUserPreferencesAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(5, result.ExperienceLevel);
        Assert.Equal(5, result.RiskTolerance);
    }
}

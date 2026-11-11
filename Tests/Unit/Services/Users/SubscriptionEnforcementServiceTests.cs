using Microsoft.AspNetCore.Identity;
using Moq;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Auth;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Models.Subscription;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Users;

/// <summary>
/// Behaviour lock over the CONCRETE <see cref="SubscriptionEnforcementService"/> — the
/// revenue gate that decides whether a user may create an alert, favourite a boat, save a
/// search or run a scraper. Eight other test files reference
/// <c>ISubscriptionEnforcementService</c> and every one of them mocks it, so until now the
/// real projection (subscription-freshness predicate, two-table favourites sum, paused-alert
/// exclusion, admin bypass, cache keys + TTLs, catch-all path) had no coverage at all.
///
/// Round 4 pinned <see cref="SubscriptionPlanCatalog"/>; this pins the ENFORCEMENT layer
/// stacked on top of it. Nothing here duplicates the catalog goldens — every assertion is
/// about what the service does with the catalog values, not what the catalog contains.
///
/// The service uses no transactions and no ExecuteUpdate, so <see cref="TestBase"/>'s
/// per-test InMemory <c>SailboatNexusContext</c> is sufficient and stays hermetic.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SubscriptionEnforcementServiceTests : TestBase
{
    private const int UserId = 7;
    private const string AspNetUserId = "aspnet-7";
    private const string LimitsKey = "subscription_limits_7";
    private const string AdminKey = "is_admin_7";
    private const string FeaturesKey = "plan_features_7";

    private static readonly TimeSpan StandardTtl = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan AdminTtl = TimeSpan.FromMinutes(5);

    private readonly Mock<UserManager<ApplicationUser>> _userManager = MockHelpers.CreateMockUserManager();
    private readonly Mock<ICacheService> _cache = new(MockBehavior.Loose);
    private readonly Mock<ILogger<SubscriptionEnforcementService>> _logger;
    private readonly SubscriptionEnforcementService _service;

    public SubscriptionEnforcementServiceTests()
    {
        _logger = CreateMockLogger<SubscriptionEnforcementService>();
        _service = new SubscriptionEnforcementService(
            DbContext, _userManager.Object, _logger.Object, _cache.Object);
    }

    // ---------------------------------------------------------------------
    // Seed helpers
    // ---------------------------------------------------------------------

    private async Task SeedUserAsync(int id = UserId, string aspNetUserId = AspNetUserId)
    {
        var user = TestFixtures.CreateTestUser(id, $"user{id}@example.com");
        user.AspNetUserId = aspNetUserId;
        DbContext.Users.Add(user);
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedSubscriptionAsync(
        string planId,
        string status = SubscriptionStatus.Active,
        DateTime? currentPeriodEnd = null,
        DateTime? createdAt = null,
        int userId = UserId)
    {
        DbContext.UserSubscriptions.Add(new UserSubscription
        {
            UserId = userId,
            AspNetUserId = AspNetUserId,
            StripeSubscriptionId = $"sub_{Guid.NewGuid():N}",
            StripeCustomerId = "cus_test",
            StripePriceId = "price_test",
            PlanId = planId,
            Status = status,
            CurrentPeriodStart = DateTime.UtcNow.AddDays(-1),
            CurrentPeriodEnd = currentPeriodEnd ?? DateTime.UtcNow.AddDays(30),
            CreatedAt = createdAt ?? DateTime.UtcNow
        });
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedAlertsAsync(int count, bool isActive = true, DateTime? pausedUntil = null, int userId = UserId)
    {
        for (var i = 0; i < count; i++)
        {
            DbContext.AlertSubscriptions.Add(new AlertSubscription
            {
                UserId = userId,
                Kind = AlertSubscriptionKind.SavedSearchWatch,
                Name = $"alert-{Guid.NewGuid():N}",
                CriteriaJson = "{}",
                IsActive = isActive,
                PausedUntil = pausedUntil,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedFavoriteListingsAsync(int count, int userId = UserId)
    {
        for (var i = 0; i < count; i++)
        {
            DbContext.UserFavorites.Add(new UserFavorite { UserId = userId, BoatListingId = 1000 + i });
        }
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedFavoriteBoatsAsync(int count, int userId = UserId)
    {
        for (var i = 0; i < count; i++)
        {
            DbContext.UserFavoriteBoats.Add(new UserFavoriteBoat { UserId = userId, BoatId = 2000 + i });
        }
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedSavedSearchesAsync(int count, bool isActive = true, int userId = UserId)
    {
        for (var i = 0; i < count; i++)
        {
            DbContext.SavedSearches.Add(new SavedSearch
            {
                UserId = userId,
                Name = $"search-{Guid.NewGuid():N}",
                IsActive = isActive
            });
        }
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedScrapersAsync(int count, string createdBy = AspNetUserId, bool isActive = true)
    {
        for (var i = 0; i < count; i++)
        {
            var config = TestFixtures.CreateTestScraperConfiguration(0, $"scraper-{Guid.NewGuid():N}");
            config.CreatedBy = createdBy;
            config.IsActive = isActive;
            DbContext.ScraperConfigurations.Add(config);
        }
        await DbContext.SaveChangesAsync();
    }

    /// <summary>Make <see cref="SubscriptionEnforcementService.IsAdminAsync"/> report true.</summary>
    private void GrantRoles(params string[] roles)
    {
        _userManager.Setup(m => m.FindByIdAsync(AspNetUserId))
            .ReturnsAsync(new ApplicationUser { Id = AspNetUserId, UserName = "admin@example.com" });
        _userManager.Setup(m => m.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(roles.ToList());
    }

    // ---------------------------------------------------------------------
    // GetLimitsAsync — cold-cache free-plan golden + cache contract
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetLimitsAsync_ColdCacheNoSubscription_ProjectsTheFreePlanGolden()
    {
        await SeedUserAsync();

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("free", limits.PlanId);
        Assert.Equal("Free", limits.PlanName);
        Assert.False(limits.IsAdmin);
        Assert.Equal(3, limits.MaxAlerts);
        Assert.Equal(5, limits.MaxFavorites);
        Assert.Equal(1, limits.MaxSavedSearches);
        Assert.Equal(0, limits.MaxScrapers);
        Assert.Equal(0, limits.CurrentAlerts);
        Assert.Equal(0, limits.CurrentFavorites);
        Assert.Equal(0, limits.CurrentSavedSearches);
        Assert.Equal(0, limits.CurrentScrapers);
        Assert.False(limits.CanUseAI);
        Assert.False(limits.CanUseSMS);
        Assert.False(limits.CanExportCSV);
        Assert.False(limits.CanExportExcelPdf);
        Assert.False(limits.CanCreateScrapers);
        Assert.False(limits.CanAccessAPI);
    }

    [Fact]
    public async Task GetLimitsAsync_CachesUnderTheExactKeyWithTheOneMinuteTtl()
    {
        await SeedUserAsync();

        await _service.GetLimitsAsync(UserId);

        _cache.Verify(c => c.SetAsync(
                LimitsKey,
                It.Is<SubscriptionLimits>(l => l.PlanId == "free" && l.MaxAlerts == 3),
                StandardTtl,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetLimitsAsync_CacheHit_ReturnsTheCachedInstanceAndSkipsTheDatabase()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);

        var cached = new SubscriptionLimits { PlanId = "pro", PlanName = "Pro", MaxAlerts = -1, CurrentAlerts = 4 };
        _cache.Setup(c => c.GetAsync<SubscriptionLimits>(LimitsKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cached);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Same(cached, limits);
        Assert.Equal(4, limits.CurrentAlerts); // NOT the 99 rows in the database
        _cache.Verify(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetLimitsAsync_MaxScrapersIsMinusOneOnlyWhenThePlanGrantsScrapers()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("enterprise");

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("enterprise", limits.PlanId);
        Assert.Equal("Enterprise", limits.PlanName);
        Assert.True(limits.CanCreateScrapers);
        Assert.Equal(-1, limits.MaxScrapers);
        Assert.Equal(-1, limits.MaxAlerts);
        Assert.Equal(-1, limits.MaxFavorites);
        Assert.Equal(-1, limits.MaxSavedSearches);
    }

    // ---------------------------------------------------------------------
    // Subscription freshness predicate
    // ---------------------------------------------------------------------

    public static TheoryData<string, int, string> StaleSubscriptionRows() => new()
    {
        // status,                          periodEndOffsetSeconds, why
        { SubscriptionStatus.Active,        -1,     "active but the period ended one second ago" },
        { SubscriptionStatus.Canceled,      86400,  "cancelled with a future period end" },
        { SubscriptionStatus.PastDue,       86400,  "past_due with a future period end" },
        { SubscriptionStatus.Trialing,      -1,     "trialing but the trial period ended one second ago" },
        { SubscriptionStatus.Unpaid,        86400,  "unpaid with a future period end" },
        { SubscriptionStatus.Incomplete,    86400,  "incomplete with a future period end" },
    };

    [Theory]
    [MemberData(nameof(StaleSubscriptionRows))]
    public async Task GetLimitsAsync_StaleOrNonActiveSubscription_FallsBackToFreeLimits(
        string status, int periodEndOffsetSeconds, string why)
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro", status, DateTime.UtcNow.AddSeconds(periodEndOffsetSeconds));

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("free", limits.PlanId);
        Assert.Equal(3, limits.MaxAlerts);
        Assert.Equal(5, limits.MaxFavorites);
        Assert.False(limits.CanUseAI);
        Assert.False(string.IsNullOrEmpty(why));
    }

    [Fact]
    public async Task GetLimitsAsync_TrialingSubscriptionWithFuturePeriodEnd_YieldsThePaidPlan()
    {
        // S02: every reader shares UserSubscriptionQueries.ActiveSubscriptions, which (like the
        // entity's IsActive) entitles a running trial. The enforcement read used to be Active-only,
        // so a Stripe trial user was billed as Pro but limited as Free.
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro", SubscriptionStatus.Trialing, DateTime.UtcNow.AddDays(7));

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("pro", limits.PlanId);
        Assert.Equal(-1, limits.MaxAlerts);
        Assert.True(limits.CanUseAI);
    }

    [Fact]
    public async Task GetLimitsAsync_ActiveSubscriptionWithFuturePeriodEnd_YieldsThePaidPlan()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro", SubscriptionStatus.Active, DateTime.UtcNow.AddDays(1));

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("pro", limits.PlanId);
        Assert.Equal("Pro", limits.PlanName);
        Assert.Equal(-1, limits.MaxAlerts);
        Assert.True(limits.CanUseAI);
        Assert.True(limits.CanUseSMS);
        Assert.False(limits.CanCreateScrapers);
    }

    [Fact]
    public async Task GetLimitsAsync_TwoActiveSubscriptions_TheNewestByCreatedAtWins()
    {
        await SeedUserAsync();
        var t = DateTime.UtcNow.AddDays(-3);
        await SeedSubscriptionAsync("basic", SubscriptionStatus.Active, DateTime.UtcNow.AddDays(30), t);
        await SeedSubscriptionAsync("pro", SubscriptionStatus.Active, DateTime.UtcNow.AddDays(30), t.AddHours(1));

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("pro", limits.PlanId);
        Assert.Equal(-1, limits.MaxAlerts);
    }

    [Fact]
    public async Task GetLimitsAsync_AnotherUsersActiveSubscriptionDoesNotLeakAcross()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro", userId: UserId + 1);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("free", limits.PlanId);
        Assert.Equal(3, limits.MaxAlerts);
    }

    // ---------------------------------------------------------------------
    // Usage counters
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetLimitsAsync_CurrentFavorites_IsTheSumOfListingFavouritesAndBoatFavourites()
    {
        await SeedUserAsync();
        await SeedFavoriteListingsAsync(2);
        await SeedFavoriteBoatsAsync(3);
        await SeedFavoriteListingsAsync(4, userId: UserId + 1);
        await SeedFavoriteBoatsAsync(5, userId: UserId + 1);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal(5, limits.CurrentFavorites);
    }

    [Fact]
    public async Task GetLimitsAsync_CurrentAlerts_ExcludesInactiveAndCurrentlyPausedRows()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(1);                                              // active, never paused
        await SeedAlertsAsync(1, pausedUntil: DateTime.UtcNow.AddDays(-1));    // pause already elapsed -> counts
        await SeedAlertsAsync(1, pausedUntil: DateTime.UtcNow.AddDays(1));     // still paused -> excluded
        await SeedAlertsAsync(1, isActive: false);                             // deactivated -> excluded
        await SeedAlertsAsync(3, userId: UserId + 1);                          // another user

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal(2, limits.CurrentAlerts);
    }

    [Fact]
    public async Task GetLimitsAsync_CurrentSavedSearches_CountsOnlyActiveRowsForThisUser()
    {
        await SeedUserAsync();
        await SeedSavedSearchesAsync(2);
        await SeedSavedSearchesAsync(3, isActive: false);
        await SeedSavedSearchesAsync(4, userId: UserId + 1);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal(2, limits.CurrentSavedSearches);
    }

    [Fact]
    public async Task GetLimitsAsync_CurrentScrapers_IsKeyedOnAspNetUserIdAndActiveFlag()
    {
        await SeedUserAsync();
        await SeedScrapersAsync(2);
        await SeedScrapersAsync(1, isActive: false);
        await SeedScrapersAsync(3, createdBy: "someone-else");

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal(2, limits.CurrentScrapers);
    }

    /// <summary>
    /// NOTE (documented finding, not desired behaviour): when the business <c>Users</c> row is
    /// missing the AspNetUserId resolves to "" and the scraper count silently becomes the
    /// number of scraper rows whose <c>CreatedBy</c> is also "" — the default for the column.
    /// Pinned so the empty-string join cannot change unnoticed.
    /// </summary>
    [Fact]
    public async Task GetLimitsAsync_NoBusinessUserRow_ScraperCountMatchesRowsWithAnEmptyCreatedBy()
    {
        await SeedScrapersAsync(2, createdBy: "");
        await SeedScrapersAsync(1, createdBy: AspNetUserId);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("free", limits.PlanId);
        Assert.Equal(2, limits.CurrentScrapers);
    }

    // ---------------------------------------------------------------------
    // CanCreateAlertAsync — boundary matrix
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public async Task CanCreateAlertAsync_FreePlanCapIsThree(int existingAlerts, bool expectedAllowed)
    {
        await SeedUserAsync();
        await SeedAlertsAsync(existingAlerts);

        var result = await _service.CanCreateAlertAsync(UserId);

        Assert.Equal(expectedAllowed, result.Allowed);
        Assert.Equal("alerts", result.Feature);
        Assert.Equal(existingAlerts, result.CurrentUsage);
        Assert.Equal(3, result.Limit);

        if (expectedAllowed)
        {
            Assert.Null(result.SuggestedPlan);
            Assert.Null(result.SuggestedPlanName);
            Assert.Null(result.Message);
        }
        else
        {
            Assert.Equal("basic", result.SuggestedPlan);
            Assert.Equal("Basic", result.SuggestedPlanName);
            Assert.Equal($"You've reached your alerts limit ({existingAlerts}/3). Upgrade to Basic for more.", result.Message);
        }
    }

    [Fact]
    public async Task CanCreateAlertAsync_UnlimitedPlan_AllowsAndReportsMinusOneLimit()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro");
        await SeedAlertsAsync(42);

        var result = await _service.CanCreateAlertAsync(UserId);

        Assert.True(result.Allowed);
        Assert.Equal("alerts", result.Feature);
        Assert.Equal(42, result.CurrentUsage);
        Assert.Equal(-1, result.Limit);
    }

    [Fact]
    public async Task CanCreateAlertAsync_BasicPlanAtCap_SuggestsProNotBasic()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("basic");
        await SeedAlertsAsync(10);

        var result = await _service.CanCreateAlertAsync(UserId);

        Assert.False(result.Allowed);
        Assert.Equal(10, result.CurrentUsage);
        Assert.Equal(10, result.Limit);
        Assert.Equal("pro", result.SuggestedPlan);
        Assert.Equal("Pro", result.SuggestedPlanName);
    }

    // ---------------------------------------------------------------------
    // CanAddFavoriteAsync
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, false)]
    [InlineData(0, 5, false)]
    public async Task CanAddFavoriteAsync_FreePlanCapIsFiveAcrossBothTables(int listings, int boats, bool expectedAllowed)
    {
        await SeedUserAsync();
        await SeedFavoriteListingsAsync(listings);
        await SeedFavoriteBoatsAsync(boats);

        var result = await _service.CanAddFavoriteAsync(UserId);

        Assert.Equal(expectedAllowed, result.Allowed);
        Assert.Equal("favorites", result.Feature);
        Assert.Equal(listings + boats, result.CurrentUsage);
        Assert.Equal(5, result.Limit);
        if (!expectedAllowed)
        {
            Assert.Equal("basic", result.SuggestedPlan);
            Assert.Equal("Basic", result.SuggestedPlanName);
        }
    }

    // ---------------------------------------------------------------------
    // CanSaveSearchAsync — the stale-comment branch
    // ---------------------------------------------------------------------

    /// <summary>
    /// NOTE (stale comment pinned): <c>CanSaveSearchAsync</c> carries the comment
    /// "Free users cannot save searches at all (MaxSavedSearches = 0)", but W3-3 raised the
    /// catalog's free tier to <c>MaxSavedSearches = 1</c>, so that <c>== 0</c> branch is
    /// UNREACHABLE for free users — a free user genuinely gets one saved search. The real
    /// behaviour is pinned here; the comment is the thing that is wrong, not the code.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    public async Task CanSaveSearchAsync_FreePlanGetsExactlyOneSavedSearch(int existing, bool expectedAllowed)
    {
        await SeedUserAsync();
        await SeedSavedSearchesAsync(existing);

        var result = await _service.CanSaveSearchAsync(UserId);

        Assert.Equal(expectedAllowed, result.Allowed);
        Assert.Equal("saved_searches", result.Feature);
        Assert.Equal(existing, result.CurrentUsage);
        Assert.Equal(1, result.Limit);
        if (!expectedAllowed)
        {
            Assert.Equal("basic", result.SuggestedPlan);
            Assert.Equal("Basic", result.SuggestedPlanName);
        }
    }

    [Fact]
    public async Task CanSaveSearchAsync_UnlimitedPlan_AllowsWithMinusOneLimit()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro");
        await SeedSavedSearchesAsync(11);

        var result = await _service.CanSaveSearchAsync(UserId);

        Assert.True(result.Allowed);
        Assert.Equal(11, result.CurrentUsage);
        Assert.Equal(-1, result.Limit);
    }

    // ---------------------------------------------------------------------
    // CanCreateScraperAsync — feature flag, not a numeric limit
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData("free")]
    [InlineData("basic")]
    [InlineData("pro")]
    public async Task CanCreateScraperAsync_NonEnterprisePlans_DenyAndPointAtEnterprise(string planId)
    {
        await SeedUserAsync();
        if (planId != "free") await SeedSubscriptionAsync(planId);

        var result = await _service.CanCreateScraperAsync(UserId);

        Assert.False(result.Allowed);
        Assert.Equal("scrapers", result.Feature);
        Assert.Equal(0, result.CurrentUsage);
        Assert.Equal(0, result.Limit);
        Assert.Equal("enterprise", result.SuggestedPlan);
        Assert.Equal("Enterprise", result.SuggestedPlanName);
        Assert.Equal("This feature requires Enterprise. Upgrade to unlock scrapers.", result.Message);
    }

    [Fact]
    public async Task CanCreateScraperAsync_EnterprisePlan_AllowsWithUnlimitedLimit()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("enterprise");

        var result = await _service.CanCreateScraperAsync(UserId);

        Assert.True(result.Allowed);
        Assert.Equal("scrapers", result.Feature);
        Assert.Equal(0, result.CurrentUsage);
        Assert.Equal(-1, result.Limit);
        Assert.Null(result.SuggestedPlan);
    }

    // ---------------------------------------------------------------------
    // GetPlanFeaturesAsync
    // ---------------------------------------------------------------------

    [Fact]
    public async Task GetPlanFeaturesAsync_ProjectsTheCatalogAndCachesUnderPlanFeaturesKey()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("basic");

        var features = await _service.GetPlanFeaturesAsync(UserId);

        Assert.Equal("basic", features.PlanId);
        Assert.Equal("Basic", features.PlanName);
        Assert.Equal(10, features.MaxAlerts);
        Assert.Equal(-1, features.MaxFavorites);
        Assert.Equal(5, features.MaxSavedSearches);
        Assert.True(features.CanExportCSV);
        Assert.False(features.CanExportExcelPdf);
        Assert.False(features.CanUseAI);
        Assert.False(features.CanCreateScrapers);

        _cache.Verify(c => c.SetAsync(
                FeaturesKey,
                It.Is<PlanFeatures>(f => f.PlanId == "basic" && f.MaxAlerts == 10),
                StandardTtl,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetPlanFeaturesAsync_CacheHit_ShortCircuitsBeforeTheAdminCheck()
    {
        await SeedUserAsync();
        var cached = new PlanFeatures { PlanId = "enterprise", PlanName = "Enterprise", CanCreateScrapers = true };
        _cache.Setup(c => c.GetAsync<PlanFeatures>(FeaturesKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cached);

        var features = await _service.GetPlanFeaturesAsync(UserId);

        Assert.Same(cached, features);
        _userManager.Verify(m => m.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

    // ---------------------------------------------------------------------
    // Admin bypass
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData("Admin")]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]
    [InlineData("superadmin")]
    [InlineData("SUPERADMIN")]
    public async Task IsAdminAsync_RoleMatchingIsOrdinalIgnoreCase(string role)
    {
        await SeedUserAsync();
        GrantRoles(role);

        Assert.True(await _service.IsAdminAsync(UserId));
    }

    [Theory]
    [InlineData("Moderator")]
    [InlineData("Administrator")]
    [InlineData("Admins")]
    public async Task IsAdminAsync_NonAdminRolesDoNotBypass(string role)
    {
        await SeedUserAsync();
        GrantRoles(role);

        Assert.False(await _service.IsAdminAsync(UserId));
    }

    [Fact]
    public async Task IsAdminAsync_PositiveResultIsCachedUnderTheExactKeyWithTheFiveMinuteTtl()
    {
        await SeedUserAsync();
        GrantRoles("Admin");

        Assert.True(await _service.IsAdminAsync(UserId));

        _cache.Verify(c => c.SetAsync(AdminKey, (bool?)true, AdminTtl, It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.SetAsync(AdminKey, It.IsAny<bool?>(), StandardTtl, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task IsAdminAsync_CachedValueIsHonouredWithoutConsultingIdentity()
    {
        _cache.Setup(c => c.GetAsync<bool?>(AdminKey, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Assert.True(await _service.IsAdminAsync(UserId));

        _userManager.Verify(m => m.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

    /// <summary>
    /// A negative admin verdict is NOT cached when the business user row is missing —
    /// the method returns before reaching SetAsync. Proven behaviourally: the second call
    /// re-reads the database and flips to true once the row appears.
    /// </summary>
    [Fact]
    public async Task IsAdminAsync_MissingUserRow_ReturnsFalseWithoutCachingTheNegative()
    {
        GrantRoles("Admin");

        Assert.False(await _service.IsAdminAsync(UserId));
        _cache.Verify(c => c.SetAsync(AdminKey, It.IsAny<bool?>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()),
            Times.Never);

        await SeedUserAsync();

        Assert.True(await _service.IsAdminAsync(UserId));
    }

    [Fact]
    public async Task IsAdminAsync_EmptyAspNetUserId_ReturnsFalseWithoutCachingOrCallingIdentity()
    {
        await SeedUserAsync(aspNetUserId: "");

        Assert.False(await _service.IsAdminAsync(UserId));

        _userManager.Verify(m => m.FindByIdAsync(It.IsAny<string>()), Times.Never);
        _cache.Verify(c => c.SetAsync(AdminKey, It.IsAny<bool?>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task IsAdminAsync_IdentityUserMissing_ReturnsFalseWithoutCaching()
    {
        await SeedUserAsync();
        _userManager.Setup(m => m.FindByIdAsync(AspNetUserId)).ReturnsAsync((ApplicationUser?)null);

        Assert.False(await _service.IsAdminAsync(UserId));

        _cache.Verify(c => c.SetAsync(AdminKey, It.IsAny<bool?>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task IsAdminAsync_IdentityThrows_IsSwallowedAndReportsFalse()
    {
        await SeedUserAsync();
        _userManager.Setup(m => m.FindByIdAsync(AspNetUserId)).ThrowsAsync(new InvalidOperationException("identity down"));

        Assert.False(await _service.IsAdminAsync(UserId));

        MockHelpers.VerifyLogErrorCalled(_logger, "Error checking admin status for user 7");
    }

    [Fact]
    public async Task CanCreateAlertAsync_Admin_BypassesTheCapEvenWith99Alerts()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);
        GrantRoles("Admin");

        var result = await _service.CanCreateAlertAsync(UserId);

        Assert.True(result.Allowed);
        Assert.Equal("alerts", result.Feature);
        Assert.Equal(0, result.CurrentUsage); // the bypass short-circuits before counting
        Assert.Equal(-1, result.Limit);
    }

    [Fact]
    public async Task AllFourGateMethods_Admin_BypassWithTheirOwnResourceName()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);
        await SeedFavoriteListingsAsync(99);
        await SeedSavedSearchesAsync(99);
        GrantRoles("SuperAdmin");

        var gates = new (string feature, EnforcementResult result)[]
        {
            ("alerts", await _service.CanCreateAlertAsync(UserId)),
            ("favorites", await _service.CanAddFavoriteAsync(UserId)),
            ("scrapers", await _service.CanCreateScraperAsync(UserId)),
            ("saved_searches", await _service.CanSaveSearchAsync(UserId)),
        };

        foreach (var (feature, result) in gates)
        {
            Assert.True(result.Allowed, $"{feature} must be allowed for an admin.");
            Assert.Equal(feature, result.Feature);
            Assert.Equal(0, result.CurrentUsage);
            Assert.Equal(-1, result.Limit);
        }
    }

    [Fact]
    public async Task GetLimitsAsync_Admin_ReturnsTheAdministratorEnvelopeCachedForFiveMinutes()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);
        GrantRoles("Admin");

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("admin", limits.PlanId);
        Assert.Equal("Administrator", limits.PlanName);
        Assert.True(limits.IsAdmin);
        Assert.Equal(-1, limits.MaxAlerts);
        Assert.Equal(-1, limits.MaxFavorites);
        Assert.Equal(-1, limits.MaxScrapers);
        Assert.Equal(-1, limits.MaxSavedSearches);
        Assert.True(limits.CanUseAI && limits.CanUseSMS && limits.CanExportCSV
                    && limits.CanExportExcelPdf && limits.CanCreateScrapers && limits.CanAccessAPI);
        Assert.Equal(0, limits.CurrentAlerts); // admin envelope never counts usage

        _cache.Verify(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), AdminTtl, It.IsAny<CancellationToken>()),
            Times.Once);
        _cache.Verify(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), StandardTtl, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetPlanFeaturesAsync_Admin_ReturnsTheAdministratorFeatureSetCachedForFiveMinutes()
    {
        await SeedUserAsync();
        GrantRoles("Admin");

        var features = await _service.GetPlanFeaturesAsync(UserId);

        Assert.Equal("admin", features.PlanId);
        Assert.Equal("Administrator", features.PlanName);
        Assert.Equal(-1, features.MaxAlerts);
        Assert.Equal(-1, features.MaxFavorites);
        Assert.Equal(-1, features.MaxSavedSearches);
        Assert.True(features.CanAccessAPI);

        _cache.Verify(c => c.SetAsync(FeaturesKey, It.IsAny<PlanFeatures>(), AdminTtl, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ---------------------------------------------------------------------
    // Case-sensitivity tripwire
    // ---------------------------------------------------------------------

    /// <summary>
    /// NOTE (documented finding, not desired behaviour): the catalog lookup is
    /// case-SENSITIVE and <c>GetLimitsAsync</c> writes the RAW stored PlanId into the
    /// result while taking the LIMITS from the "free" fallback. A subscriber stored as
    /// "Pro" is therefore reported as plan "Pro" / name "Free" with free caps, and because
    /// <c>UpgradePath</c> is keyed on lowercase ids the deny message tells that Pro
    /// subscriber to upgrade to Basic. Distinct from the Round-4 catalog finding, which
    /// covered <c>GetPlanFeatures</c> alone; this pins the enforcement projection.
    /// </summary>
    [Fact]
    public async Task GetLimitsAsync_MixedCasePlanId_ReportsTheRawIdButAppliesFreeCaps()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("Pro");
        await SeedAlertsAsync(3);

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("Pro", limits.PlanId);   // raw stored value, not the canonical id
        Assert.Equal("Free", limits.PlanName); // ...while the name came from the fallback
        Assert.Equal(3, limits.MaxAlerts);
        Assert.False(limits.CanUseAI);

        var result = await _service.CanCreateAlertAsync(UserId);
        Assert.False(result.Allowed);
        Assert.Equal("basic", result.SuggestedPlan);
        Assert.Equal("Basic", result.SuggestedPlanName);
    }

    [Fact]
    public async Task GetLimitsAsync_UnknownPlanId_ReportsTheRawIdWithFreeCapsAndBasicUpgrade()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("legacy-lifetime");
        await SeedAlertsAsync(3);

        var limits = await _service.GetLimitsAsync(UserId);
        Assert.Equal("legacy-lifetime", limits.PlanId);
        Assert.Equal(3, limits.MaxAlerts);

        var result = await _service.CanCreateAlertAsync(UserId);
        Assert.False(result.Allowed);
        Assert.Equal("basic", result.SuggestedPlan);
    }

    // ---------------------------------------------------------------------
    // Exception path — the catch-all in GetLimitsAsync
    // ---------------------------------------------------------------------

    /// <summary>
    /// NOTE (documented finding, not desired behaviour): the gap brief expected this path to
    /// FAIL CLOSED. It does not. <c>GetLimitsAsync</c>'s catch returns <c>new
    /// SubscriptionLimits()</c>, whose property initialisers are MaxAlerts = 1,
    /// MaxFavorites = 5, Current* = 0. A user whose limits lookup blew up is therefore
    /// granted one more alert and up to five favourites regardless of how many they already
    /// have, because the usage counters come back as zero. Only saved searches
    /// (MaxSavedSearches = 0) and scrapers actually deny. Pinned exactly so any change to
    /// those defaults — in either direction — is a deliberate, visible decision.
    /// </summary>
    [Fact]
    public async Task GetLimitsAsync_WhenTheCacheWriteThrows_ReturnsTheDefaultEnvelopeAndLogsAnError()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);
        _cache.Setup(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var limits = await _service.GetLimitsAsync(UserId);

        Assert.Equal("free", limits.PlanId);
        Assert.Equal("Free", limits.PlanName);
        Assert.False(limits.IsAdmin);
        Assert.Equal(1, limits.MaxAlerts);
        Assert.Equal(5, limits.MaxFavorites);
        Assert.Equal(0, limits.MaxSavedSearches);
        Assert.Equal(0, limits.MaxScrapers);
        Assert.Equal(0, limits.CurrentAlerts);
        Assert.Equal(0, limits.CurrentFavorites);

        MockHelpers.VerifyLogErrorCalled(_logger, "Error getting subscription limits for user 7");
    }

    [Fact]
    public async Task CanCreateAlertAsync_OnTheDefaultEnvelope_FailsOPENForOneAlertDespite99Existing()
    {
        await SeedUserAsync();
        await SeedAlertsAsync(99);
        _cache.Setup(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var result = await _service.CanCreateAlertAsync(UserId);

        Assert.True(result.Allowed);
        Assert.Equal(0, result.CurrentUsage);
        Assert.Equal(1, result.Limit);
    }

    [Fact]
    public async Task CanSaveSearchAsync_OnTheDefaultEnvelope_DeniesThroughTheZeroBranch()
    {
        await SeedUserAsync();
        _cache.Setup(c => c.SetAsync(LimitsKey, It.IsAny<SubscriptionLimits>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var result = await _service.CanSaveSearchAsync(UserId);

        Assert.False(result.Allowed);
        Assert.Equal("saved_searches", result.Feature);
        Assert.Equal(0, result.CurrentUsage);
        Assert.Equal(0, result.Limit);
        Assert.Equal("basic", result.SuggestedPlan);
        Assert.Equal("Basic", result.SuggestedPlanName);
        Assert.Equal("You've reached your saved_searches limit (0/0). Upgrade to Basic for more.", result.Message);
    }

    [Fact]
    public async Task GetPlanFeaturesAsync_WhenTheCacheWriteThrows_FallsBackToTheFreeFeatureSet()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("enterprise");
        _cache.Setup(c => c.SetAsync(FeaturesKey, It.IsAny<PlanFeatures>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        var features = await _service.GetPlanFeaturesAsync(UserId);

        Assert.Equal("free", features.PlanId);
        Assert.Equal("Free", features.PlanName);
        Assert.False(features.CanCreateScrapers);
        Assert.Equal(3, features.MaxAlerts);

        MockHelpers.VerifyLogErrorCalled(_logger, "Error getting plan features for user 7");
    }

    // ---------------------------------------------------------------------
    // Boolean feature helpers
    // ---------------------------------------------------------------------

    [Fact]
    public async Task BooleanFeatureHelpers_FreePlan_AreAllFalse()
    {
        await SeedUserAsync();

        Assert.False(await _service.CanUseAIFeaturesAsync(UserId));
        Assert.False(await _service.CanUseSMSAsync(UserId));
        Assert.False(await _service.CanExportCSVAsync(UserId));
        Assert.False(await _service.CanExportExcelPdfAsync(UserId));
        Assert.False(await _service.CanCreateScrapersAsync(UserId));
        Assert.False(await _service.CanAccessAPIAsync(UserId));
    }

    /// <summary>
    /// Basic is the ONLY plan where the two export flags disagree
    /// (CanExportCSV = true, CanExportExcelPdf = false), so it is the only plan that can
    /// tell <see cref="SubscriptionEnforcementService.CanExportCSVAsync"/> apart from
    /// <see cref="SubscriptionEnforcementService.CanExportExcelPdfAsync"/>. Without this
    /// row the two helpers could be wired to each other's catalog field undetected.
    /// </summary>
    [Fact]
    public async Task BooleanFeatureHelpers_BasicPlan_SeparateTheTwoExportFlags()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("basic");

        Assert.True(await _service.CanExportCSVAsync(UserId));
        Assert.False(await _service.CanExportExcelPdfAsync(UserId));
        Assert.False(await _service.CanUseAIFeaturesAsync(UserId));
        Assert.False(await _service.CanUseSMSAsync(UserId));
        Assert.False(await _service.CanCreateScrapersAsync(UserId));
        Assert.False(await _service.CanAccessAPIAsync(UserId));
    }

    [Fact]
    public async Task BooleanFeatureHelpers_ProPlan_UnlockAiSmsAndBothExportsButNotScrapersOrApi()
    {
        await SeedUserAsync();
        await SeedSubscriptionAsync("pro");

        Assert.True(await _service.CanUseAIFeaturesAsync(UserId));
        Assert.True(await _service.CanUseSMSAsync(UserId));
        Assert.True(await _service.CanExportCSVAsync(UserId));
        Assert.True(await _service.CanExportExcelPdfAsync(UserId));
        Assert.False(await _service.CanCreateScrapersAsync(UserId));
        Assert.False(await _service.CanAccessAPIAsync(UserId));
    }

    [Fact]
    public async Task BooleanFeatureHelpers_Admin_AreAllTrueWithoutTouchingTheCatalog()
    {
        await SeedUserAsync();
        GrantRoles("Admin");

        Assert.True(await _service.CanUseAIFeaturesAsync(UserId));
        Assert.True(await _service.CanUseSMSAsync(UserId));
        Assert.True(await _service.CanExportCSVAsync(UserId));
        Assert.True(await _service.CanExportExcelPdfAsync(UserId));
        Assert.True(await _service.CanCreateScrapersAsync(UserId));
        Assert.True(await _service.CanAccessAPIAsync(UserId));
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Listings;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Users;

public class SubscriptionUsageInvalidationInterceptorTests
{
    private readonly SubscriptionUsageTracker _tracker = new();

    private SailboatNexusContext CreateContext()
    {
        var interceptor = new SubscriptionUsageInvalidationInterceptor(
            _tracker, NullLogger<SubscriptionUsageInvalidationInterceptor>.Instance);
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"usage-invalidation-{Guid.NewGuid()}")
            .AddInterceptors(interceptor)
            .Options;
        return new SailboatNexusContext(options);
    }

    private static UserUsageMetrics Cached(string aspNetUserId) => new()
    {
        UserId = aspNetUserId,
        FavoritesUsed = 3,
        LastUpdated = DateTime.UtcNow,
    };

    [Fact]
    public async Task AddingAFavorite_DropsThatUsersCachedUsage()
    {
        await using var ctx = CreateContext();
        var user = new User { AspNetUserId = "asp-a" };
        var other = new User { AspNetUserId = "asp-b" };
        ctx.Users.AddRange(user, other);
        await ctx.SaveChangesAsync();
        _tracker.Set("asp-a", Cached("asp-a"));
        _tracker.Set("asp-b", Cached("asp-b"));

        ctx.UserFavorites.Add(new UserFavorite { UserId = user.Id, BoatListingId = 1 });
        await ctx.SaveChangesAsync();

        Assert.Null(_tracker.TryGet("asp-a"));
        Assert.NotNull(_tracker.TryGet("asp-b"));
    }

    [Fact]
    public async Task RemovingAFavorite_DropsCachedUsage()
    {
        await using var ctx = CreateContext();
        var user = new User { AspNetUserId = "asp-a" };
        ctx.Users.Add(user);
        var favorite = new UserFavorite { UserId = user.Id, BoatListingId = 1 };
        ctx.UserFavorites.Add(favorite);
        await ctx.SaveChangesAsync();
        _tracker.Set("asp-a", Cached("asp-a"));

        ctx.UserFavorites.Remove(favorite);
        await ctx.SaveChangesAsync();

        Assert.Null(_tracker.TryGet("asp-a"));
    }

    [Fact]
    public async Task DeactivatingAnAlert_DropsCachedUsage_ButEditingItsNameDoesNot()
    {
        await using var ctx = CreateContext();
        var user = new User { AspNetUserId = "asp-a" };
        ctx.Users.Add(user);
        var sub = new AlertSubscription { UserId = user.Id, IsActive = true };
        ctx.AlertSubscriptions.Add(sub);
        await ctx.SaveChangesAsync();

        _tracker.Set("asp-a", Cached("asp-a"));
        sub.Name = "renamed";
        await ctx.SaveChangesAsync();
        Assert.NotNull(_tracker.TryGet("asp-a"));

        sub.IsActive = false;
        await ctx.SaveChangesAsync();
        Assert.Null(_tracker.TryGet("asp-a"));
    }

    [Fact]
    public async Task UnrelatedWrites_LeaveTheCacheAlone()
    {
        await using var ctx = CreateContext();
        ctx.Users.Add(new User { AspNetUserId = "asp-a" });
        await ctx.SaveChangesAsync();
        _tracker.Set("asp-a", Cached("asp-a"));

        ctx.BoatListings.Add(new BoatListing { Title = "Unrelated", Source = "E2E", SourceUrl = "https://example.test/1" });
        await ctx.SaveChangesAsync();

        Assert.NotNull(_tracker.TryGet("asp-a"));
    }

    [Fact]
    public void Clear_DropsEveryEntry()
    {
        _tracker.Set("asp-a", Cached("asp-a"));
        _tracker.Set("asp-b", Cached("asp-b"));

        _tracker.Clear();

        Assert.Null(_tracker.TryGet("asp-a"));
        Assert.Null(_tracker.TryGet("asp-b"));
    }
}

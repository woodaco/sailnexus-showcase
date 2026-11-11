using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using SailNexus.Hubs;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// S16 / FIND-002 guard for <see cref="RecommendationHub"/>:
/// <list type="bullet">
/// <item>the seven fan-out methods (personalized/market-trend/new-recommendation/
/// score/deal-quality/seasonal/similar-boats pushes) are gone — server jobs push
/// through <c>IHubContext&lt;RecommendationHub&gt;</c>;</item>
/// <item><c>JoinRecommendationGroup</c>/<c>LeaveRecommendationGroup</c> (arbitrary
/// group names, e.g. another user's <c>User_{id}</c>) are gone — membership is
/// assigned on connect;</item>
/// <item><c>PreloadRecommendations</c> had no caller and is gone;</item>
/// <item><c>ClearUserCache</c> requires <see cref="RoleNames.AdminOrSuperAdmin"/>.</item>
/// </list>
/// </summary>
[Trait("Category", "Unit")]
public class RecommendationHubAuthorizationTests
{
    [Theory]
    [InlineData("SendPersonalizedRecommendations")]
    [InlineData("BroadcastMarketTrends")]
    [InlineData("NotifyNewRecommendations")]
    [InlineData("SendScoreUpdate")]
    [InlineData("NotifyDealQualityChange")]
    [InlineData("BroadcastSeasonalInsights")]
    [InlineData("NotifySimilarBoatsFound")]
    [InlineData("JoinRecommendationGroup")]
    [InlineData("LeaveRecommendationGroup")]
    [InlineData("PreloadRecommendations")]
    public void RemovedMethod_IsNotClientInvokable(string methodName)
    {
        var method = typeof(RecommendationHub).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is null, $"RecommendationHub.{methodName} must not be a public hub method (FIND-002)");
    }

    [Fact]
    public void ClearUserCache_RequiresAdminOrSuperAdmin()
    {
        var method = typeof(RecommendationHub).GetMethod(nameof(RecommendationHub.ClearUserCache), BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);
        var authAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authAttr);
        Assert.Equal(RoleNames.AdminOrSuperAdmin, authAttr!.Roles);
    }

    [Theory]
    [InlineData(nameof(RecommendationHub.Ping))]
    [InlineData(nameof(RecommendationHub.RequestRecommendationsRefresh))]
    [InlineData(nameof(RecommendationHub.TrackInteraction))]
    [InlineData(nameof(RecommendationHub.GetTrendingBoats))]
    [InlineData(nameof(RecommendationHub.MonitorDealQuality))]
    [InlineData(nameof(RecommendationHub.StopMonitoringDealQuality))]
    public void CallerScopedMethod_RemainsAndCarriesNoRoleGate(string methodName)
    {
        var method = typeof(RecommendationHub).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is not null, $"RecommendationHub.{methodName} not found (public instance method)");
        Assert.Null(method!.GetCustomAttribute<AuthorizeAttribute>());
    }
}

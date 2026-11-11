using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SailNexus.Hubs;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// S16 / FIND-002 guard for <see cref="PriceUpdateHub"/>: the hub exposes no
/// client-invokable send / broadcast / notify method at all.
///
/// The earlier fix slice gated the ten fan-out methods with
/// <c>[Authorize(Roles = AdminOrSuperAdmin)]</c>; S16 deletes them, because no
/// client (SPA or Python worker) ever invoked them and server-side pushes go
/// through <c>IHubContext&lt;PriceUpdateHub&gt;</c>. SignalR only dispatches
/// public instance methods, so absence here is absence on the wire —
/// <see cref="HubClientBroadcastWireTests"/> proves the same over a real connection.
/// </summary>
[Trait("Category", "Unit")]
public class PriceUpdateHubAuthorizationTests
{
    [Theory]
    [InlineData("SendPriceUpdateToBoat")]
    [InlineData("SendMarketTrendUpdate")]
    [InlineData("BroadcastPriceUpdate")]
    [InlineData("BroadcastMarketTrendUpdate")]
    [InlineData("NotifyPriceChange")]
    [InlineData("NotifyMarketTrend")]
    [InlineData("BroadcastMarketAlert")]
    [InlineData("NotifyPriceRangeAlert")]
    [InlineData("NotifyLocationPriceAlert")]
    [InlineData("ProcessBatchPriceUpdates")]
    public void FormerBroadcastMethod_IsNotClientInvokable(string methodName)
    {
        var method = typeof(PriceUpdateHub).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is null, $"PriceUpdateHub.{methodName} must not be a public hub method (FIND-002)");
    }

    [Theory]
    [InlineData(nameof(PriceUpdateHub.Ping))]
    [InlineData(nameof(PriceUpdateHub.JoinBoatGroup))]
    [InlineData(nameof(PriceUpdateHub.LeaveBoatGroup))]
    [InlineData(nameof(PriceUpdateHub.JoinMarketCategoryGroup))]
    [InlineData(nameof(PriceUpdateHub.JoinPriceRangeGroup))]
    [InlineData(nameof(PriceUpdateHub.JoinLocationPriceGroup))]
    public void SelfServiceMethod_RemainsAndCarriesNoRoleGate(string methodName)
    {
        var method = typeof(PriceUpdateHub).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance);
        Assert.True(method is not null, $"PriceUpdateHub.{methodName} not found (public instance method)");
        // Only the class-level [Authorize] applies; these act on the caller's own connection.
        Assert.Null(method!.GetCustomAttribute<AuthorizeAttribute>());
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SailNexus.Hubs;

/// <summary>
/// Subscription surface for real-time price updates. Clients may only manage
/// their own connection's group membership (boat, market category, price range,
/// location); this hub exposes NO client-invokable send/broadcast methods.
///
/// FIND-002 / S16: every price, market-trend and alert push originates on the
/// server through <c>IHubContext&lt;PriceUpdateHub&gt;</c> — a connected client
/// can never fan a forged payload out to other users.
/// </summary>
[Authorize]
public class PriceUpdateHub : Hub
{
    private readonly ILogger<PriceUpdateHub> _logger;

    public PriceUpdateHub(ILogger<PriceUpdateHub> logger)
    {
        _logger = logger;
    }

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    public async Task JoinBoatGroup(int boatId)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Boat_{boatId}");
            _logger.LogDebug("Connection {ConnectionId} joined boat group {BoatId}", Context.ConnectionId, boatId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinBoatGroup cancelled for boat {BoatId}", boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to boat group {BoatId}", boatId);
        }
    }

    public async Task LeaveBoatGroup(int boatId)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Boat_{boatId}");
            _logger.LogDebug("Connection {ConnectionId} left boat group {BoatId}", Context.ConnectionId, boatId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveBoatGroup cancelled for boat {BoatId}", boatId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from boat group {BoatId}", boatId);
        }
    }

    public async Task JoinMarketCategoryGroup(string category)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Market_{category}");
            _logger.LogDebug("Connection {ConnectionId} joined market category group {Category}", Context.ConnectionId, category);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinMarketCategoryGroup cancelled for category {Category}", category);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to market category group {Category}", category);
        }
    }

    public async Task LeaveMarketCategoryGroup(string category)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Market_{category}");
            _logger.LogDebug("Connection {ConnectionId} left market category group {Category}", Context.ConnectionId, category);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveMarketCategoryGroup cancelled for category {Category}", category);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from market category group {Category}", category);
        }
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation(
            "SignalR hub connect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(PriceUpdateHub), Context.ConnectionId, userId ?? "(anonymous)");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (exception != null)
        {
            _logger.LogWarning(exception,
                "SignalR hub disconnect (with error): hub={HubName} connectionId={ConnectionId} userId={UserId}",
                nameof(PriceUpdateHub), Context.ConnectionId, userId ?? "(anonymous)");
        }
        else
        {
            _logger.LogInformation(
                "SignalR hub disconnect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
                nameof(PriceUpdateHub), Context.ConnectionId, userId ?? "(anonymous)");
        }
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinPriceRangeGroup(decimal minPrice, decimal maxPrice)
    {
        try
        {
            var groupName = $"PriceRange_{minPrice}_{maxPrice}";
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
            _logger.LogDebug("Connection {ConnectionId} joined price range group {GroupName}", Context.ConnectionId, groupName);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinPriceRangeGroup cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to price range group");
        }
    }

    public async Task LeavePriceRangeGroup(decimal minPrice, decimal maxPrice)
    {
        try
        {
            var groupName = $"PriceRange_{minPrice}_{maxPrice}";
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
            _logger.LogDebug("Connection {ConnectionId} left price range group {GroupName}", Context.ConnectionId, groupName);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeavePriceRangeGroup cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from price range group");
        }
    }

    public async Task JoinLocationPriceGroup(string location)
    {
        try
        {
            if (!string.IsNullOrEmpty(location))
            {
                var groupName = $"Location_{location}";
                await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
                _logger.LogDebug("Connection {ConnectionId} joined location price group {GroupName}", Context.ConnectionId, groupName);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinLocationPriceGroup cancelled for {Location}", location);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to location price group {Location}", location);
        }
    }

    public async Task LeaveLocationPriceGroup(string location)
    {
        try
        {
            if (!string.IsNullOrEmpty(location))
            {
                var groupName = $"Location_{location}";
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
                _logger.LogDebug("Connection {ConnectionId} left location price group {GroupName}", Context.ConnectionId, groupName);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveLocationPriceGroup cancelled for {Location}", location);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from location price group {Location}", location);
        }
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace SailNexus.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected string? GetCurrentUserId()
        => User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value;

    protected string GetRequiredCurrentUserId()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            throw new UnauthorizedAccessException("User ID not found in claims");
        return userId;
    }

    protected string GetClientIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

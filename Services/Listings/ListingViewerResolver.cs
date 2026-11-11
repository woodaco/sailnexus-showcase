using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Listings;

/// <summary>S22 (FIND-085): turns the request principal into a <see cref="ListingViewer"/>.</summary>
public interface IListingViewerResolver
{
    Task<ListingViewer> ResolveAsync(ClaimsPrincipal? principal, CancellationToken ct = default);
}

/// <summary>
/// Read-only resolution: moderator from the role claims, owner from the domain <c>Users</c> row
/// whose <c>AspNetUserId</c> is the token subject. Never creates a domain user.
/// </summary>
public sealed class ListingViewerResolver : IListingViewerResolver
{
    private readonly SailboatNexusContext _context;

    public ListingViewerResolver(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<ListingViewer> ResolveAsync(ClaimsPrincipal? principal, CancellationToken ct = default)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return ListingViewer.Anonymous;
        }

        var isModerator = ListingVisibility.ModeratorRoles.Any(principal.IsInRole);

        var subject = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value;
        int? domainUserId = null;
        if (!string.IsNullOrEmpty(subject))
        {
            domainUserId = await _context.Users
                .AsNoTracking()
                .Where(u => u.AspNetUserId == subject)
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync(ct);
        }

        return new ListingViewer(domainUserId, isModerator);
    }
}

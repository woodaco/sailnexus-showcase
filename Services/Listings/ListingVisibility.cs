using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Listings;

/// <summary>
/// S22 (FIND-085): who is reading a listing. <see cref="Anonymous"/> is also the viewer every
/// list/search surface uses, so the public catalogue is the same for every caller.
/// </summary>
/// <param name="DomainUserId">The caller's domain <c>Users.Id</c> (the id stored in
/// <see cref="BoatListing.SubmittedByUserId"/>), or null when anonymous / unknown.</param>
/// <param name="IsModerator">Admin, SuperAdmin or Moderator: may read every submission state.</param>
public sealed record ListingViewer(int? DomainUserId, bool IsModerator)
{
    public static ListingViewer Anonymous { get; } = new(null, false);
}

/// <summary>
/// S22 (FIND-085): the one visibility specification for boat listings. Approved listings are
/// public; a Pending or Rejected user submission is visible only to its submitter and to
/// moderators. Detail reads apply <see cref="VisibleTo(ListingViewer)"/> with the caller;
/// search and list surfaces apply it with <see cref="ListingViewer.Anonymous"/>
/// (<see cref="Public"/>), so a non-approved row never appears in a result list for anyone.
/// </summary>
public static class ListingVisibility
{
    /// <summary>The only <see cref="BoatListing.SubmissionStatus"/> that is public. Scraped rows default to it.</summary>
    public const string ApprovedStatus = "Approved";

    /// <summary>Roles that may read listings in every submission state.</summary>
    public static IReadOnlyList<string> ModeratorRoles { get; } =
        new[] { RoleNames.Admin, RoleNames.SuperAdmin, RoleNames.Moderator };

    /// <summary>Approved listings only — what anonymous callers and every list surface see.</summary>
    public static Expression<Func<BoatListing, bool>> Public { get; } =
        l => l.SubmissionStatus == ApprovedStatus;

    private static readonly Func<BoatListing, bool> PublicCompiled = Public.Compile();

    /// <summary>Approved listings, plus the viewer's own submissions, plus everything for moderators.</summary>
    public static Expression<Func<BoatListing, bool>> VisibleTo(ListingViewer viewer)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        if (viewer.IsModerator)
        {
            return _ => true;
        }

        if (viewer.DomainUserId is int ownerId)
        {
            return l => l.SubmissionStatus == ApprovedStatus || l.SubmittedByUserId == ownerId;
        }

        return Public;
    }

    /// <summary>Applies <see cref="VisibleTo(ListingViewer)"/> to a query.</summary>
    public static IQueryable<BoatListing> VisibleTo(this IQueryable<BoatListing> query, ListingViewer viewer)
        => query.Where(VisibleTo(viewer));

    /// <summary>Applies <see cref="Public"/> to a query.</summary>
    public static IQueryable<BoatListing> PubliclyVisible(this IQueryable<BoatListing> query)
        => query.Where(Public);

    /// <summary>
    /// The subset of <paramref name="ids"/> that are public listings. For ids that come from
    /// outside the database (e.g. semantic search hits), which is not trusted for visibility.
    /// </summary>
    public static async Task<HashSet<int>> PublicIdsAmongAsync(
        this IQueryable<BoatListing> listings, IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new HashSet<int>();
        }

        var publicIds = await listings
            .AsNoTracking()
            .Where(l => idList.Contains(l.Id))
            .PubliclyVisible()
            .Select(l => l.Id)
            .ToListAsync(ct);
        return publicIds.ToHashSet();
    }

    /// <summary>In-memory form of <see cref="VisibleTo(ListingViewer)"/> for an already-loaded row.</summary>
    public static bool IsVisibleTo(BoatListing listing, ListingViewer viewer)
    {
        ArgumentNullException.ThrowIfNull(listing);
        ArgumentNullException.ThrowIfNull(viewer);
        if (viewer.IsModerator || PublicCompiled(listing))
        {
            return true;
        }

        return viewer.DomainUserId is int ownerId && listing.SubmittedByUserId == ownerId;
    }
}

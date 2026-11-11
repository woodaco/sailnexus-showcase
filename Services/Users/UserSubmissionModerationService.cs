using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Hubs;
using SailNexus.Models;
using SailNexus.Services.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// Admin moderation actions on user-submitted listings and boat
/// models: pending queue + single approve / reject (also exercised by
/// the bulk-moderation controller endpoints, one row at a time inside
/// the controller loop). Narrow implementation of
/// <see cref="IUserSubmissionModerationService"/> — one of the four
/// services that replaced the <c>UserSubmissionService</c> god-class
/// (T-0688 Wave D). Owns the email + SignalR notification fan-out on
/// state change.
/// </summary>
public class UserSubmissionModerationService : IUserSubmissionModerationService
{
    private readonly SailboatNexusContext _context;
    private readonly ITransactionalEmailService _notificationService;
    private readonly IHubContext<NotificationHub> _notificationHubContext;
    private readonly ILogger<UserSubmissionModerationService> _logger;

    public UserSubmissionModerationService(
        SailboatNexusContext context,
        ITransactionalEmailService notificationService,
        IHubContext<NotificationHub> notificationHubContext,
        ILogger<UserSubmissionModerationService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _notificationHubContext = notificationHubContext;
        _logger = logger;
    }

    public async Task<bool> ApproveSubmissionAsync(int entityId, bool isListing, int adminUserId, string? notes = null)
    {
        User? submitter = null;
        string title = "";

        if (isListing)
        {
            var listing = await _context.BoatListings.FindAsync(entityId);
            if (listing == null || listing.SubmissionStatus != "Pending")
            {
                return false;
            }

            listing.SubmissionStatus = "Approved";
            listing.ApprovedDate = DateTime.UtcNow;
            listing.ApprovedByUserId = adminUserId;
            listing.ModerationNotes = notes;
            listing.IsActive = true;
            title = listing.Title ?? $"{listing.Make} {listing.Model}";

            if (listing.SubmittedByUserId.HasValue)
            {
                submitter = await _context.Users.FindAsync(listing.SubmittedByUserId.Value);
                if (submitter != null)
                {
                    submitter.ApprovedSubmissionCount++;
                }
            }
        }
        else
        {
            var boat = await _context.Boats.FindAsync(entityId);
            if (boat == null || boat.SubmissionStatus != "Pending")
            {
                return false;
            }

            boat.SubmissionStatus = "Approved";
            boat.ApprovedDate = DateTime.UtcNow;
            boat.ApprovedByUserId = adminUserId;
            boat.IsActive = true;
            title = $"{boat.Make} {boat.Model}";

            if (boat.SubmittedByUserId.HasValue)
            {
                submitter = await _context.Users.FindAsync(boat.SubmittedByUserId.Value);
                if (submitter != null)
                {
                    submitter.ApprovedSubmissionCount++;
                }
            }
        }

        await _context.SaveChangesAsync();

        if (submitter != null && !string.IsNullOrEmpty(submitter.Email))
        {
            try
            {
                var userName = $"{submitter.FirstName} {submitter.LastName}".Trim();
                if (string.IsNullOrEmpty(userName)) userName = submitter.DisplayName ?? "Sailor";

                await _notificationService.SendSubmissionApprovedNotificationAsync(
                    submitter.Email,
                    userName,
                    isListing ? "Listing" : "Boat Model",
                    title,
                    entityId
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send approval notification for {Type} {Id}", isListing ? "listing" : "boat", entityId);
            }

            // Send real-time in-app notification via SignalR
            try
            {
                var submissionType = isListing ? "listing" : "boat model";
                var actionUrl = isListing ? $"/app/boat-listings/{entityId}" : $"/app/boats/{entityId}";
                await _notificationHubContext.Clients.Group($"User_{submitter.AspNetUserId}")
                    .SendAsync(SignalRMethods.Notification.ReceiveNotification, new
                    {
                        type = "submission_status",
                        title = "Submission Approved!",
                        message = $"Your {submissionType} \"{title}\" has been approved and is now live.",
                        actionUrl,
                        entityId,
                        isListing,
                        status = "Approved"
                    });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send SignalR approval notification for {Type} {Id}", isListing ? "listing" : "boat", entityId);
            }
        }

        return true;
    }

    public async Task<bool> RejectSubmissionAsync(int entityId, bool isListing, int adminUserId, string notes)
    {
        User? submitter = null;
        string title = "";

        if (isListing)
        {
            var listing = await _context.BoatListings.FindAsync(entityId);
            if (listing == null || listing.SubmissionStatus != "Pending")
            {
                return false;
            }

            listing.SubmissionStatus = "Rejected";
            listing.ApprovedDate = DateTime.UtcNow;
            listing.ApprovedByUserId = adminUserId;
            listing.ModerationNotes = notes;
            listing.IsActive = false;
            title = listing.Title ?? $"{listing.Make} {listing.Model}";

            if (listing.SubmittedByUserId.HasValue)
            {
                submitter = await _context.Users.FindAsync(listing.SubmittedByUserId.Value);
            }
        }
        else
        {
            var boat = await _context.Boats.FindAsync(entityId);
            if (boat == null || boat.SubmissionStatus != "Pending")
            {
                return false;
            }

            boat.SubmissionStatus = "Rejected";
            boat.ApprovedDate = DateTime.UtcNow;
            boat.ApprovedByUserId = adminUserId;
            boat.ModerationNotes = notes;
            boat.IsActive = false;
            title = $"{boat.Make} {boat.Model}";

            if (boat.SubmittedByUserId.HasValue)
            {
                submitter = await _context.Users.FindAsync(boat.SubmittedByUserId.Value);
            }
        }

        await _context.SaveChangesAsync();

        if (submitter != null && !string.IsNullOrEmpty(submitter.Email))
        {
            try
            {
                var userName = $"{submitter.FirstName} {submitter.LastName}".Trim();
                if (string.IsNullOrEmpty(userName)) userName = submitter.DisplayName ?? "Sailor";

                await _notificationService.SendSubmissionRejectedNotificationAsync(
                    submitter.Email,
                    userName,
                    isListing ? "Listing" : "Boat Model",
                    title,
                    entityId,
                    notes
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send rejection notification for {Type} {Id}", isListing ? "listing" : "boat", entityId);
            }

            // Send real-time in-app notification via SignalR
            try
            {
                var submissionType = isListing ? "listing" : "boat model";
                await _notificationHubContext.Clients.Group($"User_{submitter.AspNetUserId}")
                    .SendAsync(SignalRMethods.Notification.ReceiveNotification, new
                    {
                        type = "submission_status",
                        title = "Submission Needs Updates",
                        message = $"Your {submissionType} \"{title}\" was not approved. Reason: {notes}",
                        actionUrl = "/app/my-submissions",
                        entityId,
                        isListing,
                        status = "Rejected",
                        moderationNotes = notes
                    });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send SignalR rejection notification for {Type} {Id}", isListing ? "listing" : "boat", entityId);
            }
        }

        return true;
    }

    public async Task<PagedResult<PendingSubmissionDto>> GetPendingSubmissionsAsync(int page = 1, int pageSize = 20, bool listingsOnly = false, bool? systemDiscoveredOnly = null)
    {
        // CRITICAL FIX: Don't use Include() with Select() projections - EF Core can't translate
        // navigation property expressions like "l.SubmittedByUser.DisplayName ?? l.SubmittedByUser.Email"
        // Instead, use subqueries that EF Core can translate to SQL.

        // systemDiscoveredOnly parameter:
        // - true: Only system-discovered content (scraped listings, enrichment boats)
        // - false: Only user-submitted content
        // - null: Include everything (current behavior)

        var listingsQueryBase = _context.BoatListings
            .Where(l => l.SubmissionStatus == "Pending" && !l.IsDeleted);

        // Apply systemDiscoveredOnly filter to listings
        if (systemDiscoveredOnly == true)
        {
            // System-discovered listings (scraped, not user-submitted)
            listingsQueryBase = listingsQueryBase.Where(l => !l.IsUserSubmitted);
        }
        else if (systemDiscoveredOnly == false)
        {
            // User-submitted listings only
            listingsQueryBase = listingsQueryBase.Where(l => l.IsUserSubmitted);
        }
        // If null, include all pending listings

        var listingsQuery = listingsQueryBase.Select(l => new PendingSubmissionDto
            {
                Type = "listing",
                Id = l.Id,
                Title = l.Title ?? (l.Make + " " + l.Model),
                Make = l.Make,
                Model = l.Model,
                // Use subquery for user lookup - EF Core can translate this to SQL
                SubmittedBy = l.IsUserSubmitted
                    ? (_context.Users
                        .Where(u => u.Id == l.SubmittedByUserId)
                        .Select(u => u.DisplayName ?? u.Email)
                        .FirstOrDefault() ?? "User")
                    : "System (Scraper)",
                SubmittedDate = l.FirstSeenDate,
                Price = l.Price,
                QualityScore = l.ConfidenceScore,
                SourceMatchId = null,
                HasDomCapture = false,
                SailboatDataUrl = l.SourceUrl,
                ConfidenceScore = l.ConfidenceScore,
                IsSystemDiscovered = !l.IsUserSubmitted
            });

        if (listingsOnly)
        {
            var listingsCount = await listingsQuery.CountAsync();
            var listingsItems = await listingsQuery
                .OrderBy(x => x.SubmittedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return new PagedResult<PendingSubmissionDto>
            {
                Items = listingsItems,
                TotalCount = listingsCount,
                Page = page,
                PageSize = pageSize
            };
        }

        // Build query for pending boats - use subquery for user and DomCapture lookup
        // Apply systemDiscoveredOnly filter if specified
        var boatsQueryBase = _context.Boats.Where(b => b.SubmissionStatus == "Pending");

        // Filter boats based on systemDiscoveredOnly parameter
        if (systemDiscoveredOnly == true)
        {
            // Only system-discovered boats (where IsUserSubmitted is false)
            boatsQueryBase = boatsQueryBase.Where(b => !b.IsUserSubmitted);
        }
        else if (systemDiscoveredOnly == false)
        {
            // Only user-submitted boats
            boatsQueryBase = boatsQueryBase.Where(b => b.IsUserSubmitted);
        }
        // If systemDiscoveredOnly is null, include all boats (no additional filter)

        var boatsQuery = boatsQueryBase.Select(b => new PendingSubmissionDto
            {
                Type = "boat",
                Id = b.Id,
                Title = b.Make + " " + b.Model,
                Make = b.Make,
                Model = b.Model,
                SubmittedBy = b.IsUserSubmitted
                    ? (_context.Users
                        .Where(u => u.Id == b.SubmittedByUserId)
                        .Select(u => u.DisplayName ?? u.Email)
                        .FirstOrDefault() ?? "User")
                    : "System (Enrichment)",
                SubmittedDate = b.CreatedDate,
                Price = null,
                QualityScore = b.DataQualityScore,
                SourceMatchId = b.SourceMatchId,
                // Use subquery for DomCapture check - EF Core can translate Any() to EXISTS
                HasDomCapture = b.SourceMatchId != null && _context.SailboatDataMatches
                    .Any(m => m.Id == b.SourceMatchId && m.DomCaptureId != null),
                SailboatDataUrl = b.SailboatDataUrl,
                ConfidenceScore = b.DataQualityScore,
                IsSystemDiscovered = !b.IsUserSubmitted
            });

        // Note: listingsQuery and boatsQuery are already filtered by systemDiscoveredOnly
        // so we can use the same combined pagination logic for all cases

        var listingsCount2 = await listingsQuery.CountAsync();
        var boatsCount2 = await boatsQuery.CountAsync();
        var totalCount = listingsCount2 + boatsCount2;

        // For combined pagination across two entity types, we need to fetch ordered IDs first
        // then load the actual DTOs for just the requested page
        var listingIds = await listingsQuery
            .OrderBy(x => x.SubmittedDate)
            .Select(x => new { x.Id, x.SubmittedDate, IsListing = true })
            .ToListAsync();

        var boatIds = await boatsQuery
            .OrderBy(x => x.SubmittedDate)
            .Select(x => new { x.Id, x.SubmittedDate, IsListing = false })
            .ToListAsync();

        // Merge and paginate in memory (only IDs + dates, very lightweight)
        var orderedIds = listingIds
            .Select(x => (x.Id, x.SubmittedDate, x.IsListing))
            .Concat(boatIds.Select(x => (x.Id, x.SubmittedDate, x.IsListing)))
            .OrderBy(x => x.SubmittedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Now fetch full DTOs for just the page
        var listingIdsForPage = orderedIds.Where(x => x.IsListing).Select(x => x.Id).ToList();
        var boatIdsForPage = orderedIds.Where(x => !x.IsListing).Select(x => x.Id).ToList();

        var pageListings = listingIdsForPage.Count > 0
            ? await listingsQuery.Where(x => listingIdsForPage.Contains(x.Id)).ToListAsync()
            : new List<PendingSubmissionDto>();

        var pageBoats = boatIdsForPage.Count > 0
            ? await boatsQuery.Where(x => boatIdsForPage.Contains(x.Id)).ToListAsync()
            : new List<PendingSubmissionDto>();

        // Reconstruct ordered page
        var items = orderedIds
            .Select(o => o.IsListing
                ? pageListings.First(l => l.Id == o.Id)
                : pageBoats.First(b => b.Id == o.Id))
            .ToList();

        return new PagedResult<PendingSubmissionDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}

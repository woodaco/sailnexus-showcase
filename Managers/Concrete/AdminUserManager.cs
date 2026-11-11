using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Concrete implementation of <see cref="IAdminUserManager"/>. Queries
/// <see cref="SailboatNexusContext"/> for activity/favorites/alerts and
/// falls back to the Identity <see cref="UserManager{ApplicationUser}"/>
/// for identity-owned fields (role, locked-out state, 2FA flags) when
/// building the paginated list DTOs.
/// </summary>
public class AdminUserManager : IAdminUserManager
{
    private readonly SailboatNexusContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMfaService _mfaService;
    private readonly ILogger<AdminUserManager> _logger;

    public AdminUserManager(
        SailboatNexusContext context,
        UserManager<ApplicationUser> userManager,
        IMfaService mfaService,
        ILogger<AdminUserManager> logger)
    {
        _context = context;
        _userManager = userManager;
        _mfaService = mfaService;
        _logger = logger;
    }

    public async Task<AdminUserActivityResponseDto> GetActivityAsync(
        string aspNetUserId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var userInternalId = await ResolveInternalUserIdAsync(aspNetUserId);
        if (userInternalId is null)
        {
            return new AdminUserActivityResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = 0
            };
        }

        var uid = userInternalId.Value;

        // Load each source as an in-memory projection. The volumes per
        // user are bounded (views + favorites + inquiries rarely break
        // a few thousand rows), so we pull scoped rows then merge. This
        // is simpler than a cross-set UNION query and respects EF
        // provider portability (InMemory for E2E).
        var views = await _context.UserBoatViews
            .Where(v => v.UserId == uid)
            .Select(v => new
            {
                v.Id,
                v.BoatListingId,
                Timestamp = v.ViewedAt,
                Listing = v.BoatListing
            })
            .ToListAsync(cancellationToken);

        var favorites = await _context.UserFavorites
            .Where(f => f.UserId == uid)
            .Include(f => f.BoatListing)
            .ToListAsync(cancellationToken);

        var brokerInquiries = await _context.BrokerInquiries
            .Where(b => b.UserId == uid)
            .Include(b => b.BoatListing)
            .ToListAsync(cancellationToken);

        var showingRequests = await _context.ShowingRequests
            .Where(s => s.UserId == uid)
            .Include(s => s.BoatListing)
            .ToListAsync(cancellationToken);

        var financingInquiries = await _context.FinancingInquiries
            .Where(f => f.UserId == uid)
            .Include(f => f.BoatListing)
            .ToListAsync(cancellationToken);

        // Alert firings approximated via LastMatchedAt on the subscription
        // (the matcher updates this each time it generates a NotificationEvent).
        // A more faithful source would be a NotificationEvent table, but
        // using LastMatchedAt keeps the pager consistent with the rest of
        // the cached aggregates on the subscription row.
        var alertRecords = await _context.AlertSubscriptions
            .Where(a => a.UserId == uid && a.LastMatchedAt != null)
            .ToListAsync(cancellationToken);

        var merged = new List<AdminUserActivityEntryDto>(
            capacity: views.Count + favorites.Count + brokerInquiries.Count
                      + showingRequests.Count + financingInquiries.Count + alertRecords.Count);

        foreach (var v in views)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "View",
                Timestamp = v.Timestamp,
                ActivityId = v.Id,
                BoatListingId = v.BoatListingId,
                Summary = $"Viewed {BoatLabel(v.Listing)}"
            });
        }

        foreach (var f in favorites)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "Favorite",
                Timestamp = f.CreatedDate,
                ActivityId = f.Id,
                BoatListingId = f.BoatListingId,
                Summary = $"Favorited {BoatLabel(f.BoatListing)}"
            });
        }

        foreach (var b in brokerInquiries)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "BrokerInquiry",
                Timestamp = b.SentDate,
                ActivityId = b.Id,
                BoatListingId = b.BoatListingId,
                Summary = $"Contacted broker about {BoatLabel(b.BoatListing)}"
            });
        }

        foreach (var s in showingRequests)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "ShowingRequest",
                Timestamp = s.RequestDate,
                ActivityId = s.Id,
                BoatListingId = s.BoatListingId,
                Summary = $"Requested showing of {BoatLabel(s.BoatListing)}"
            });
        }

        foreach (var f in financingInquiries)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "FinancingInquiry",
                Timestamp = f.RequestDate,
                ActivityId = f.Id,
                BoatListingId = f.BoatListingId,
                Summary = $"Applied for financing on {BoatLabel(f.BoatListing)}"
            });
        }

        foreach (var a in alertRecords)
        {
            merged.Add(new AdminUserActivityEntryDto
            {
                EventType = "AlertFired",
                Timestamp = a.LastMatchedAt!.Value,
                ActivityId = a.Id,
                AlertSubscriptionId = a.Id,
                Summary = $"Alert fired: {a.Name ?? a.Kind.ToString()}"
            });
        }

        var total = merged.Count;
        var items = merged
            .OrderByDescending(e => e.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new AdminUserActivityResponseDto
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<AdminUserFavoritesResponseDto> GetFavoritesAsync(
        string aspNetUserId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var userInternalId = await ResolveInternalUserIdAsync(aspNetUserId);
        if (userInternalId is null)
        {
            return new AdminUserFavoritesResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = 0
            };
        }

        var uid = userInternalId.Value;

        var baseQuery = _context.UserFavorites
            .Where(f => f.UserId == uid)
            .Include(f => f.BoatListing);

        var total = await baseQuery.CountAsync(cancellationToken);

        var rows = await baseQuery
            .OrderByDescending(f => f.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(f => new AdminUserFavoriteDto
        {
            FavoriteId = f.Id,
            BoatListingId = f.BoatListingId,
            Make = f.BoatListing?.Make,
            Model = f.BoatListing?.Model,
            Year = f.BoatListing?.Year,
            Price = f.BoatListing?.Price ?? 0m,
            ThumbnailUrl = PickThumbnail(f.BoatListing),
            Status = f.Status.ToString(),
            CreatedDate = f.CreatedDate,
            Notes = f.Notes
        }).ToList();

        return new AdminUserFavoritesResponseDto
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<List<AdminUserAlertDto>> GetAlertsAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        var userInternalId = await ResolveInternalUserIdAsync(aspNetUserId);
        if (userInternalId is null)
        {
            return new List<AdminUserAlertDto>();
        }

        var uid = userInternalId.Value;

        var subs = await _context.AlertSubscriptions
            .Where(a => a.UserId == uid)
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync(cancellationToken);

        return subs.Select(MapAlertToDto).ToList();
    }

    public async Task<PaginatedUsersDto> GetPaginatedUsersAsync(
        int page,
        int pageSize,
        string sort,
        string order,
        string? role,
        bool? active,
        bool? hasAlerts,
        string? search, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        // Load identity users once. Ordering/paging is applied in memory
        // because we need role/lockout/2FA joins that span both contexts.
        // IdentityContext (via UserManager.Users) is the source of truth
        // for the admin user grid — see T-0462. The SailboatNexus business
        // User table only contributes profile fields and may be sparser
        // than Identity (a sync race or partial seed can leave Identity
        // users without a matching profile row); those users must still
        // show in the grid with empty profile fields rather than 500ing
        // the whole listing.
        var identityUsers = await _userManager.Users.ToListAsync(cancellationToken);

        var aspNetUserIds = identityUsers.Select(u => u.Id).ToList();
        var profiles = await _context.Users
            .Where(u => aspNetUserIds.Contains(u.AspNetUserId))
            .ToListAsync(cancellationToken);

        // Defensive: filter empty/null AspNetUserId and collapse duplicate
        // keys (the column is Required + unique-indexed, but legacy data
        // can violate that — ToDictionary would throw).
        var profilesByAspNet = profiles
            .Where(p => !string.IsNullOrEmpty(p.AspNetUserId))
            .GroupBy(p => p.AspNetUserId)
            .ToDictionary(g => g.Key, g => g.First());

        // Precompute per-user HasAlerts so the filter is cheap.
        var alertUserIds = await _context.AlertSubscriptions
            .Where(a => a.IsActive)
            .Select(a => a.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var profileIdsWithAlerts = new HashSet<int>(alertUserIds);

        var assembled = new List<UserDto>(identityUsers.Count);
        foreach (var iu in identityUsers)
        {
            profilesByAspNet.TryGetValue(iu.Id, out var profile);

            var roles = new List<string>();
            bool isLockedOut = false;
            SailNexus.Models.Security.MfaStatusResponse? mfa = null;

            try
            {
                roles = (await _userManager.GetRolesAsync(iu)).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to load roles for user {UserId} during admin listing; using empty list",
                    iu.Id);
            }

            try
            {
                isLockedOut = await _userManager.IsLockedOutAsync(iu);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to evaluate lockout for user {UserId} during admin listing; assuming not locked",
                    iu.Id);
            }

            try
            {
                mfa = await _mfaService.GetMfaStatusAsync(iu.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to load MFA status for user {UserId} during admin listing; reporting disabled",
                    iu.Id);
            }

            string status = "Active";
            if (isLockedOut || !iu.IsActive)
                status = "Disabled";
            else if (!iu.EmailConfirmed)
                status = "Pending";

            assembled.Add(new UserDto
            {
                Id = iu.Id,
                Email = iu.Email ?? "",
                FirstName = profile?.FirstName ?? "",
                LastName = profile?.LastName ?? "",
                Avatar = profile?.ProfileImageUrl,
                CreatedDate = profile?.CreatedDate ?? iu.CreatedAt,
                LastLoginDate = iu.LastLoginDate,
                EmailAlerts = profile?.EmailAlerts ?? true,
                SMSAlerts = profile?.SMSAlerts ?? false,
                PushNotifications = profile?.PushNotifications ?? true,
                Roles = roles,
                Status = status,
                IsActive = iu.IsActive,
                TwoFactorEnabled = mfa?.IsEnabled ?? false,
                TwoFactorEnabledAt = mfa?.EnabledAt,
                TwoFactorLastUsedAt = mfa?.LastUsedAt
            });
        }

        IEnumerable<UserDto> filtered = assembled;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(u =>
                (u.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (u.FirstName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (u.LastName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (!string.IsNullOrWhiteSpace(role) &&
            !string.Equals(role, "all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(u => u.Roles.Contains(role, StringComparer.OrdinalIgnoreCase));
        }

        if (active.HasValue)
        {
            filtered = filtered.Where(u => u.IsActive == active.Value);
        }

        if (hasAlerts.HasValue)
        {
            var profileIdByAspNet = profiles.ToDictionary(p => p.AspNetUserId, p => p.Id);
            filtered = filtered.Where(u =>
            {
                if (!profileIdByAspNet.TryGetValue(u.Id, out var pid))
                    return hasAlerts.Value == false;
                return profileIdsWithAlerts.Contains(pid) == hasAlerts.Value;
            });
        }

        var sortKey = (sort ?? "createdAt").ToLowerInvariant();
        var descending = string.Equals(order, "desc", StringComparison.OrdinalIgnoreCase);

        filtered = sortKey switch
        {
            "name" => descending
                ? filtered.OrderByDescending(u => u.LastName).ThenByDescending(u => u.FirstName)
                : filtered.OrderBy(u => u.LastName).ThenBy(u => u.FirstName),
            "email" => descending
                ? filtered.OrderByDescending(u => u.Email)
                : filtered.OrderBy(u => u.Email),
            "lastlogin" => descending
                ? filtered.OrderByDescending(u => u.LastLoginDate)
                : filtered.OrderBy(u => u.LastLoginDate),
            "status" => descending
                ? filtered.OrderByDescending(u => u.Status)
                : filtered.OrderBy(u => u.Status),
            _ => descending
                ? filtered.OrderByDescending(u => u.CreatedDate)
                : filtered.OrderBy(u => u.CreatedDate)
        };

        var materialized = filtered.ToList();
        var total = materialized.Count;
        var items = materialized
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PaginatedUsersDto
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    // Helpers

    private async Task<int?> ResolveInternalUserIdAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
            return null;

        var profile = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, cancellationToken);

        return profile?.Id;
    }

    private static string BoatLabel(SailNexus.Models.Listings.BoatListing? listing)
    {
        if (listing is null) return "a boat listing";
        var year = listing.Year?.ToString() ?? "";
        var make = listing.Make ?? "";
        var model = listing.Model ?? "";
        var title = string.Join(" ", new[] { year, make, model }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (string.IsNullOrWhiteSpace(title)) title = $"listing #{listing.Id}";

        if (listing.Price > 0)
        {
            var priceStr = listing.Price >= 1000
                ? $"${listing.Price / 1000m:0.#}k"
                : $"${listing.Price:0}";
            return $"{title} — {priceStr}";
        }
        return title;
    }

    private static string? PickThumbnail(SailNexus.Models.Listings.BoatListing? listing)
        => listing?.MainImageUrl;

    private AdminUserAlertDto MapAlertToDto(AlertSubscription a)
    {
        string status;
        if (!string.IsNullOrEmpty(a.SeedStatus) && a.SeedStatus == "seed-pending")
            status = "Seed-Pending";
        else if (!a.IsActive)
            status = "Inactive";
        else if (a.PausedUntil.HasValue && a.PausedUntil.Value > DateTime.UtcNow)
            status = "Paused";
        else
            status = "Active";

        return new AdminUserAlertDto
        {
            Id = a.Id,
            Kind = a.Kind,
            KindLabel = HumanizeKind(a.Kind),
            Name = a.Name,
            Description = a.Description,
            IsActive = a.IsActive,
            RequiresProTier = a.RequiresProTier,
            PausedUntil = a.PausedUntil,
            Status = status,
            CriteriaSummary = SummarizeCriteria(a.Kind, a.CriteriaJson),
            CriteriaJson = a.CriteriaJson,
            LastMatchedAt = a.LastMatchedAt,
            MatchCount = a.MatchCount,
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt
        };
    }

    private static string HumanizeKind(AlertSubscriptionKind kind) => kind switch
    {
        AlertSubscriptionKind.System => "System",
        AlertSubscriptionKind.BoatWatch => "Boat watch",
        AlertSubscriptionKind.SavedSearchWatch => "Saved-search watch",
        AlertSubscriptionKind.SimilarBoatWatch => "Similar boats",
        AlertSubscriptionKind.DealWatch => "Deal watch",
        AlertSubscriptionKind.MarketWatch => "Market watch",
        AlertSubscriptionKind.DreamBoatWatch => "Dream boat",
        _ => kind.ToString()
    };

    private string SummarizeCriteria(AlertSubscriptionKind kind, string criteriaJson)
    {
        if (string.IsNullOrWhiteSpace(criteriaJson) || criteriaJson == "{}")
            return HumanizeKind(kind);

        try
        {
            using var doc = JsonDocument.Parse(criteriaJson);
            var root = doc.RootElement;

            var parts = new List<string>();

            if (root.TryGetProperty("boatListingId", out var bid) && bid.ValueKind == JsonValueKind.Number)
                parts.Add($"listing #{bid.GetInt32()}");
            if (root.TryGetProperty("savedSearchId", out var ssid) && ssid.ValueKind == JsonValueKind.Number)
                parts.Add($"saved search #{ssid.GetInt32()}");
            if (root.TryGetProperty("minPrice", out var minP) && minP.ValueKind == JsonValueKind.Number)
                parts.Add($"min ${minP.GetDecimal():0}");
            if (root.TryGetProperty("maxPrice", out var maxP) && maxP.ValueKind == JsonValueKind.Number)
                parts.Add($"max ${maxP.GetDecimal():0}");
            if (root.TryGetProperty("dropPercent", out var dp) && dp.ValueKind == JsonValueKind.Number)
                parts.Add($"{dp.GetDecimal():0}% drop");
            if (root.TryGetProperty("thresholdPercent", out var tp) && tp.ValueKind == JsonValueKind.Number)
                parts.Add($"{tp.GetDecimal():0}% threshold");

            if (parts.Count == 0)
                return HumanizeKind(kind);

            return $"{HumanizeKind(kind)}: {string.Join(", ", parts)}";
        }
        catch (JsonException ex)
        {
            _logger.LogDebug(ex, "Failed to parse alert criteria JSON for kind {Kind}", kind);
            return HumanizeKind(kind);
        }
    }
}

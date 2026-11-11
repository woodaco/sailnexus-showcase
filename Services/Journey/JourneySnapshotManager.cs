using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Journey;
using SailNexus.Services.Users;

namespace SailNexus.Services.Journey;

/// <summary>
/// Anonymized, point-in-time voyage snapshots. Public URL consumers can see
/// only the curated payload — no email, phone, raw search queries, or internal
/// ids that would leak user identity.
/// </summary>
public class JourneySnapshotManager : IJourneySnapshotManager
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromDays(90);
    private const int MaxSignificantEventsInSnapshot = 60;
    private const int MaxBoatsInSnapshot = 12;

    private static readonly SemaphoreSlim InMemoryBumpLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly SailboatNexusContext _context;
    private readonly IJourneyManager _journeyManager;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly ILogger<JourneySnapshotManager> _logger;

    public JourneySnapshotManager(
        SailboatNexusContext context,
        IJourneyManager journeyManager,
        IAccountAccessPolicy accountAccess,
        ILogger<JourneySnapshotManager> logger)
    {
        _context = context;
        _journeyManager = journeyManager;
        _accountAccess = accountAccess;
        _logger = logger;
    }

    public async Task<VoyageShareResponse> CreateAsync(
        string aspNetUserId,
        string? displayName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
        {
            throw new ArgumentException("aspNetUserId is required", nameof(aspNetUserId));
        }

        var summary = await _journeyManager.GetSummaryAsync(aspNetUserId, ct);
        var payload = BuildPayload(summary, displayName);

        var token = GenerateToken();
        var snapshot = new VoyageSnapshot
        {
            Token = token,
            AspNetUserId = aspNetUserId,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow + DefaultTtl,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
        };

        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            using var tx = await _context.Database.BeginTransactionAsync(ct);
            try
            {
                _context.VoyageSnapshots.Add(snapshot);
                await _context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });

        _logger.LogInformation("Voyage snapshot created: {Token} for user {User}", token, aspNetUserId);
        return new VoyageShareResponse
        {
            Token = token,
            PublicUrl = $"/voyage/public/{token}",
            ExpiresAt = snapshot.ExpiresAt,
        };
    }

    public async Task<VoyageSnapshotPayload?> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        // AsNoTracking — read-only path; the counter bump below uses a separate
        // atomic UPDATE so we never write through the change tracker on the
        // anonymous read endpoint.
        var snapshot = await _context.VoyageSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Token == token, ct);
        if (snapshot is null) return null;
        if (snapshot.ExpiresAt < DateTime.UtcNow) return null;

        // S20 / FIND-080: a deactivated or deleted owner's share links stop serving
        // (404), by the same account-state truth as sign-in. A failed-attempt
        // lockout does not hide them.
        var ownerAccess = await _accountAccess.CanSignInAsync(snapshot.AspNetUserId, AccountAccessPurpose.ContinueSession, ct);
        if (ownerAccess != AccountAccess.Allowed) return null;

        // W1-14: atomic single-statement increment. Eliminates the write-skew
        // race two concurrent GETs hit with the prior `snapshot.ViewCount++;
        // SaveChangesAsync`. Best-effort: failures don't block the read.
        try
        {
            if (_context.Database.IsInMemory())
            {
                // No ExecuteUpdate translation on the in-memory provider; the
                // tracked path is only ever taken by tests. Serialised so the
                // read-modify-write keeps the per-read guarantee the atomic
                // UPDATE gives on a real database.
                await InMemoryBumpLock.WaitAsync(ct);
                try
                {
                    var tracked = await _context.VoyageSnapshots.FirstOrDefaultAsync(s => s.Token == token, ct);
                    if (tracked is not null)
                    {
                        tracked.ViewCount++;
                        await _context.SaveChangesAsync(ct);
                    }
                }
                finally
                {
                    InMemoryBumpLock.Release();
                }
            }
            else
            {
                await _context.VoyageSnapshots
                    .Where(s => s.Token == token)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.ViewCount, s => s.ViewCount + 1), ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "View-count bump skipped for snapshot {Token}", token);
        }

        try
        {
            return JsonSerializer.Deserialize<VoyageSnapshotPayload>(snapshot.PayloadJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Malformed snapshot payload for token {Token}", token);
            return null;
        }
    }

    public async Task<bool> RevokeAsync(string aspNetUserId, string token, CancellationToken ct = default)
    {
        var snapshot = await _context.VoyageSnapshots
            .FirstOrDefaultAsync(s => s.Token == token && s.AspNetUserId == aspNetUserId, ct);
        if (snapshot is null) return false;
        _context.VoyageSnapshots.Remove(snapshot);
        await _context.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Builds the anonymous payload. S22 (FIND-086): no free text written by a collector reaches
    /// it — event titles/subtitles come from <see cref="VoyageSnapshotPublicText"/> and boat
    /// labels from structured fields only.
    /// </summary>
    internal static VoyageSnapshotPayload BuildPayload(JourneySummary summary, string? displayName)
    {
        var payload = new VoyageSnapshotPayload
        {
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
            PublishedAt = DateTime.UtcNow,
            CurrentStage = summary.CurrentStage,
            CurrentStageName = summary.Stages.FirstOrDefault(s => s.Code == summary.CurrentStage)?.Name
                ?? summary.CurrentStage.ToString(),
            TotalEvents = summary.Insights?.TotalEvents ?? summary.Events.Count,
            PortsVisited = summary.Insights?.PortsVisited ?? 0,
            TotalNauticalMiles = summary.Insights?.TotalNauticalMiles ?? 0,
            DaysAtSea = summary.Insights?.DaysAtSea ?? 0,
            StoryParagraph = summary.Insights?.StoryParagraph,
            Stages = summary.Stages,
            Milestones = summary.Milestones,
            Callouts = summary.Callouts,
        };

        if (summary.Events.Count > 0)
        {
            var chrono = summary.Events.OrderBy(e => e.Timestamp).ToList();
            payload.VoyageStartedAt = chrono[0].Timestamp;
            payload.VoyageDayCount = Math.Max(1,
                (int)Math.Ceiling((DateTime.UtcNow - chrono[0].Timestamp).TotalDays));
        }

        // ── Top significant events (sightings, commitments, commendations, etc.) ──
        // W1-14: PII strip on the anonymous public payload.
        //   - LocationDisplayName: collapse to "{State}, {Country}" / "{Country}"
        //     so scraped marina/city free-text doesn't pinpoint the user.
        //   - BoatTitle: drop the scraped free-text title (which often carries
        //     broker firm / owner first name / hailing port) and compute a
        //     neutral "{Year} {Make} {Model}" from structured fields.
        //   - Title/Subtitle (S22, FIND-086): never copied. Collectors write them for the
        //     owner's private timeline ("Provisioning requested for <listing title>",
        //     "$<monthly>/mo estimate · <n>yr term"); the public text is a fixed phrase per
        //     event type plus the neutral boat label.
        var stageNames = summary.Stages
            .GroupBy(s => s.Code)
            .ToDictionary(g => g.Key, g => g.First().Name);
        var milestoneNames = summary.Milestones
            .Where(m => !string.IsNullOrEmpty(m.Code))
            .GroupBy(m => m.Code, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.Ordinal);

        payload.SignificantEvents = summary.Events
            .Where(IsSignificant)
            .OrderByDescending(e => e.Timestamp)
            .Take(MaxSignificantEventsInSnapshot)
            .Select(e =>
            {
                var boatLabel = RedactBoatTitle(e.Boat);
                var (title, subtitle) = VoyageSnapshotPublicText.For(e, boatLabel, stageNames, milestoneNames);
                return new VoyageSnapshotEvent
                {
                    Id = e.Id,
                    Type = e.Type,
                    Category = e.Category,
                    Timestamp = e.Timestamp,
                    Title = title,
                    Subtitle = subtitle,
                    LocationDisplayName = RedactLocation(e.Location),
                    BoatTitle = boatLabel,
                    Icon = e.Icon,
                    GradientFrom = e.GradientFrom,
                    GradientTo = e.GradientTo,
                };
            })
            .ToList();

        // ── Top boats by engagement count (anonymized — make/model/year/length). ──
        payload.TopBoats = summary.Events
            .Where(e => e.Boat?.BoatListingId != null)
            .GroupBy(e => e.Boat!.BoatListingId)
            .OrderByDescending(g => g.Count())
            .Take(MaxBoatsInSnapshot)
            .Select(g =>
            {
                var first = g.First().Boat!;
                return new VoyageSnapshotBoat
                {
                    // S22 (FIND-086): the neutral label, never the scraped listing title.
                    Title = RedactBoatTitle(first),
                    Make = first.Make,
                    Model = first.Model,
                    Year = first.Year,
                    LengthFeet = first.LengthFeet,
                    EventCount = g.Count(),
                    LastInteraction = g.Max(x => x.Timestamp).ToString("yyyy-MM-dd"),
                };
            })
            .ToList();

        return payload;
    }

    /// <summary>
    /// W1-14: return a coarse-grained location label that cannot pinpoint the
    /// user (state + country only; no city, no marina). Returns null when
    /// neither state nor country is present.
    /// </summary>
    private static string? RedactLocation(DTOs.Journey.JourneyEventLocation? loc)
    {
        if (loc is null) return null;
        var state = string.IsNullOrWhiteSpace(loc.State) ? null : loc.State.Trim();
        var country = string.IsNullOrWhiteSpace(loc.Country) ? null : loc.Country.Trim();
        if (state is not null && country is not null) return $"{state}, {country}";
        return state ?? country;
    }

    /// <summary>
    /// W1-14: compose a neutral boat label from structured fields so we don't
    /// publish the scraped free-text title (which may include broker firm,
    /// owner first name, hailing port, etc.).
    /// </summary>
    private static string? RedactBoatTitle(DTOs.Journey.JourneyBoatContext? boat)
    {
        if (boat is null) return null;
        var parts = new List<string>(3);
        if (boat.Year is int year && year > 1800) parts.Add(year.ToString());
        if (!string.IsNullOrWhiteSpace(boat.Make)) parts.Add(boat.Make.Trim());
        if (!string.IsNullOrWhiteSpace(boat.Model)) parts.Add(boat.Model.Trim());
        return parts.Count > 0 ? string.Join(' ', parts) : null;
    }

    private static bool IsSignificant(DTOs.Journey.JourneyEvent e) => e.Type switch
    {
        JourneyEventType.BoatFavorited => true,
        JourneyEventType.BrokerInquirySent => true,
        JourneyEventType.BrokerInquiryForwarded => true,
        JourneyEventType.ShowingRequested => true,
        JourneyEventType.ShowingConfirmed => true,
        JourneyEventType.ShowingCompleted => true,
        JourneyEventType.SurveyRequested => true,
        JourneyEventType.SurveyScheduled => true,
        JourneyEventType.SurveyCompleted => true,
        JourneyEventType.FinancingInquirySent => true,
        JourneyEventType.BrokerReviewPosted => true,
        JourneyEventType.MilestoneUnlocked => true,
        JourneyEventType.StageAdvanced => true,
        JourneyEventType.DreamBoatListingMatched => true,
        _ => false,
    };

    private static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

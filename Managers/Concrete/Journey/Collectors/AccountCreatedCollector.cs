using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Synthesizes a single <see cref="JourneyEventType.AccountCreated"/> event from
/// <c>User.CreatedDate</c>. Anchors the "Dreaming" stage with a real date so the
/// timeline always has a beginning — without it, a fresh user with no other
/// activity has no events at all and the stage/insight calculators can't tell
/// them where their voyage began.
///
/// W8-2: chose the synthesize-from-existing-column path rather than adding a
/// new <c>JourneyStartedAt</c> column — no migration needed and <c>User.CreatedDate</c>
/// already carries the semantic ("when did this voyage begin").
/// </summary>
public class AccountCreatedCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public AccountCreatedCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.AccountCreated,
    };

    public async Task<IReadOnlyList<JourneyEvent>> CollectAsync(
        int userId,
        string aspNetUserId,
        DateTime? since,
        DateTime? until,
        int limit,
        JourneyCollectorFilter filter,
        CancellationToken ct)
    {
        // AccountCreated is a global, user-scoped marker — it carries no boat
        // or thread key. Any per-boat / per-thread filter excludes it.
        if (filter.HasAny)
        {
            return Array.Empty<JourneyEvent>();
        }

        var row = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.CreatedDate, u.DisplayName, u.FirstName })
            .FirstOrDefaultAsync(ct);

        if (row is null) return Array.Empty<JourneyEvent>();

        var createdUtc = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc);
        if (since.HasValue && createdUtc < since.Value) return Array.Empty<JourneyEvent>();
        if (until.HasValue && createdUtc >= until.Value) return Array.Empty<JourneyEvent>();

        var captain = !string.IsNullOrWhiteSpace(row.DisplayName) ? row.DisplayName!.Trim()
            : !string.IsNullOrWhiteSpace(row.FirstName) ? row.FirstName!.Trim()
            : null;

        var evt = new JourneyEvent
        {
            // Stable id — a user has at most one AccountCreated event.
            Id = $"account-created:{userId}",
            Type = JourneyEventType.AccountCreated,
            Timestamp = createdUtc,
            Title = captain is { Length: > 0 } name
                ? $"{name} cast off — the voyage begins"
                : "Cast off — the voyage begins",
            Subtitle = "Account created",
            ActionUrl = "/app/voyage",
        };
        JourneyEventMetadata.Apply(evt);
        return new[] { evt };
    }
}

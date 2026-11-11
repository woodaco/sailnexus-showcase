using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>BrokerInquiries</c> rows into <see cref="JourneyEventType.BrokerInquirySent"/>
/// events, and a follow-up <see cref="JourneyEventType.BrokerInquiryForwarded"/> event
/// when the inquiry has been forwarded to the broker.
///
/// BrokerInquiry.UserId is nullable because anonymous visitors can inquire.
/// Only authenticated inquiries show on the voyage.
/// </summary>
public class BrokerInquiryCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public BrokerInquiryCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.BrokerInquirySent,
        JourneyEventType.BrokerInquiryForwarded,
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
        if (!JourneyCollectorFilterHelpers.IsCompatibleWithBoatThread(filter))
        {
            return Array.Empty<JourneyEvent>();
        }
        var targetBoatId = JourneyCollectorFilterHelpers.ResolveBoatListingId(filter);

        var query = _context.BrokerInquiries
            .AsNoTracking()
            .Where(i => i.UserId == userId);

        if (targetBoatId.HasValue)
        {
            query = query.Where(i => i.BoatListingId == targetBoatId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(i => i.SentDate >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(i => i.SentDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(i => i.SentDate)
            .Take(limit)
            .Include(i => i.BoatListing!)
                .ThenInclude(l => l.Marina)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count * 2);
        foreach (var row in rows)
        {
            var boat = JourneyContextFactory.BoatContextFrom(row.BoatListing);
            var location = JourneyContextFactory.LocationFrom(row.BoatListing);

            var sent = new JourneyEvent
            {
                Id = $"inquiry:{row.Id}",
                Type = JourneyEventType.BrokerInquirySent,
                Timestamp = DateTime.SpecifyKind(row.SentDate, DateTimeKind.Utc),
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Hailed the broker about {t}"
                    : "Hailed the broker",
                Subtitle = location?.DisplayName,
                Description = row.PreferredContactMethod is { Length: > 0 } method
                    ? $"Preferred contact: {method}"
                    : null,
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
            };
            JourneyEventMetadata.Apply(sent);
            events.Add(sent);

            if (row.IsForwarded && row.ForwardedDate.HasValue)
            {
                var forwarded = new JourneyEvent
                {
                    Id = $"inquiry-fwd:{row.Id}",
                    Type = JourneyEventType.BrokerInquiryForwarded,
                    Timestamp = DateTime.SpecifyKind(row.ForwardedDate.Value, DateTimeKind.Utc),
                    Title = boat?.Title is { Length: > 0 } t2
                        ? $"Broker received your message about {t2}"
                        : "Broker received your message",
                    Subtitle = "Inquiry delivered",
                    Boat = boat,
                    Location = location,
                    ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                    ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                };
                JourneyEventMetadata.Apply(forwarded);
                events.Add(forwarded);
            }
        }

        return events;
    }
}

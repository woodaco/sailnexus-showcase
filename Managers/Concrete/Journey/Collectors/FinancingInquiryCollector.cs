using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>FinancingInquiries</c> rows into
/// <see cref="JourneyEventType.FinancingInquirySent"/> events. These are late-stage
/// "provisioning" signals indicating the user is getting serious about a specific
/// boat.
/// </summary>
public class FinancingInquiryCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public FinancingInquiryCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.FinancingInquirySent,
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

        var query = _context.FinancingInquiries
            .AsNoTracking()
            .Where(f => f.UserId == userId);

        if (targetBoatId.HasValue)
        {
            query = query.Where(f => f.BoatListingId == targetBoatId.Value);
        }

        if (since.HasValue)
        {
            query = query.Where(f => f.RequestDate >= since.Value);
        }
        if (until.HasValue)
        {
            query = query.Where(f => f.RequestDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(f => f.RequestDate)
            .Take(limit)
            .Include(f => f.BoatListing!)
                .ThenInclude(l => l.Marina)
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var boat = JourneyContextFactory.BoatContextFrom(row.BoatListing);
            var location = JourneyContextFactory.LocationFrom(row.BoatListing);

            var evt = new JourneyEvent
            {
                Id = $"financing:{row.Id}",
                Type = JourneyEventType.FinancingInquirySent,
                Timestamp = DateTime.SpecifyKind(row.RequestDate, DateTimeKind.Utc),
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Provisioning requested for {t}"
                    : "Provisioning requested",
                Subtitle = $"${row.EstimatedMonthlyPayment:N0}/mo estimate · {row.LoanTermMonths / 12}yr term",
                Description = $"Down payment {row.DownPaymentPercent}% · {row.CreditScoreRange} credit",
                Boat = boat,
                Location = location,
                ThreadKey = boat is null ? null : $"boat:{boat.BoatListingId}",
                ActionUrl = boat is null ? null : $"/app/boat-listings/{boat.BoatListingId}",
                Metadata =
                {
                    ["monthlyPayment"] = row.EstimatedMonthlyPayment,
                    ["apr"] = row.EstimatedAPR,
                    ["downPaymentPercent"] = row.DownPaymentPercent,
                    ["loanTermMonths"] = row.LoanTermMonths,
                },
            };
            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }
}

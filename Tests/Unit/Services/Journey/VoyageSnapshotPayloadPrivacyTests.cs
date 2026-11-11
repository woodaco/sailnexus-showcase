using System.Text.Json;
using FluentAssertions;
using SailNexus.DTOs.Journey;
using SailNexus.Services.Journey;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Journey;

/// <summary>
/// S22 (FIND-086): the anonymous voyage snapshot carries no private activity text. Collectors
/// write owner-only Title/Subtitle/Description strings (listing titles, financing estimates, loan
/// terms, search text, marina names); <see cref="JourneySnapshotManager.BuildPayload"/> must build
/// the public text from structured fields only. The theory runs once per
/// <see cref="JourneyEventType"/>, so every type any collector can emit is covered.
/// </summary>
public sealed class VoyageSnapshotPayloadPrivacyTests
{
    private const string PrivateListingTitle = "Owner Jim's Private Broker Listing Hailing Port Annapolis";
    private const string PrivateSearchText = "my secret search for cheap divorce sale boats";
    private const string PrivateMarina = "Back Creek Private Marina Slip 14";

    private static readonly string[] Forbidden =
    {
        PrivateListingTitle,
        PrivateSearchText,
        PrivateMarina,
        "Provisioning requested",
        "/mo",
        "yr term",
        "estimate",
        "Down payment",
        "$",
        "1,234",
        "987,654",
    };

    public static IEnumerable<object[]> EveryEventType() =>
        Enum.GetValues<JourneyEventType>().Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(EveryEventType))]
    public void Payload_ForEveryEventType_CarriesNoCurrencyTermsOrListingTitle(JourneyEventType type)
    {
        var summary = SummaryWith(PrivateEvent(type));

        var payload = JourneySnapshotManager.BuildPayload(summary, "Captain");
        var json = Serialize(payload);

        foreach (var forbidden in Forbidden)
        {
            json.Should().NotContain(forbidden, "the public snapshot for a {0} event must not carry '{1}'", type, forbidden);
        }
    }

    [Theory]
    [MemberData(nameof(EveryEventType))]
    public void SignificantEvent_TitleIsAFixedPhrase_SubtitleIsTheNeutralBoatLabelOrNothing(JourneyEventType type)
    {
        var payload = JourneySnapshotManager.BuildPayload(SummaryWith(PrivateEvent(type)), null);

        foreach (var evt in payload.SignificantEvents)
        {
            evt.Title.Should().NotBeNullOrWhiteSpace();
            evt.Title.Should().NotContain("PRIVATE");
            (evt.Subtitle is null || evt.Subtitle == "2004 Hallberg-Rassy 42").Should().BeTrue("subtitle was {0}", evt.Subtitle);
            evt.BoatTitle.Should().Be("2004 Hallberg-Rassy 42");
        }
    }

    [Fact]
    public void FinancingInquiry_ShowsTheFixedPhraseAndNeutralLabel()
    {
        var evt = PrivateEvent(JourneyEventType.FinancingInquirySent);
        evt.Title = $"Provisioning requested for {PrivateListingTitle}";
        evt.Subtitle = "$1,234/mo estimate · 10yr term";

        var payload = JourneySnapshotManager.BuildPayload(SummaryWith(evt), null);

        var only = payload.SignificantEvents.Should().ContainSingle().Subject;
        only.Title.Should().Be("Explored financing");
        only.Subtitle.Should().Be("2004 Hallberg-Rassy 42");
    }

    [Fact]
    public void TopBoats_UseTheNeutralLabel_NotTheScrapedListingTitle()
    {
        var payload = JourneySnapshotManager.BuildPayload(SummaryWith(PrivateEvent(JourneyEventType.BoatViewed)), null);

        var boat = payload.TopBoats.Should().ContainSingle().Subject;
        boat.Title.Should().Be("2004 Hallberg-Rassy 42");
        boat.Make.Should().Be("Hallberg-Rassy");
        boat.Model.Should().Be("42");
    }

    [Fact]
    public void StageAndMilestoneTitles_ComeFromTheCatalogueByCode()
    {
        var stage = PrivateEvent(JourneyEventType.StageAdvanced);
        stage.StageAtEvent = JourneyStageCode.Hailing;
        var milestone = PrivateEvent(JourneyEventType.MilestoneUnlocked);
        milestone.MilestoneCode = "first-hail";
        milestone.Timestamp = stage.Timestamp.AddMinutes(1);

        var summary = SummaryWith(stage, milestone);
        summary.Stages.Add(new JourneyStage { Code = JourneyStageCode.Hailing, Name = "Hailing" });
        summary.Milestones.Add(new JourneyMilestone { Code = "first-hail", Name = "First Hail" });

        var payload = JourneySnapshotManager.BuildPayload(summary, null);

        payload.SignificantEvents.Select(e => e.Title).Should().BeEquivalentTo(
            new[] { "Course advanced — Hailing", "Commendation earned — First Hail" });
    }

    private static JourneyEvent PrivateEvent(JourneyEventType type) => new()
    {
        Id = $"evt:{type}",
        Type = type,
        Timestamp = new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc),
        Title = $"PRIVATE {PrivateListingTitle} $987,654 · {PrivateSearchText}",
        Subtitle = "PRIVATE $1,234/mo estimate · 10yr term",
        Description = "PRIVATE Down payment 20% · Good credit",
        Boat = new JourneyBoatContext
        {
            BoatListingId = 4242,
            Title = PrivateListingTitle,
            Make = "Hallberg-Rassy",
            Model = "42",
            Year = 2004,
            LengthFeet = 42m,
            Price = 987654m,
            Currency = "USD",
        },
        Location = new JourneyEventLocation
        {
            MarinaName = PrivateMarina,
            City = "Annapolis",
            State = "MD",
            Country = "US",
            DisplayName = PrivateMarina,
        },
        Search = new JourneySearchContext { SavedSearchId = 7, Name = PrivateSearchText },
        Metadata = { ["monthlyPayment"] = 1234m, ["loanTermMonths"] = 120 },
    };

    private static JourneySummary SummaryWith(params JourneyEvent[] events)
    {
        var summary = new JourneySummary();
        summary.Events.AddRange(events);
        return summary;
    }

    private static string Serialize(VoyageSnapshotPayload payload) =>
        JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
}

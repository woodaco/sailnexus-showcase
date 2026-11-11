using SailNexus.DTOs.Journey;
using SailNexus.Managers.Concrete.Journey;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Pure-logic tests for the four journey derivers: StageCalculator,
/// MilestoneCalculator, InsightsCalculator, ThreadBuilder. None of them touch
/// the database; they operate on an in-memory JourneyEvent list.
/// </summary>
public class JourneyCalculatorsTests
{
    //  StageCalculator

    [Fact]
    public void StageCalculator_NoEvents_ReturnsDreamingAsActive()
    {
        var sut = new JourneyStageCalculator();
        var (stages, current) = sut.Calculate(Array.Empty<JourneyEvent>());

        Assert.Equal(JourneyStageCode.Dreaming, current);
        Assert.Equal(9, stages.Count);
        Assert.True(stages.First(s => s.Code == JourneyStageCode.Dreaming).IsActive, "With no events, the Dreaming stage must be marked IsActive=true (it is the entry stage)");
    }

    [Fact]
    public void StageCalculator_FivePlusViews_ReachesExploring()
    {
        var sut = new JourneyStageCalculator();
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var events = Enumerable.Range(0, 6)
            .Select(i => Event(JourneyEventType.BoatViewed, start.AddDays(i), $"view:{i}"))
            .ToList();

        var (stages, current) = sut.Calculate(events);

        Assert.Equal(JourneyStageCode.Exploring, current);
        Assert.True(stages.First(s => s.Code == JourneyStageCode.LeftHarbor).IsReached, "With 6 BoatViewed events, LeftHarbor must be IsReached=true (prior stage to Exploring)");
        Assert.True(stages.First(s => s.Code == JourneyStageCode.Exploring).IsReached, "With 6 BoatViewed events (>=5 threshold), Exploring stage must be IsReached=true");
        Assert.False(stages.First(s => s.Code == JourneyStageCode.Shortlisting).IsReached);
    }

    [Fact]
    public void StageCalculator_HailSent_ReachesHailing()
    {
        var sut = new JourneyStageCalculator();
        var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            Event(JourneyEventType.BoatViewed, t, "v1"),
            Event(JourneyEventType.BoatFavorited, t.AddDays(1), "f1"),
            Event(JourneyEventType.SearchSaved, t.AddDays(2), "s1"),
            Event(JourneyEventType.PriceAlertCreated, t.AddDays(3), "a1"),
            Event(JourneyEventType.BrokerInquirySent, t.AddDays(4), "h1"),
        };

        var (_, current) = sut.Calculate(events);

        Assert.Equal(JourneyStageCode.Hailing, current);
    }

    [Fact]
    public void StageCalculator_SurveyCompleted_ReachesSeaTrial()
    {
        var sut = new JourneyStageCalculator();
        var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            Event(JourneyEventType.BrokerInquirySent, t, "h1"),
            Event(JourneyEventType.ShowingRequested, t.AddDays(1), "sh1"),
            Event(JourneyEventType.SurveyRequested, t.AddDays(2), "sv1"),
        };

        var (_, current) = sut.Calculate(events);

        Assert.Equal(JourneyStageCode.SeaTrial, current);
    }

    [Fact]
    public void StageCalculator_BrokerReview_ReachesMadePort()
    {
        var sut = new JourneyStageCalculator();
        var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            Event(JourneyEventType.BrokerInquirySent, t, "h1"),
            Event(JourneyEventType.ShowingRequested, t.AddDays(1), "sh1"),
            Event(JourneyEventType.SurveyCompleted, t.AddDays(2), "sv1"),
            Event(JourneyEventType.BrokerReviewPosted, t.AddDays(3), "r1"),
        };

        var (_, current) = sut.Calculate(events);

        Assert.Equal(JourneyStageCode.MadePort, current);
    }

    //  MilestoneCalculator

    [Fact]
    public void MilestoneCalculator_FirstSighting_Unlocks()
    {
        var sut = new JourneyMilestoneCalculator();
        var events = new[] { Event(JourneyEventType.BoatViewed, DateTime.UtcNow, "v1") };

        var milestones = sut.Calculate(events);

        var first = milestones.Single(m => m.Code == "first_sighting");
        Assert.True(first.IsUnlocked, "first_sighting milestone must unlock on the very first BoatViewed event (target=1)");
        Assert.Equal("v1", first.TriggeringEventId);
    }

    [Fact]
    public void MilestoneCalculator_ProgressReportedBeforeUnlock()
    {
        var sut = new JourneyMilestoneCalculator();
        var events = new[]
        {
            Event(JourneyEventType.BoatFavorited, DateTime.UtcNow, "f1"),
            Event(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(1), "f2"),
            Event(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(2), "f3"),
        };

        var milestones = sut.Calculate(events);

        var fleetCurator = milestones.Single(m => m.Code == "fleet_curator");
        Assert.False(fleetCurator.IsUnlocked);
        Assert.Equal(3, fleetCurator.Progress);
        Assert.Equal(10, fleetCurator.Target);
    }

    [Fact]
    public void MilestoneCalculator_DistinctBoatViewsCountDistinctOnly()
    {
        var sut = new JourneyMilestoneCalculator();
        // 12 views but only 3 distinct boats — should NOT unlock deep_scout (needs 10 distinct).
        var events = Enumerable.Range(0, 12)
            .Select(i => EventWithBoat(JourneyEventType.BoatViewed, DateTime.UtcNow.AddMinutes(i), $"v:{i}", boatId: (i % 3) + 1))
            .ToList();

        var milestones = sut.Calculate(events);

        var deepScout = milestones.Single(m => m.Code == "deep_scout");
        Assert.False(deepScout.IsUnlocked);
        Assert.Equal(3, deepScout.Progress);
    }

    [Fact]
    public void MilestoneCalculator_OceanCrossingCountsDistinctCountries()
    {
        var sut = new JourneyMilestoneCalculator();
        var events = new[]
        {
            EventWithLocationCountry(JourneyEventType.BoatFavorited, DateTime.UtcNow, "f1", "USA"),
            EventWithLocationCountry(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(1), "f2", "USA"),
            EventWithLocationCountry(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(2), "f3", "France"),
            EventWithLocationCountry(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(3), "f4", "Italy"),
        };

        var milestones = sut.Calculate(events);

        var ocean = milestones.Single(m => m.Code == "ocean_crossing");
        Assert.True(ocean.IsUnlocked, "ocean_crossing must unlock when favorited boats span >=3 distinct countries (USA, France, Italy here)");
    }

    //  InsightsCalculator

    [Fact]
    public void InsightsCalculator_ComputesDistanceDistinctPortsAndDays()
    {
        var sut = new JourneyInsightsCalculator();
        var t = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);
        var events = new[]
        {
            EventWithLatLng(JourneyEventType.BoatViewed, t, "v1", 38.97m, -76.49m, "Annapolis"),
            EventWithLatLng(JourneyEventType.BoatFavorited, t.AddDays(3), "f1", 37.80m, -122.27m, "Oakland"),
            EventWithLatLng(JourneyEventType.BrokerInquirySent, t.AddDays(4), "h1", 37.80m, -122.27m, "Oakland"),
        };

        var insights = sut.Calculate(events);

        Assert.Equal(3, insights.TotalEvents);
        Assert.True(insights.TotalNauticalMiles > 2000, $"Annapolis (MD) → Oakland (CA) great-circle distance should exceed 2000 nm; computed {insights.TotalNauticalMiles}"); // rough sanity bound for MD→CA
        Assert.Equal(2, insights.PortsVisited);
        Assert.Equal(3, insights.DaysAtSea);
        Assert.NotEmpty(insights.NarrativeLines);
    }

    //  ThreadBuilder

    [Fact]
    public void ThreadBuilder_GroupsByThreadKey()
    {
        var stageCalc = new JourneyStageCalculator();
        var sut = new JourneyThreadBuilder(stageCalc);

        var events = new[]
        {
            WithThread(Event(JourneyEventType.BoatViewed, DateTime.UtcNow, "v1"), "boat:1"),
            WithThread(Event(JourneyEventType.BoatFavorited, DateTime.UtcNow.AddMinutes(1), "f1"), "boat:1"),
            WithThread(Event(JourneyEventType.BrokerInquirySent, DateTime.UtcNow.AddMinutes(2), "h1"), "boat:1"),
            WithThread(Event(JourneyEventType.BoatViewed, DateTime.UtcNow, "v2"), "boat:2"),
            WithThread(Event(JourneyEventType.SearchSaved, DateTime.UtcNow, "s1"), "search:7"),
        };

        var threads = sut.Build(events);

        Assert.Equal(3, threads.Count);
        var boat1 = threads.Single(t => t.ThreadKey == "boat:1");
        Assert.Equal("boat", boat1.ThreadKind);
        Assert.Equal(3, boat1.EventCount);
        var search = threads.Single(t => t.ThreadKey == "search:7");
        Assert.Equal("search", search.ThreadKind);
    }

    //  Helpers

    private static JourneyEvent Event(JourneyEventType type, DateTime ts, string id) => new()
    {
        Id = id,
        Type = type,
        Timestamp = ts,
        Title = $"event-{id}",
    };

    private static JourneyEvent EventWithBoat(JourneyEventType type, DateTime ts, string id, int boatId) =>
        new()
        {
            Id = id,
            Type = type,
            Timestamp = ts,
            Title = $"event-{id}",
            Boat = new JourneyBoatContext { BoatListingId = boatId, Title = $"Boat {boatId}" },
        };

    private static JourneyEvent EventWithLocationCountry(JourneyEventType type, DateTime ts, string id, string country) =>
        new()
        {
            Id = id,
            Type = type,
            Timestamp = ts,
            Title = $"event-{id}",
            Location = new JourneyEventLocation { Country = country },
        };

    private static JourneyEvent EventWithLatLng(JourneyEventType type, DateTime ts, string id,
        decimal lat, decimal lng, string portName) => new()
    {
        Id = id,
        Type = type,
        Timestamp = ts,
        Title = $"event-{id}",
        Location = new JourneyEventLocation
        {
            Latitude = (double)lat,
            Longitude = (double)lng,
            DisplayName = portName,
            MarinaName = portName,
        },
    };

    private static JourneyEvent WithThread(JourneyEvent e, string threadKey)
    {
        e.ThreadKey = threadKey;
        return e;
    }
}

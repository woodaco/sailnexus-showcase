using FluentAssertions;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

public class WatchedBoatPriorityEngineTests
{
    private readonly WatchedBoatPriorityEngine _sut = new();

    private static WatchPriorityThresholds DefaultThresholds => new()
    {
        HotWatcherThreshold = 3,
        ColdDaysWithoutActivity = 14,
        HotIntervalMinutes = 240,
        StandardIntervalMinutes = 720,
        ColdIntervalMinutes = 1440
    };

    #region CalculatePriorityTier Tests

    [Fact]
    public void CalculatePriorityTier_HighWatcherCount_ReturnsHot()
    {
        var tier = _sut.CalculatePriorityTier(3, false, DateTime.UtcNow, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Hot,
            "watcher count == HotWatcherThreshold (3) should classify as Hot");
    }

    [Fact]
    public void CalculatePriorityTier_AboveThreshold_ReturnsHot()
    {
        var tier = _sut.CalculatePriorityTier(10, false, DateTime.UtcNow, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Hot,
            "watcher count (10) well above HotWatcherThreshold (3) must be Hot");
    }

    [Fact]
    public void CalculatePriorityTier_RecentPriceChange_ReturnsHot()
    {
        var tier = _sut.CalculatePriorityTier(1, true, DateTime.UtcNow, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Hot,
            "a recent price change should escalate any boat to Hot regardless of watcher count");
    }

    [Fact]
    public void CalculatePriorityTier_OldActivity_ReturnsCold()
    {
        var oldActivity = DateTime.UtcNow.AddDays(-15);
        var tier = _sut.CalculatePriorityTier(1, false, oldActivity, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Cold,
            "activity 15 days old exceeds ColdDaysWithoutActivity (14) so tier should be Cold");
    }

    [Fact]
    public void CalculatePriorityTier_ExactColdBoundary_ReturnsCold()
    {
        var boundaryActivity = DateTime.UtcNow.AddDays(-14);
        var tier = _sut.CalculatePriorityTier(1, false, boundaryActivity, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Cold,
            "boundary check: activity exactly ColdDaysWithoutActivity (14) days old must be inclusive (Cold)");
    }

    [Fact]
    public void CalculatePriorityTier_RecentActivity_ReturnsStandard()
    {
        var recentActivity = DateTime.UtcNow.AddDays(-5);
        var tier = _sut.CalculatePriorityTier(1, false, recentActivity, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Standard,
            "low watcher count + no price change + recent activity (5d) should be Standard, not Hot or Cold");
    }

    [Fact]
    public void CalculatePriorityTier_NullActivity_ReturnsStandard()
    {
        var tier = _sut.CalculatePriorityTier(1, false, null, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Standard,
            "null activity timestamp should default to Standard tier (not Cold) so new boats are not deprioritised");
    }

    [Fact]
    public void CalculatePriorityTier_HotOverridesCold()
    {
        var oldActivity = DateTime.UtcNow.AddDays(-30);
        var tier = _sut.CalculatePriorityTier(5, false, oldActivity, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Hot,
            "high watcher count (5) must override Cold tier even when activity is 30 days stale");
    }

    [Fact]
    public void CalculatePriorityTier_PriceChangeOverridesCold()
    {
        var oldActivity = DateTime.UtcNow.AddDays(-30);
        var tier = _sut.CalculatePriorityTier(1, true, oldActivity, DefaultThresholds);
        tier.Should().Be(WatchPriorityTier.Hot,
            "recent price change must override Cold tier even with 30-day-old activity");
    }

    #endregion

    #region CalculateNextScrapeTime Tests

    [Fact]
    public void CalculateNextScrapeTime_Hot_Adds4Hours()
    {
        var lastScraped = DateTime.UtcNow.AddHours(-1);
        var nextScrape = _sut.CalculateNextScrapeTime(WatchPriorityTier.Hot, lastScraped, DefaultThresholds);
        nextScrape.Should().Be(lastScraped.AddMinutes(240),
            "Hot tier next-scrape time must equal lastScraped + HotIntervalMinutes (240)");
    }

    [Fact]
    public void CalculateNextScrapeTime_Standard_Adds12Hours()
    {
        var lastScraped = DateTime.UtcNow.AddHours(-1);
        var nextScrape = _sut.CalculateNextScrapeTime(WatchPriorityTier.Standard, lastScraped, DefaultThresholds);
        nextScrape.Should().Be(lastScraped.AddMinutes(720),
            "Standard tier next-scrape time must equal lastScraped + StandardIntervalMinutes (720)");
    }

    [Fact]
    public void CalculateNextScrapeTime_Cold_Adds24Hours()
    {
        var lastScraped = DateTime.UtcNow.AddHours(-1);
        var nextScrape = _sut.CalculateNextScrapeTime(WatchPriorityTier.Cold, lastScraped, DefaultThresholds);
        nextScrape.Should().Be(lastScraped.AddMinutes(1440),
            "Cold tier next-scrape time must equal lastScraped + ColdIntervalMinutes (1440)");
    }

    [Fact]
    public void CalculateNextScrapeTime_NeverScraped_ReturnsNow()
    {
        var before = DateTime.UtcNow;
        var nextScrape = _sut.CalculateNextScrapeTime(WatchPriorityTier.Hot, null, DefaultThresholds);
        nextScrape.Should().BeOnOrAfter(before, "never-scraped boats must be due immediately (>= now)")
                  .And.BeOnOrBefore(DateTime.UtcNow.AddSeconds(1),
                       "never-scraped boats must not schedule into the future when lastScraped is null");
    }

    #endregion

    #region IsDueForRescrape Tests

    [Fact]
    public void IsDueForRescrape_NullNextScrape_ReturnsTrue()
    {
        _sut.IsDueForRescrape(null, DateTime.UtcNow)
            .Should().BeTrue("null nextScrape means the boat has never been scheduled and must be considered due");
    }

    [Fact]
    public void IsDueForRescrape_PastDue_ReturnsTrue()
    {
        var pastDue = DateTime.UtcNow.AddMinutes(-5);
        _sut.IsDueForRescrape(pastDue, DateTime.UtcNow)
            .Should().BeTrue("nextScrape 5 minutes in the past must be flagged as due");
    }

    [Fact]
    public void IsDueForRescrape_FutureTime_ReturnsFalse()
    {
        var future = DateTime.UtcNow.AddHours(2);
        _sut.IsDueForRescrape(future, DateTime.UtcNow)
            .Should().BeFalse("nextScrape 2 hours in the future must NOT be flagged as due");
    }

    [Fact]
    public void IsDueForRescrape_ExactTime_ReturnsTrue()
    {
        var now = DateTime.UtcNow;
        _sut.IsDueForRescrape(now, now)
            .Should().BeTrue("boundary check: nextScrape == now must be inclusive (due)");
    }

    #endregion

    #region ExtractDomain Tests

    [Fact]
    public void ExtractDomain_ValidUrl_ReturnsDomain()
    {
        _sut.ExtractDomain("https://www.yachtworld.com/listing/12345")
            .Should().Be("www.yachtworld.com",
                "host portion of an https URL should be returned without scheme or path");
    }

    [Fact]
    public void ExtractDomain_HttpUrl_ReturnsDomain()
    {
        _sut.ExtractDomain("http://boats.com/boats-for-sale")
            .Should().Be("boats.com", "http (non-https) URLs should still yield the bare host");
    }

    [Fact]
    public void ExtractDomain_EmptyUrl_ReturnsEmpty()
    {
        _sut.ExtractDomain("")
            .Should().BeEmpty("empty input must return string.Empty rather than throwing");
    }

    [Fact]
    public void ExtractDomain_NullUrl_ReturnsEmpty()
    {
        _sut.ExtractDomain(null!)
            .Should().BeEmpty("null input must be tolerated and return string.Empty (defensive contract)");
    }

    [Fact]
    public void ExtractDomain_InvalidUrl_ReturnsEmpty()
    {
        _sut.ExtractDomain("not-a-url")
            .Should().BeEmpty("unparseable URL strings must return empty rather than partial garbage");
    }

    [Fact]
    public void ExtractDomain_MixedCase_ReturnsLowercase()
    {
        _sut.ExtractDomain("https://WWW.SailboatListings.COM/page")
            .Should().Be("www.sailboatlistings.com",
                "domain extraction must normalise host casing to lowercase for stable grouping/keying");
    }

    #endregion

    #region GroupByDomain Tests

    [Fact]
    public void GroupByDomain_GroupsCorrectly()
    {
        var boats = new List<WatchedBoatPriorityInfo>
        {
            new() { BoatListingId = 1, SourceUrl = "https://a.com/1", Tier = WatchPriorityTier.Standard },
            new() { BoatListingId = 2, SourceUrl = "https://b.com/1", Tier = WatchPriorityTier.Standard },
            new() { BoatListingId = 3, SourceUrl = "https://a.com/2", Tier = WatchPriorityTier.Standard },
        };

        var groups = _sut.GroupByDomain(boats, 50);

        groups.Should().HaveCount(2, "boats span exactly two distinct domains (a.com, b.com)");
        groups.Should().ContainSingle(g => g.Count == 2,
            "a.com has two boats so exactly one group should be of size 2");
        groups.Should().ContainSingle(g => g.Count == 1,
            "b.com has one boat so exactly one group should be of size 1");
        groups.SelectMany(g => g.Select(b => b.BoatListingId)).Should()
              .BeEquivalentTo(new[] { 1, 2, 3 },
                "no boat should be lost or duplicated during domain grouping");
    }

    [Fact]
    public void GroupByDomain_RespectsBatchSize()
    {
        var boats = Enumerable.Range(1, 100).Select(i => new WatchedBoatPriorityInfo
        {
            BoatListingId = i,
            SourceUrl = $"https://domain{i}.com/boat",
            Tier = WatchPriorityTier.Standard
        }).ToList();

        var groups = _sut.GroupByDomain(boats, 10);
        var totalBoats = groups.Sum(g => g.Count);
        totalBoats.Should().BeLessThanOrEqualTo(10,
            "with batchSize=10, total selected boats across all returned groups must not exceed the batch cap");
        groups.Should().OnlyContain(g => g.Count >= 1,
            "every returned group must be non-empty (empty groups indicate a bug in batching)");
    }

    [Fact]
    public void GroupByDomain_HotFirst()
    {
        var boats = new List<WatchedBoatPriorityInfo>
        {
            new() { BoatListingId = 1, SourceUrl = "https://a.com/1", Tier = WatchPriorityTier.Cold },
            new() { BoatListingId = 2, SourceUrl = "https://a.com/2", Tier = WatchPriorityTier.Hot },
            new() { BoatListingId = 3, SourceUrl = "https://a.com/3", Tier = WatchPriorityTier.Standard },
        };

        var groups = _sut.GroupByDomain(boats, 50);
        groups.Should().ContainSingle("all three boats share domain a.com so they must collapse into one group");
        groups[0][0].Tier.Should().Be(WatchPriorityTier.Hot,
            "within a domain group, Hot-tier boats must be ordered first so they get scraped soonest");
        groups[0][0].BoatListingId.Should().Be(2,
            "the Hot-tier boat (id=2) must be the first element after intra-group prioritisation");
    }

    [Fact]
    public void GroupByDomain_EmptyList_ReturnsEmpty()
    {
        var groups = _sut.GroupByDomain(new List<WatchedBoatPriorityInfo>(), 50);
        groups.Should().BeEmpty("an empty input list must produce zero groups (no synthetic empty group)");
    }

    #endregion
}

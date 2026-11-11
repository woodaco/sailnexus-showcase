using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Constants;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.UrlClassification;
using Xunit;

namespace SailNexus.Tests.Unit.Services.UrlClassification;

/// <summary>
/// Unit tests for the URL pattern learning math — EMA convergence, Wilson
/// confidence scaling, auto-promote / auto-blacklist thresholds, and the
/// user-override lock.
///
/// The repository is mocked with an in-memory dictionary so each test
/// can seed exactly the state it needs and make precise assertions on the
/// post-state. This is deliberately NOT an EF integration test — the EF
/// wiring is covered by the repository impl; here we pin down the math.
/// </summary>
public class UrlPatternLearningServiceTests
{
    private readonly Dictionary<(string Domain, string Hash), UrlClassificationPattern> _store = new();
    private readonly Mock<IUrlClassificationPatternRepository> _repo;
    private readonly Mock<ILogger<UrlPatternLearningService>> _logger;
    private readonly UrlPatternLearningService _service;

    public UrlPatternLearningServiceTests()
    {
        _repo = new Mock<IUrlClassificationPatternRepository>();
        _logger = new Mock<ILogger<UrlPatternLearningService>>();

        _repo.Setup(r => r.GetByKeyAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((string domain, string hash, CancellationToken _) =>
                 _store.TryGetValue((domain, hash), out var p) ? p : null);

        _repo.Setup(r => r.Add(It.IsAny<UrlClassificationPattern>()))
             .Callback((UrlClassificationPattern p) =>
             {
                 if (p.Id == 0)
                 {
                     p.Id = _store.Count + 1;
                 }
                 _store[(p.Domain, p.TemplateHash)] = p;
             });

        _repo.Setup(r => r.Update(It.IsAny<UrlClassificationPattern>()))
             .Callback((UrlClassificationPattern p) =>
             {
                 _store[(p.Domain, p.TemplateHash)] = p;
             });

        _repo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _service = new UrlPatternLearningService(_repo.Object, _logger.Object);
    }

    // ════════════════════════════════════════════════════════════════════
    // Wilson lower bound math
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public void WilsonLowerBound_ZeroTotal_ReturnsZero()
    {
        Assert.Equal(0.0, UrlPatternLearningService.WilsonLowerBound(0, 0));
    }

    [Fact]
    public void WilsonLowerBound_PerfectButTinySample_IsLow()
    {
        // 2/2 should have LOW confidence despite 100% rate.
        var result = UrlPatternLearningService.WilsonLowerBound(2, 2);
        Assert.InRange(result, 0.15, 0.40);
    }

    [Fact]
    public void WilsonLowerBound_PerfectLargeSample_IsHigh()
    {
        // 100/100 should have HIGH confidence.
        var result = UrlPatternLearningService.WilsonLowerBound(100, 100);
        Assert.InRange(result, 0.95, 1.0);
    }

    [Fact]
    public void WilsonLowerBound_HalfRate_StaysBelowHalf()
    {
        // 50/100 → Wilson lower bound should be below the raw rate of 0.5.
        var result = UrlPatternLearningService.WilsonLowerBound(50, 100);
        Assert.True(result < 0.5, $"Expected < 0.5, got {result}");
        Assert.True(result > 0.35, $"Expected > 0.35, got {result}");
    }

    [Fact]
    public void WilsonLowerBound_MonotonicWithSampleSize()
    {
        // Confidence must climb as support grows at the same rate.
        var small = UrlPatternLearningService.WilsonLowerBound(9, 10);
        var medium = UrlPatternLearningService.WilsonLowerBound(90, 100);
        var large = UrlPatternLearningService.WilsonLowerBound(900, 1000);
        Assert.True(small < medium, $"Wilson bound should grow with sample size: small({small}) < medium({medium})");
        Assert.True(medium < large, $"Wilson bound should grow with sample size: medium({medium}) < large({large})");
    }

    [Fact]
    public void WilsonLowerBound_NegativeClampedToZero()
    {
        Assert.Equal(0.0, UrlPatternLearningService.WilsonLowerBound(-1, 10));
    }

    [Fact]
    public void WilsonLowerBound_OverflowClampedToTotal()
    {
        // If positive > total (shouldn't happen, but defensive), behavior
        // should still be well-defined (≥ 0 and ≤ 1).
        var result = UrlPatternLearningService.WilsonLowerBound(15, 10);
        Assert.InRange(result, 0.0, 1.0);
    }

    // ════════════════════════════════════════════════════════════════════
    // EMA update
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task RecordOutcomeAsync_NewPattern_SetsInitialScore()
    {
        var result = await _service.RecordOutcomeAsync(
            url: "https://yachtworld.com/yacht/1979-formosa-51-10000871/",
            category: UrlClassificationDefaults.Category.Detail,
            score: 0.95,
            success: true,
            source: "test");

        Assert.Equal(0.95, result.ScoreEma, 3);
        Assert.Equal(1, result.SupportCount);
        Assert.Equal(1, result.PositiveOutcomes);
        Assert.Equal(0, result.NegativeOutcomes);
    }

    [Fact]
    public async Task RecordOutcomeAsync_UpdatesScoreViaEma()
    {
        // Start with 0.95.
        await _service.RecordOutcomeAsync(
            "https://yachtworld.com/yacht/1979-formosa-51-10000871/",
            UrlClassificationDefaults.Category.Detail,
            score: 0.95, success: true, source: "test");

        // Observe a new URL with the same template but a different score.
        var updated = await _service.RecordOutcomeAsync(
            "https://yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123/",
            UrlClassificationDefaults.Category.Detail,
            score: 0.55, success: true, source: "test");

        // EMA: 0.2 * 0.55 + 0.8 * 0.95 = 0.11 + 0.76 = 0.87
        Assert.Equal(0.87, updated.ScoreEma, 3);
        Assert.Equal(2, updated.SupportCount);
        Assert.Equal(2, updated.PositiveOutcomes);
    }

    [Fact]
    public async Task RecordOutcomeAsync_EmaConvergesDownOnNegativeObservations()
    {
        // Seed at 1.0.
        await _service.RecordOutcomeAsync(
            "https://a.com/view/101", "detail", 1.0, true, "test");

        // Hit it with 10 negative observations at score 0.0. With α=0.2,
        // each step multiplies the prior by 0.8.
        for (int i = 0; i < 10; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{200 + i}", "detail", 0.0, false, "test");
        }

        // Final EMA should be close to 0 (0.8^10 ≈ 0.107).
        var key = ("a.com", SailNexus.Services.UrlClassification.UrlTemplateNormalizer.TemplateHashFor("https://a.com/view/101"));
        var final = _store[key];
        Assert.True(final.ScoreEma < 0.15, $"Expected EMA < 0.15 after 10 negative obs, got {final.ScoreEma}");
    }

    [Fact]
    public async Task RecordOutcomeAsync_ClampsScoreToUnitInterval()
    {
        var result = await _service.RecordOutcomeAsync(
            "https://a.com/view/101", "detail", score: 1.5, success: true, source: "test");
        Assert.Equal(1.0, result.ScoreEma);

        var result2 = await _service.RecordOutcomeAsync(
            "https://a.com/other/1", "detail", score: -0.3, success: true, source: "test");
        Assert.Equal(0.0, result2.ScoreEma);
    }

    // ════════════════════════════════════════════════════════════════════
    // Auto-promote
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AutoPromote_BelowMinSupport_DoesNotTrigger()
    {
        // 9 successes is below AutoPromoteMinSupport (10).
        for (int i = 0; i < 9; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Listing,  // start as listing
                score: 1.0, success: true, source: "test");
        }

        var pattern = _store.Values.Single();
        Assert.Equal(UrlClassificationDefaults.Category.Listing, pattern.Category);
    }

    [Fact]
    public async Task AutoPromote_AtThreshold_PromotesToDetail()
    {
        // 10 successes, all positive → positive rate = 1.0 ≥ 0.9.
        for (int i = 0; i < 10; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Listing,  // initial category is listing
                score: 1.0, success: true, source: "test");
        }

        var pattern = _store.Values.Single();
        Assert.Equal(10, pattern.SupportCount);
        Assert.Equal(UrlClassificationDefaults.Category.Detail, pattern.Category);
    }

    [Fact]
    public async Task AutoPromote_InsufficientPositiveRate_DoesNotTrigger()
    {
        // 10 total, 8 positive → rate 0.8 < 0.9.
        for (int i = 0; i < 8; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Listing,
                score: 1.0, success: true, source: "test");
        }
        for (int i = 0; i < 2; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{400 + i}",
                UrlClassificationDefaults.Category.Listing,
                score: 0.0, success: false, source: "test");
        }

        var pattern = _store.Values.Single();
        // Should remain listing (10 support, but only 80% positive).
        Assert.Equal(UrlClassificationDefaults.Category.Listing, pattern.Category);
    }

    // ════════════════════════════════════════════════════════════════════
    // Auto-blacklist
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task AutoBlacklist_BelowMinSupport_DoesNotTrigger()
    {
        // 4 negatives is below AutoBlacklistMinSupport (5).
        for (int i = 0; i < 4; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Excluded,
                score: 0.0, success: false, source: "test");
        }

        var pattern = _store.Values.Single();
        Assert.False(pattern.IsBlacklisted);
    }

    [Fact]
    public async Task AutoBlacklist_AtThreshold_Blacklists()
    {
        // 5 total, all negative → negative rate 1.0 ≥ 0.8.
        for (int i = 0; i < 5; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Detail,  // starts as detail
                score: 0.0, success: false, source: "test");
        }

        var pattern = _store.Values.Single();
        Assert.True(pattern.IsBlacklisted);
        Assert.Equal(UrlClassificationDefaults.Category.Excluded, pattern.Category);
    }

    [Fact]
    public async Task AutoBlacklist_MixedSignals_DoesNotTrigger()
    {
        // 5 total, 1 positive + 4 negative → negative rate 0.8, at threshold.
        await _service.RecordOutcomeAsync(
            "https://a.com/view/101", "detail", 1.0, true, "test");
        for (int i = 0; i < 4; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{200 + i}", "detail", 0.0, false, "test");
        }

        var pattern = _store.Values.Single();
        // Exactly at threshold → should blacklist.
        Assert.True(pattern.IsBlacklisted);

        // But 5 total with 2 positive + 3 negative → rate 0.6 < 0.8.
        _store.Clear();
        await _service.RecordOutcomeAsync(
            "https://b.com/view/101", "detail", 1.0, true, "test");
        await _service.RecordOutcomeAsync(
            "https://b.com/view/102", "detail", 1.0, true, "test");
        for (int i = 0; i < 3; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://b.com/view/{300 + i}", "detail", 0.0, false, "test");
        }
        var pattern2 = _store.Values.Single();
        Assert.False(pattern2.IsBlacklisted);
    }

    // ════════════════════════════════════════════════════════════════════
    // User override lock
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task UserOverride_PreservesCategory_ThroughAutoPromote()
    {
        // Seed with IsUserOverride = true and a category the admin chose.
        var initial = new UrlClassificationPattern
        {
            Id = 1,
            Domain = "a.com",
            Template = "a.com|/view/{id}|[]",
            TemplateHash = UrlTemplateNormalizer.TemplateHashFor("https://a.com/view/101"),
            Category = UrlClassificationDefaults.Category.Navigation,
            IsUserOverride = true,
        };
        _store[(initial.Domain, initial.TemplateHash)] = initial;

        // Fire 20 successful observations — would normally auto-promote.
        for (int i = 0; i < 20; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}",
                UrlClassificationDefaults.Category.Detail,
                score: 1.0, success: true, source: "test");
        }

        var final = _store[(initial.Domain, initial.TemplateHash)];
        // Category still navigation — human judgment wins.
        Assert.Equal(UrlClassificationDefaults.Category.Navigation, final.Category);
        Assert.False(final.IsBlacklisted);
        // But the counters DID update — we still collect data for the admin.
        Assert.Equal(20, final.SupportCount);
        Assert.Equal(20, final.PositiveOutcomes);
    }

    [Fact]
    public async Task UserOverride_PreservesBlacklistFalse_ThroughAutoBlacklist()
    {
        // Admin has explicitly un-blacklisted a pattern.
        var initial = new UrlClassificationPattern
        {
            Id = 1,
            Domain = "a.com",
            Template = "a.com|/view/{id}|[]",
            TemplateHash = UrlTemplateNormalizer.TemplateHashFor("https://a.com/view/101"),
            Category = UrlClassificationDefaults.Category.Detail,
            IsUserOverride = true,
            IsBlacklisted = false,
        };
        _store[(initial.Domain, initial.TemplateHash)] = initial;

        // 10 negative observations would normally blacklist.
        for (int i = 0; i < 10; i++)
        {
            await _service.RecordOutcomeAsync(
                $"https://a.com/view/{100 + i}", "excluded", 0.0, false, "test");
        }

        var final = _store[(initial.Domain, initial.TemplateHash)];
        Assert.False(final.IsBlacklisted);
        Assert.Equal(UrlClassificationDefaults.Category.Detail, final.Category);
    }

    // ════════════════════════════════════════════════════════════════════
    // Precomputed hash passthrough (Python scraper path)
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task RecordOutcomeAsync_PrecomputedHash_UsedVerbatim()
    {
        // Python will compute the hash locally and pass it; .NET should
        // trust it without re-normalizing.
        var result = await _service.RecordOutcomeAsync(
            url: "https://a.com/whatever",
            category: "detail",
            score: 0.9,
            success: true,
            source: "python_scraper",
            precomputedTemplateHash: "deadbeefcafebabe0011223344556677",
            precomputedDomain: "a.com",
            precomputedTemplate: "a.com|/custom/{id}|[]");

        Assert.Equal("a.com", result.Domain);
        Assert.Equal("deadbeefcafebabe0011223344556677", result.TemplateHash);
        Assert.Equal("a.com|/custom/{id}|[]", result.Template);
    }

    // ════════════════════════════════════════════════════════════════════
    // Staleness stamping
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task RecordOutcomeAsync_SetsStaleAfter()
    {
        var before = DateTime.UtcNow;
        var result = await _service.RecordOutcomeAsync(
            "https://a.com/view/101", "detail", 0.9, true, "test");
        var after = DateTime.UtcNow;

        Assert.NotNull(result.StaleAfter);
        var expected = before.AddDays(UrlClassificationDefaults.StalenessDaysDefault);
        var expectedMax = after.AddDays(UrlClassificationDefaults.StalenessDaysDefault);
        Assert.InRange(result.StaleAfter!.Value, expected, expectedMax);
    }

    [Fact]
    public async Task RecordOutcomeAsync_UpdatesLastObservedAt()
    {
        var before = DateTime.UtcNow;
        var result = await _service.RecordOutcomeAsync(
            "https://a.com/view/101", "detail", 0.9, true, "test");
        var after = DateTime.UtcNow;

        Assert.NotNull(result.LastObservedAt);
        Assert.InRange(result.LastObservedAt!.Value, before, after);
    }

    // ════════════════════════════════════════════════════════════════════
    // Edge cases
    // ════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task RecordOutcomeAsync_EmptyUrl_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.RecordOutcomeAsync("", "detail", 0.9, true, "test"));
    }

    [Fact]
    public async Task RecordOutcomeAsync_UnnormalizableUrl_ReturnsThrowaway()
    {
        // A URL that can't be normalized shouldn't blow up — it should
        // return a throwaway entity and log a warning.
        var result = await _service.RecordOutcomeAsync(
            "not-a-url-at-all", "detail", 0.9, true, "test");
        // Throwaway = empty Domain and TemplateHash.
        Assert.Empty(result.Domain);
        Assert.Empty(result.TemplateHash);
        // Nothing written to the store.
        Assert.Empty(_store);
    }

    [Fact]
    public async Task RecordPositiveOutcomeAsync_IsSugarForRecordOutcome()
    {
        var result = await _service.RecordPositiveOutcomeAsync(
            "https://a.com/view/101", source: "extraction_review_approve");
        Assert.Equal(1, result.PositiveOutcomes);
        Assert.Equal(0, result.NegativeOutcomes);
        Assert.Equal(UrlClassificationDefaults.Category.Detail, result.Category);
    }

    [Fact]
    public async Task RecordNegativeOutcomeAsync_IsSugarForRecordOutcome()
    {
        var result = await _service.RecordNegativeOutcomeAsync(
            "https://a.com/about", source: "extraction_review_reject_not_a_listing");
        Assert.Equal(0, result.PositiveOutcomes);
        Assert.Equal(1, result.NegativeOutcomes);
        Assert.Equal(UrlClassificationDefaults.Category.Excluded, result.Category);
    }

    [Fact]
    public async Task SamePattern_TwoDifferentUrls_SharesRow()
    {
        // The whole point of template normalization — two URLs with the
        // same template hit the same row.
        await _service.RecordOutcomeAsync(
            "https://yachtworld.com/yacht/1979-formosa-51-10000871/",
            "detail", 0.9, true, "test");
        await _service.RecordOutcomeAsync(
            "https://yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123/",
            "detail", 0.9, true, "test");

        Assert.Single(_store);
        var pattern = _store.Values.Single();
        Assert.Equal(2, pattern.SupportCount);
    }
}

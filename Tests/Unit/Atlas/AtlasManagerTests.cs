using Moq;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Concrete.Atlas;
using SailNexus.Models;
using SailNexus.Models.Atlas;
using SailNexus.Services;
using SailNexus.Services.Atlas;
using SailNexus.Services.Journey;
using Xunit;

namespace SailNexus.Tests.Unit.Atlas;

/// <summary>
/// Integration-style tests for the six narrow Atlas managers (T-0688
/// god-class split). Uses the in-memory database from
/// <see cref="TestBase"/> and mocks external services (IUserService,
/// IAtlasLiveBroadcaster, IJourneyLiveBroadcaster). All managers
/// share the same DbContext + AtlasProgressionEngine +
/// AtlasProgressionWriter, so cross-manager flows (e.g. MarkRead
/// updating progress, then GetUserProgress reading it) work as in
/// production.
/// </summary>
public class AtlasManagerTests : TestBase
{
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<IAtlasLiveBroadcaster> _mockAtlasBroadcaster;
    private readonly Mock<IJourneyLiveBroadcaster> _mockJourneyBroadcaster;
    private readonly AtlasProgressionEngine _progression;
    private readonly AtlasProgressionWriter _progressionWriter;

    // The six narrow managers under test. Tests call the one whose
    // method they're exercising.
    private readonly AtlasPillarManager _pillars;
    private readonly AtlasEntryManager _entries;
    private readonly AtlasGlossaryManager _glossary;
    private readonly AtlasProgressManager _progress;
    private readonly AtlasQuizManager _quizzes;
    private readonly AtlasHistoryManager _history;

    private const string TestAspNetUserId = "aspnet-test-1";

    // Seeded entity IDs — assigned by the in-memory DB.
    private int _testUserId;
    private int _pillarId;
    private int _topicId;
    private int _codexEntryId;
    private int _labId;
    private int _portId;
    private int _voyageId;
    private int _glossaryTermId;

    public AtlasManagerTests()
    {
        _mockUserService = new Mock<IUserService>();
        _mockAtlasBroadcaster = new Mock<IAtlasLiveBroadcaster>();
        _mockJourneyBroadcaster = new Mock<IJourneyLiveBroadcaster>();
        _progression = new AtlasProgressionEngine();

        SeedTestData();

        // IUserService resolves the aspNetUserId to the seeded internal user id.
        _mockUserService
            .Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(_testUserId);

        // All broadcaster methods return completed tasks (fire-and-forget).
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastEntryReadAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastXpAwardedAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastStreakUpdatedAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastGlossaryTermLearnedAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastLabCompletedAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastLabMasteredAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastRankAdvancedAsync(
                It.IsAny<string>(), It.IsAny<AtlasRank>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastPortDockedAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockAtlasBroadcaster
            .Setup(x => x.BroadcastVoyageExploredAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _mockJourneyBroadcaster
            .Setup(x => x.BroadcastEventAsync(
                It.IsAny<string>(), It.IsAny<JourneyEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockJourneyBroadcaster
            .Setup(x => x.BroadcastMilestoneAsync(
                It.IsAny<string>(), It.IsAny<JourneyMilestone>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _progressionWriter = new AtlasProgressionWriter(
            DbContext, _progression, _mockUserService.Object);

        _pillars = new AtlasPillarManager(DbContext, _progressionWriter);
        _entries = new AtlasEntryManager(DbContext, _mockUserService.Object);
        _glossary = new AtlasGlossaryManager(
            DbContext, _mockUserService.Object, _progression, _progressionWriter,
            _mockAtlasBroadcaster.Object, _mockJourneyBroadcaster.Object);
        _progress = new AtlasProgressManager(
            DbContext, _mockUserService.Object, _progression, _progressionWriter,
            _mockAtlasBroadcaster.Object, _mockJourneyBroadcaster.Object);
        _quizzes = new AtlasQuizManager(
            DbContext, _mockUserService.Object, _progression, _progressionWriter,
            _mockAtlasBroadcaster.Object, _mockJourneyBroadcaster.Object);
        _history = new AtlasHistoryManager(
            DbContext, _mockUserService.Object, _progression, _progressionWriter,
            _mockAtlasBroadcaster.Object, _mockJourneyBroadcaster.Object);
    }

    private void SeedTestData()
    {
        // User — let DB assign Id
        var user = new User
        {
            AspNetUserId = TestAspNetUserId,
            Email = "test@example.com",
            DisplayName = "Test User",
        };
        DbContext.Users.Add(user);
        DbContext.SaveChanges();
        _testUserId = user.Id;

        // Pillar
        var pillar = new Pillar
        {
            Slug = "fundamentals",
            Name = "Fundamentals of Sailing",
            Tagline = "Start here",
            Description = "The basics",
            IconName = "wind",
            GradientFrom = "from-blue-500",
            GradientTo = "to-cyan-400",
            SortOrder = 1,
        };
        DbContext.AtlasPillars.Add(pillar);
        DbContext.SaveChanges();
        _pillarId = pillar.Id;

        // Topic
        var topic = new Topic
        {
            PillarId = _pillarId,
            Slug = "sail-theory",
            Name = "Sail Theory",
            Tagline = "How sails work",
            Description = "Aerodynamics and sail trim",
            IconName = "sail",
            SortOrder = 1,
        };
        DbContext.AtlasTopics.Add(topic);
        DbContext.SaveChanges();
        _topicId = topic.Id;

        // CodexEntry (Published)
        var codexEntry = new CodexEntry
        {
            Slug = "points-of-sail",
            PillarId = _pillarId,
            TopicId = _topicId,
            Title = "Points of Sail",
            Summary = "Understanding the points of sail",
            BodyMdx = "# Points of Sail\nContent here.",
            Difficulty = CodexDifficultyTier.Deckhand,
            EstimatedMinutes = 5,
            Status = CodexStatus.Published,
            PublishedDate = DateTime.UtcNow.AddDays(-10),
        };
        DbContext.AtlasCodexEntries.Add(codexEntry);
        DbContext.SaveChanges();
        _codexEntryId = codexEntry.Id;

        // InteractiveLab (Published)
        var lab = new InteractiveLab
        {
            Slug = "knot-tyer",
            Title = "Knot Tyer Lab",
            Description = "Practice tying essential sailing knots",
            PillarId = _pillarId,
            Kind = InteractiveLabKind.KnotTyer,
            Difficulty = CodexDifficultyTier.Deckhand,
            EstimatedMinutes = 10,
            XpReward = 100,
            XpReplayBonus = 25,
            Status = CodexStatus.Published,
        };
        DbContext.AtlasInteractiveLabs.Add(lab);
        DbContext.SaveChanges();
        _labId = lab.Id;

        // HistoricalPort
        var port = new HistoricalPort
        {
            Slug = "plymouth-1620",
            Name = "Plymouth 1620",
            Latitude = 50.3755,
            Longitude = -4.1427,
            EraStartYear = 1620,
            EraEndYear = 1620,
            Summary = "The Mayflower departed from Plymouth",
        };
        DbContext.AtlasHistoricalPorts.Add(port);
        DbContext.SaveChanges();
        _portId = port.Id;

        // FamousVoyage
        var voyage = new FamousVoyage
        {
            Slug = "slocum-spray-1895",
            Title = "Slocum Circumnavigation",
            StartYear = 1895,
            EndYear = 1898,
            PersonName = "Joshua Slocum",
            VesselName = "Spray",
            TrackGeoJson = "{}",
            Summary = "First solo circumnavigation",
        };
        DbContext.AtlasFamousVoyages.Add(voyage);
        DbContext.SaveChanges();
        _voyageId = voyage.Id;

        // GlossaryTerm
        var glossary = new GlossaryTerm
        {
            Slug = "halyard",
            Term = "Halyard",
            ShortDefinition = "A line used to hoist a sail",
            Rarity = GlossaryRarity.Common,
        };
        DbContext.AtlasGlossaryTerms.Add(glossary);
        DbContext.SaveChanges();
        _glossaryTermId = glossary.Id;

        // Quiz + Questions — link to the codex entry
        var quiz = new Quiz
        {
            Slug = "points-of-sail-quiz",
            Title = "Points of Sail Quiz",
            CodexEntryId = _codexEntryId,
            QuestionsPerAttempt = 2,
            PassingScorePct = 80,
            Status = CodexStatus.Published,
        };
        DbContext.AtlasQuizzes.Add(quiz);
        DbContext.SaveChanges();

        DbContext.AtlasQuizQuestions.Add(new QuizQuestion
        {
            QuizId = quiz.Id,
            Prompt = "What is a beam reach?",
            ChoicesJson = "[\"Wind from the side\",\"Wind from behind\",\"Wind from ahead\",\"No wind\"]",
            CorrectChoiceIndex = 1,
            Explanation = "A beam reach is when the wind comes from the side.",
            SortOrder = 1,
        });

        DbContext.AtlasQuizQuestions.Add(new QuizQuestion
        {
            QuizId = quiz.Id,
            Prompt = "What is running?",
            ChoicesJson = "[\"Sailing directly downwind\",\"Sailing upwind\",\"Tacking\",\"Jibing\"]",
            CorrectChoiceIndex = 1,
            Explanation = "Running is sailing directly downwind.",
            SortOrder = 2,
        });

        DbContext.SaveChanges();
    }

    // ── MarkReadAsync ──────────────────────────────────────────

    [Fact]
    public async Task MarkReadAsync_FirstRead_AwardsXp()
    {
        var result = await _progress.MarkReadAsync("points-of-sail", TestAspNetUserId, 60);

        Assert.True(result.IsFirstRead, "First MarkReadAsync call for an entry should be flagged as the first read");
        Assert.True(result.XpAwarded > 0, $"First read should award positive XP, got {result.XpAwarded}");
        Assert.Equal(CodexEntryStateKind.Read, result.NewState);
        Assert.Equal("points-of-sail", result.CodexEntrySlug);
    }

    [Fact]
    public async Task MarkReadAsync_SecondRead_AwardsNoAdditionalXp()
    {
        // Arrange — first read
        await _progress.MarkReadAsync("points-of-sail", TestAspNetUserId, 60);

        // Act — second read
        var result = await _progress.MarkReadAsync("points-of-sail", TestAspNetUserId, 30);

        Assert.False(result.IsFirstRead);
        Assert.Equal(0, result.XpAwarded);
    }

    [Fact]
    public async Task MarkReadAsync_UnknownSlug_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _progress.MarkReadAsync("nonexistent-entry", TestAspNetUserId, 10));
    }

    // ── RecordGlossaryHoverAsync ───────────────────────────────

    [Fact]
    public async Task RecordGlossaryHoverAsync_FirstHover_ReturnsTrue()
    {
        var result = await _glossary.RecordGlossaryHoverAsync("halyard", TestAspNetUserId);

        // Assert — newly learned
        Assert.True(result, "First glossary hover should return true to indicate the term was newly learned");
    }

    [Fact]
    public async Task RecordGlossaryHoverAsync_SecondHover_ReturnsFalse()
    {
        // Arrange — first hover
        await _glossary.RecordGlossaryHoverAsync("halyard", TestAspNetUserId);

        // Act — second hover (same term)
        var result = await _glossary.RecordGlossaryHoverAsync("halyard", TestAspNetUserId);

        // Assert — already learned, not newly learned
        Assert.False(result);
    }

    [Fact]
    public async Task RecordGlossaryHoverAsync_UnknownSlug_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _glossary.RecordGlossaryHoverAsync("nonexistent-term", TestAspNetUserId));
    }

    // ── ToggleBookmarkAsync ────────────────────────────────────

    [Fact]
    public async Task ToggleBookmarkAsync_FirstToggle_ReturnsTrue()
    {
        var result = await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);

        Assert.True(result, "First ToggleBookmark call should return true (bookmarked ON)");
    }

    [Fact]
    public async Task ToggleBookmarkAsync_SecondToggle_ReturnsFalse()
    {
        // Arrange — first toggle (bookmark ON)
        await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);

        // Act — second toggle (bookmark OFF)
        var result = await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);

        Assert.False(result);
    }

    [Fact]
    public async Task ToggleBookmarkAsync_ThirdToggle_ReturnsTrueAgain()
    {
        await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);
        await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);

        // Act — third toggle (bookmark ON again)
        var result = await _progress.ToggleBookmarkAsync("points-of-sail", TestAspNetUserId);

        Assert.True(result, "Third ToggleBookmark call should toggle the bookmark back ON and return true");
    }

    // ── RecordLabCompletionAsync ───────────────────────────────

    [Fact]
    public async Task RecordLabCompletionAsync_FirstCompletion_Awards100Xp()
    {
        var result = await _history.RecordLabCompletionAsync("knot-tyer", TestAspNetUserId, 75);

        Assert.True(result.IsFirstCompletion, "Initial RecordLabCompletion call should be flagged as the first completion");
        Assert.True(result.XpAwarded >= 100, $"First lab completion should award >=100 XP, got {result.XpAwarded}");
        Assert.Equal(InteractiveLabCompletionState.Completed, result.NewState);
        Assert.False(result.DidMaster);
    }

    [Fact]
    public async Task RecordLabCompletionAsync_ScoreAbove90_SetsMastery()
    {
        var result = await _history.RecordLabCompletionAsync("knot-tyer", TestAspNetUserId, 95);

        Assert.True(result.IsFirstCompletion, "Mastery completion should still flag as the first completion");
        Assert.True(result.DidMaster, "Score >= 90 should set DidMaster=true on the completion result");
        Assert.Equal(InteractiveLabCompletionState.Mastered, result.NewState);
        // Should get completion XP (100) + mastery bonus (50) at minimum
        Assert.True(result.XpAwarded >= 150, $"Mastery completion should award >=150 XP (100 base + 50 mastery), got {result.XpAwarded}");
    }

    [Fact]
    public async Task RecordLabCompletionAsync_SecondCompletion_DoesNotAwardFullXpAgain()
    {
        // Arrange — first completion
        var first = await _history.RecordLabCompletionAsync("knot-tyer", TestAspNetUserId, 75);

        // Act — second completion
        var second = await _history.RecordLabCompletionAsync("knot-tyer", TestAspNetUserId, 80);

        Assert.False(second.IsFirstCompletion);
        // Second completion should not award the full 100 XP
        Assert.True(
            second.XpAwarded < first.XpAwarded,
            $"Second completion XP ({second.XpAwarded}) should be less than first ({first.XpAwarded})");
    }

    [Fact]
    public async Task RecordLabCompletionAsync_UnknownSlug_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _history.RecordLabCompletionAsync("nonexistent-lab", TestAspNetUserId, 50));
    }

    // ── RecordPortDockAsync ────────────────────────────────────

    [Fact]
    public async Task RecordPortDockAsync_FirstDock_AwardsXp()
    {
        var result = await _history.RecordPortDockAsync(_portId, TestAspNetUserId);

        Assert.True(result.IsFirstVisit, "First RecordPortDockAsync call for a port must flag IsFirstVisit=true");
        Assert.True(result.XpAwarded > 0, $"First port dock should award positive XP, got {result.XpAwarded}");
    }

    [Fact]
    public async Task RecordPortDockAsync_SecondDock_AwardsZeroXp()
    {
        // Arrange — first dock
        await _history.RecordPortDockAsync(_portId, TestAspNetUserId);

        // Act — second dock
        var result = await _history.RecordPortDockAsync(_portId, TestAspNetUserId);

        Assert.False(result.IsFirstVisit);
        Assert.Equal(0, result.XpAwarded);
    }

    [Fact]
    public async Task RecordPortDockAsync_UnknownPort_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _history.RecordPortDockAsync(99999, TestAspNetUserId));
    }

    // ── RecordVoyageExploreAsync ───────────────────────────────

    [Fact]
    public async Task RecordVoyageExploreAsync_FirstExplore_AwardsXp()
    {
        var result = await _history.RecordVoyageExploreAsync(_voyageId, TestAspNetUserId);

        Assert.True(result.IsFirstVisit, "First RecordVoyageExploreAsync call for a voyage must flag IsFirstVisit=true");
        Assert.True(result.XpAwarded > 0, $"First voyage explore should award positive XP, got {result.XpAwarded}");
    }

    [Fact]
    public async Task RecordVoyageExploreAsync_SecondExplore_AwardsZeroXp()
    {
        // Arrange — first explore
        await _history.RecordVoyageExploreAsync(_voyageId, TestAspNetUserId);

        // Act — second explore
        var result = await _history.RecordVoyageExploreAsync(_voyageId, TestAspNetUserId);

        Assert.False(result.IsFirstVisit);
        Assert.Equal(0, result.XpAwarded);
    }

    [Fact]
    public async Task RecordVoyageExploreAsync_UnknownVoyage_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _history.RecordVoyageExploreAsync(99999, TestAspNetUserId));
    }

    // ── GetPillarsAsync ────────────────────────────────────────

    [Fact]
    public async Task GetPillarsAsync_IncludesSeededPillar()
    {
        var result = await _pillars.GetPillarsAsync(null);

        // Assert — the DB may contain seed pillars from EnsureCreated,
        // so we verify our test pillar is present rather than asserting count.
        Assert.NotEmpty(result);
        Assert.Contains(result, p => p.Slug == "fundamentals");
    }

    // ── GetEntryBySlugAsync ────────────────────────────────────

    [Fact]
    public async Task GetEntryBySlugAsync_ValidSlug_ReturnsEntry()
    {
        var result = await _entries.GetEntryBySlugAsync("points-of-sail", null);

        Assert.Equal("points-of-sail", result.Slug);
        Assert.Equal("Points of Sail", result.Title);
    }

    [Fact]
    public async Task GetEntryBySlugAsync_UnknownSlug_ThrowsKeyNotFoundException()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _entries.GetEntryBySlugAsync("nonexistent", null));
    }

    // ── XP accumulation across actions ─────────────────────────

    [Fact]
    public async Task MultipleActions_AccumulateXpCorrectly()
    {
        // Read an entry (Deckhand difficulty = 10 XP base)
        var readResult = await _progress.MarkReadAsync("points-of-sail", TestAspNetUserId, 60);
        Assert.Equal(10, readResult.XpAwarded);

        // Dock at a port (5 XP base)
        var dockResult = await _history.RecordPortDockAsync(_portId, TestAspNetUserId);
        Assert.Equal(5, dockResult.XpAwarded);

        // Check progress reflects accumulated XP
        var progress = await _history.GetUserProgressAsync(TestAspNetUserId);
        Assert.Equal(15, progress.XpTotal);
        Assert.Equal(1, progress.EntriesRead);
        Assert.Equal(1, progress.StreakDays);
    }
}

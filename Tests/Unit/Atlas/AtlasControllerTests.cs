using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Atlas;
using SailNexus.DTOs.Atlas;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Atlas;
using SailNexus.Models.Atlas;
using Xunit;
using static SailNexus.Controllers.Atlas.AtlasController;

namespace SailNexus.Tests.Unit.Atlas;

/// <summary>
/// Unit tests for <see cref="AtlasController"/>. Mocks the six narrow
/// interfaces the controller depends on (T-0688 god-class split) and
/// verifies HTTP status codes and response wrapping.
/// </summary>
public class AtlasControllerTests : TestBase
{
    private readonly Mock<IAtlasPillarManager> _mockPillars;
    private readonly Mock<IAtlasEntryManager> _mockEntries;
    private readonly Mock<IAtlasGlossaryManager> _mockGlossary;
    private readonly Mock<IAtlasProgressManager> _mockProgress;
    private readonly Mock<IAtlasQuizManager> _mockQuizzes;
    private readonly Mock<IAtlasHistoryManager> _mockHistory;
    private readonly Mock<ILogger<AtlasController>> _mockLogger;
    private readonly AtlasController _sut;

    public AtlasControllerTests()
    {
        _mockPillars = new Mock<IAtlasPillarManager>();
        _mockEntries = new Mock<IAtlasEntryManager>();
        _mockGlossary = new Mock<IAtlasGlossaryManager>();
        _mockProgress = new Mock<IAtlasProgressManager>();
        _mockQuizzes = new Mock<IAtlasQuizManager>();
        _mockHistory = new Mock<IAtlasHistoryManager>();
        _mockLogger = CreateMockLogger<AtlasController>();

        _sut = new AtlasController(
            _mockPillars.Object,
            _mockEntries.Object,
            _mockGlossary.Object,
            _mockProgress.Object,
            _mockQuizzes.Object,
            _mockHistory.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateControllerContext();
    }

    // ── GetPillars ─────────────────────────────────────────────

    [Fact]
    public async Task GetPillars_ReturnsOkWithPillarList()
    {
        var pillars = new List<PillarDto>
        {
            new PillarDto { Id = 1, Slug = "fundamentals", Name = "Fundamentals" },
            new PillarDto { Id = 2, Slug = "navigation", Name = "Navigation" },
        };
        _mockPillars
            .Setup(x => x.GetPillarsAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(pillars);

        var result = await _sut.GetPillars();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<PillarDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetPillars should return Success=true when the manager yields a non-empty pillar list");
        Assert.NotNull(apiResponse.Data); // Pillar list payload must be wrapped, not null, when manager returns results
        Assert.Equal(2, apiResponse.Data.Count);
    }

    // ── GetEntry ───────────────────────────────────────────────

    [Fact]
    public async Task GetEntry_WithValidSlug_ReturnsOk()
    {
        var entry = new CodexEntryDto
        {
            Id = 1,
            Slug = "points-of-sail",
            Title = "Points of Sail",
        };
        _mockEntries
            .Setup(x => x.GetEntryBySlugAsync("points-of-sail", It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var result = await _sut.GetEntry("points-of-sail");

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<CodexEntryDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetEntry should return Success=true for a known slug ('points-of-sail')");
        Assert.NotNull(apiResponse.Data); // CodexEntry payload must be present when GetEntry resolves a known slug
        Assert.Equal("points-of-sail", apiResponse.Data.Slug);
    }

    [Fact]
    public async Task GetEntry_WithUnknownSlug_ReturnsNotFound()
    {
        _mockEntries
            .Setup(x => x.GetEntryBySlugAsync("nonexistent", It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.GetEntry("nonexistent");

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── MarkRead ───────────────────────────────────────────────

    [Fact]
    public async Task MarkRead_WhenAuthorized_ReturnsOk()
    {
        var dto = new MarkReadResultDto
        {
            CodexEntryId = 1,
            CodexEntrySlug = "points-of-sail",
            NewState = CodexEntryStateKind.Read,
            XpAwarded = 10,
            IsFirstRead = true,
        };
        _mockProgress
            .Setup(x => x.MarkReadAsync("points-of-sail", "1", 30, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _sut.MarkRead("points-of-sail", new MarkReadRequest { SecondsSpent = 30 });

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<MarkReadResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "MarkRead should return Success=true when the manager records the read for an authorized user");
        Assert.NotNull(apiResponse.Data); // MarkReadResult payload must be returned so client can display XP awarded / first-read state
        Assert.Equal(10, apiResponse.Data.XpAwarded);
    }

    [Fact]
    public async Task MarkRead_WhenUnauthorized_ReturnsUnauthorized()
    {
        // Arrange — use unauthenticated context
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();

        // GetRequiredCurrentUserId will throw UnauthorizedAccessException
        // when no NameIdentifier claim is present

        var result = await _sut.MarkRead("points-of-sail", new MarkReadRequest { SecondsSpent = 10 });

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    [Fact]
    public async Task MarkRead_WithUnknownSlug_ReturnsNotFound()
    {
        _mockProgress
            .Setup(x => x.MarkReadAsync("nonexistent", "1", 0, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.MarkRead("nonexistent", null);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── CompleteLab ────────────────────────────────────────────

    [Fact]
    public async Task CompleteLab_ReturnsOkWithResult()
    {
        var dto = new LabCompletionResultDto
        {
            LabId = 1,
            LabSlug = "knot-tyer",
            ScorePct = 85,
            XpAwarded = 100,
            IsFirstCompletion = true,
        };
        _mockHistory
            .Setup(x => x.RecordLabCompletionAsync("knot-tyer", "1", 85, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _sut.CompleteLab("knot-tyer", new LabCompleteRequest { ScorePct = 85 });

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LabCompletionResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "CompleteLab should return Success=true when the lab completion is recorded with a valid score");
        Assert.NotNull(apiResponse.Data); // LabCompletionResult payload must be returned so the UI can show score and XP awarded
        Assert.Equal(100, apiResponse.Data.XpAwarded);
    }

    [Fact]
    public async Task CompleteLab_WithUnknownSlug_ReturnsNotFound()
    {
        _mockHistory
            .Setup(x => x.RecordLabCompletionAsync("nonexistent", "1", 50, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.CompleteLab("nonexistent", new LabCompleteRequest { ScorePct = 50 });

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── DockAtPort ─────────────────────────────────────────────

    [Fact]
    public async Task DockAtPort_ReturnsOk()
    {
        var dto = new HistoryInteractionResultDto { IsFirstVisit = true, XpAwarded = 5 };
        _mockHistory
            .Setup(x => x.RecordPortDockAsync(42, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _sut.DockAtPort(42);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<HistoryInteractionResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "DockAtPort response should be successful");
        Assert.NotNull(apiResponse.Data); // HistoryInteractionResult payload must be returned so client can render IsFirstVisit / XP
        Assert.True(apiResponse.Data.IsFirstVisit, "First-time dock at port should be flagged as a first visit");
        Assert.Equal(5, apiResponse.Data.XpAwarded);
    }

    [Fact]
    public async Task DockAtPort_WithUnknownPort_ReturnsNotFound()
    {
        _mockHistory
            .Setup(x => x.RecordPortDockAsync(999, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.DockAtPort(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── ExploreVoyage ──────────────────────────────────────────

    [Fact]
    public async Task ExploreVoyage_ReturnsOk()
    {
        var dto = new HistoryInteractionResultDto { IsFirstVisit = true, XpAwarded = 10 };
        _mockHistory
            .Setup(x => x.RecordVoyageExploreAsync(7, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _sut.ExploreVoyage(7);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<HistoryInteractionResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "ExploreVoyage should return Success=true when the manager records the voyage exploration");
        Assert.NotNull(apiResponse.Data); // HistoryInteractionResult payload must be returned so the client can show XP awarded
        Assert.Equal(10, apiResponse.Data.XpAwarded);
    }

    [Fact]
    public async Task ExploreVoyage_WithUnknownVoyage_ReturnsNotFound()
    {
        _mockHistory
            .Setup(x => x.RecordVoyageExploreAsync(999, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.ExploreVoyage(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── ToggleBookmark ─────────────────────────────────────────

    [Fact]
    public async Task ToggleBookmark_ReturnsOkWithBookmarkState()
    {
        _mockProgress
            .Setup(x => x.ToggleBookmarkAsync("points-of-sail", "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ToggleBookmark("points-of-sail");

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<BookmarkToggleResult>>(okResult.Value);
        Assert.True(apiResponse.Success, "ToggleBookmark response should be successful");
        Assert.NotNull(apiResponse.Data); // BookmarkToggleResult payload must be returned so the UI can sync its bookmark state
        Assert.True(apiResponse.Data.IsBookmarked, "After toggling on, IsBookmarked should be true");
    }

    [Fact]
    public async Task ToggleBookmark_WithUnknownSlug_ReturnsNotFound()
    {
        _mockProgress
            .Setup(x => x.ToggleBookmarkAsync("nonexistent", "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("not found"));

        var result = await _sut.ToggleBookmark("nonexistent");

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    // ── GetProgress ────────────────────────────────────────────

    [Fact]
    public async Task GetProgress_WhenAuthorized_ReturnsOk()
    {
        var dto = new UserAtlasProgressDto
        {
            XpTotal = 350,
            CurrentRank = AtlasRank.AbleSeaman,
            CurrentRankName = "Able Seaman",
            EntriesRead = 12,
        };
        _mockHistory
            .Setup(x => x.GetUserProgressAsync("1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        var result = await _sut.GetProgress();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<UserAtlasProgressDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetProgress should return Success=true when an authorized user has progress to report");
        Assert.NotNull(apiResponse.Data); // UserAtlasProgress payload must be returned so the dashboard can render rank and XP
        Assert.Equal(350, apiResponse.Data.XpTotal);
    }

    [Fact]
    public async Task GetProgress_WhenUnauthenticated_ReturnsUnauthorized()
    {
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();

        var result = await _sut.GetProgress();

        Assert.IsType<UnauthorizedObjectResult>(result.Result);
    }

    // ── GetGlossary ────────────────────────────────────────────

    [Fact]
    public async Task GetGlossary_ReturnsOkWithTerms()
    {
        var terms = new List<GlossaryTermDto>
        {
            new GlossaryTermDto { Id = 1, Slug = "halyard", Term = "Halyard" },
            new GlossaryTermDto { Id = 2, Slug = "clew", Term = "Clew" },
        };
        _mockGlossary
            .Setup(x => x.GetGlossaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(terms);

        var result = await _sut.GetGlossary();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<GlossaryTermDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetGlossary should return Success=true when the manager yields glossary terms");
        Assert.NotNull(apiResponse.Data); // Glossary terms list must be wrapped in the response, not null, when manager returns terms
        Assert.Equal(2, apiResponse.Data.Count);
    }

    // ── RecordGlossaryHover ────────────────────────────────────

    [Fact]
    public async Task RecordGlossaryHover_NewTerm_ReturnsOkWithNewlyLearned()
    {
        _mockGlossary
            .Setup(x => x.RecordGlossaryHoverAsync("halyard", "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.RecordGlossaryHover("halyard");

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<GlossaryHoverResult>>(okResult.Value);
        Assert.True(apiResponse.Success, "RecordGlossaryHover response should be successful");
        Assert.NotNull(apiResponse.Data); // GlossaryHoverResult payload must be returned so the UI can flash the "newly learned" badge
        Assert.True(apiResponse.Data.NewlyLearned, "First hover on an unseen glossary term should be flagged as newly learned");
    }

    // ── GetHistoryAtlasData ────────────────────────────────────

    [Fact]
    public async Task GetHistoryAtlasData_ReturnsOk()
    {
        var data = new HistoryAtlasDataDto
        {
            Ports = new List<HistoricalPortDto>(),
            Voyages = new List<FamousVoyageDto>(),
        };
        _mockHistory
            .Setup(x => x.GetHistoryAtlasDataAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(data);

        var result = await _sut.GetHistoryAtlasData();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<HistoryAtlasDataDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetHistoryAtlasData should return Success=true when the manager returns the history atlas payload");
    }
}

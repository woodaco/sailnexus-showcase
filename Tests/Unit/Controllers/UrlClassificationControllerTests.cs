using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.UrlClassification;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.UrlClassification;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.UrlClassification;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class UrlClassificationControllerTests : TestBase
{
    private readonly Mock<IUrlPatternLearningService> _learning = new();
    private readonly Mock<IUrlClassificationPatternRepository> _repo = new();
    private readonly UrlClassificationController _sut;

    public UrlClassificationControllerTests()
    {
        _sut = new UrlClassificationController(
            _learning.Object,
            _repo.Object,
            CreateMockLogger<UrlClassificationController>().Object);
    }

    private static UrlClassificationPattern MakePattern(int id = 1, string templateHash = "h") => new()
    {
        Id = id,
        Domain = "example.com",
        Template = "/listings/<int>",
        TemplateHash = templateHash,
        Category = "boat_listing_detail",
        ScoreEma = 0.8,
        Confidence = 0.6,
        SupportCount = 12,
        PositiveOutcomes = 10,
        NegativeOutcomes = 2,
        IsBlacklisted = false,
        IsUserOverride = false,
        CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        UpdatedAt = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
        LastObservedAt = new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc),
        StaleAfter = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
    };

    // ── RecordOutcome ─────────────────────────────────────────────────────

    [Fact]
    public async Task RecordOutcome_returns_BadRequest_when_dto_is_null()
    {
        var result = await _sut.RecordOutcome(null!);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task RecordOutcome_returns_BadRequest_when_url_is_blank()
    {
        var dto = new UrlClassificationOutcomeDto { Url = "   " };
        var result = await _sut.RecordOutcome(dto);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task RecordOutcome_calls_service_with_default_source_when_dto_source_is_null()
    {
        _learning
            .Setup(s => s.RecordOutcomeAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .ReturnsAsync(MakePattern());

        var dto = new UrlClassificationOutcomeDto
        {
            Url = "https://example.com/listings/42",
            Category = "boat_listing_detail",
            Score = 0.9,
            Success = true,
            Source = null
        };

        await _sut.RecordOutcome(dto);

        _learning.Verify(s => s.RecordOutcomeAsync(
            "https://example.com/listings/42",
            "boat_listing_detail",
            0.9,
            true,
            "python_scraper", // ← default fills in
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Once);
    }

    [Fact]
    public async Task RecordOutcome_returns_NoContent_for_throwaway_pattern_id_zero_no_hash()
    {
        _learning
            .Setup(s => s.RecordOutcomeAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .ReturnsAsync(MakePattern(id: 0, templateHash: ""));

        var result = await _sut.RecordOutcome(new UrlClassificationOutcomeDto
        {
            Url = "https://x.com/random?nonce=abc",
            Success = false
        });

        Assert.IsType<NoContentResult>(result.Result);
    }

    [Fact]
    public async Task RecordOutcome_returns_Ok_with_DTO_when_pattern_persisted()
    {
        _learning
            .Setup(s => s.RecordOutcomeAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .ReturnsAsync(MakePattern(id: 7, templateHash: "abc123"));

        var result = await _sut.RecordOutcome(new UrlClassificationOutcomeDto
        {
            Url = "https://example.com/listings/42",
            Success = true
        });

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<UrlClassificationPatternDto>(ok.Value);
        Assert.Equal(7, dto.Id);
        Assert.Equal("example.com", dto.Domain);
        Assert.Equal("abc123", dto.TemplateHash);
    }

    [Fact]
    public async Task RecordOutcome_returns_500_on_service_exception_without_leaking_message()
    {
        _learning
            .Setup(s => s.RecordOutcomeAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<double>(), It.IsAny<bool>(),
                It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .ThrowsAsync(new InvalidOperationException("DB connection lost — sensitive details"));

        var result = await _sut.RecordOutcome(new UrlClassificationOutcomeDto
        {
            Url = "https://x.com/y",
            Success = true
        });

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
        // Sanity: serialized response must NOT contain the inner exception text.
        var serialized = System.Text.Json.JsonSerializer.Serialize(status.Value);
        Assert.DoesNotContain("DB connection lost", serialized);
        Assert.DoesNotContain("sensitive", serialized);
    }

    // ── GetAllPatternsForPython ───────────────────────────────────────────

    [Fact]
    public async Task GetAllPatternsForPython_returns_mapped_dto_list()
    {
        _repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<UrlClassificationPattern>
        {
            MakePattern(id: 1, templateHash: "a"),
            MakePattern(id: 2, templateHash: "b"),
        });

        var result = await _sut.GetAllPatternsForPython();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dtos = Assert.IsType<List<UrlClassificationPatternDto>>(ok.Value);
        Assert.Equal(2, dtos.Count);
        Assert.Equal(new[] { "a", "b" }, dtos.Select(d => d.TemplateHash).ToArray());
    }

    [Fact]
    public async Task GetAllPatternsForPython_returns_500_on_repo_exception()
    {
        _repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("boom"));

        var result = await _sut.GetAllPatternsForPython();

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
    }

    // ── GetPatternsDeltaForPython ─────────────────────────────────────────

    [Fact]
    public async Task GetPatternsDeltaForPython_returns_BadRequest_when_since_is_default()
    {
        var result = await _sut.GetPatternsDeltaForPython(default);
        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetPatternsDeltaForPython_normalizes_since_to_UTC_before_repo_call()
    {
        DateTime? captured = null;
        _repo
            .Setup(r => r.GetUpdatedSinceAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<DateTime, CancellationToken>((dt, _) => captured = dt)
            .ReturnsAsync(new List<UrlClassificationPattern>());

        // Pass a Local-kind DateTime — controller must convert before passing through.
        var local = DateTime.SpecifyKind(new DateTime(2026, 5, 10, 12, 0, 0), DateTimeKind.Local);
        await _sut.GetPatternsDeltaForPython(local);

        Assert.NotNull(captured);
        Assert.Equal(DateTimeKind.Utc, captured!.Value.Kind);
    }

    // ── ListPatterns (admin) ──────────────────────────────────────────────

    [Fact]
    public async Task ListPatterns_admin_returns_all_active_mapped()
    {
        _repo.Setup(r => r.GetAllActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<UrlClassificationPattern>
        {
            MakePattern(id: 9, templateHash: "x"),
        });

        var result = await _sut.ListPatterns();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<UrlClassificationPatternDto>>>(ok.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Single(paged.Items);
        Assert.Equal(9, paged.Items[0].Id);
    }
}

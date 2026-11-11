using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Atlas;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Atlas;

namespace SailNexus.Controllers.Atlas;

/// <summary>
/// User-facing sailing atlas API. Pillars, topics, codex entries,
/// glossary, quizzes, and per-user progression. Follows the same
/// shape as <see cref="Journey.JourneyController"/> — inherits
/// <see cref="ApiControllerBase"/>, returns <see cref="ApiResponse{T}"/>,
/// resolves the user via <c>GetRequiredCurrentUserId()</c>.
///
/// Read endpoints allow anonymous access so the atlas can be browsed
/// without an account; write endpoints (mark-read, quiz grade,
/// glossary hover) require authentication.
/// </summary>
[ApiController]
[Route("api/atlas")]
public class AtlasController : ApiControllerBase
{
    private readonly IAtlasPillarManager _pillars;
    private readonly IAtlasEntryManager _entries;
    private readonly IAtlasGlossaryManager _glossary;
    private readonly IAtlasProgressManager _progress;
    private readonly IAtlasQuizManager _quizzes;
    private readonly IAtlasHistoryManager _history;
    private readonly ILogger<AtlasController> _logger;

    public AtlasController(
        IAtlasPillarManager pillars,
        IAtlasEntryManager entries,
        IAtlasGlossaryManager glossary,
        IAtlasProgressManager progress,
        IAtlasQuizManager quizzes,
        IAtlasHistoryManager history,
        ILogger<AtlasController> logger)
    {
        _pillars = pillars;
        _entries = entries;
        _glossary = glossary;
        _progress = progress;
        _quizzes = quizzes;
        _history = history;
        _logger = logger;
    }

    // ── Pillars & topics ───────────────────────────────────────────

    [HttpGet("pillars")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<PillarDto>>>> GetPillars(CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var pillars = await _pillars.GetPillarsAsync(aspNetUserId, ct);
            return Ok(ApiResponse<List<PillarDto>>.Ok(pillars));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas pillars");
            return StatusCode(500, ApiResponse<List<PillarDto>>.InternalError(
                "An error occurred while loading the atlas pillars."));
        }
    }

    [HttpGet("pillars/{pillarSlug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PillarDto>>> GetPillar(
        string pillarSlug,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var pillar = await _pillars.GetPillarBySlugAsync(pillarSlug, aspNetUserId, ct);
            return Ok(ApiResponse<PillarDto>.Ok(pillar));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<PillarDto>.NotFound($"Pillar '{pillarSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas pillar {Pillar}", pillarSlug);
            return StatusCode(500, ApiResponse<PillarDto>.InternalError(
                "An error occurred while loading the pillar."));
        }
    }

    [HttpGet("pillars/{pillarSlug}/topics")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<TopicDto>>>> GetTopics(
        string pillarSlug,
        CancellationToken ct = default)
    {
        try
        {
            var topics = await _pillars.GetTopicsAsync(pillarSlug, ct);
            return Ok(ApiResponse<List<TopicDto>>.Ok(topics));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<List<TopicDto>>.NotFound($"Pillar '{pillarSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching topics for pillar {Pillar}", pillarSlug);
            return StatusCode(500, ApiResponse<List<TopicDto>>.InternalError(
                "An error occurred while loading topics."));
        }
    }

    // ── Codex entries ─────────────────────────────────────────────

    [HttpGet("pillars/{pillarSlug}/entries")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<CodexEntryCardDto>>>> GetEntries(
        string pillarSlug,
        [FromQuery] string? topicSlug = null,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var entries = await _entries.GetEntriesByPillarAsync(pillarSlug, topicSlug, aspNetUserId, limit, ct);
            return Ok(ApiResponse<List<CodexEntryCardDto>>.Ok(entries));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<List<CodexEntryCardDto>>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching entries for pillar {Pillar}", pillarSlug);
            return StatusCode(500, ApiResponse<List<CodexEntryCardDto>>.InternalError(
                "An error occurred while loading codex entries."));
        }
    }

    [HttpGet("for-boat/{boatId:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BoatLoreDto>>> GetLoreForBoat(
        int boatId,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var lore = await _entries.GetEntriesForBoatAsync(boatId, aspNetUserId, ct);
            return Ok(ApiResponse<BoatLoreDto>.Ok(lore));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<BoatLoreDto>.NotFound($"Boat {boatId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas lore for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<BoatLoreDto>.InternalError(
                "An error occurred while loading boat lore."));
        }
    }

    [HttpGet("entries/all")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ConstellationEntryDto>>>> GetAllEntriesForConstellation(
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var entries = await _entries.GetAllEntriesForConstellationAsync(aspNetUserId, ct);
            return Ok(ApiResponse<List<ConstellationEntryDto>>.Ok(entries));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching constellation graph");
            return StatusCode(500, ApiResponse<List<ConstellationEntryDto>>.InternalError(
                "An error occurred while loading the constellation graph."));
        }
    }

    [HttpGet("entries/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<CodexEntryDto>>> GetEntry(
        string slug,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var entry = await _entries.GetEntryBySlugAsync(slug, aspNetUserId, ct);
            return Ok(ApiResponse<CodexEntryDto>.Ok(entry));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<CodexEntryDto>.NotFound($"Codex entry '{slug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching codex entry {Slug}", slug);
            return StatusCode(500, ApiResponse<CodexEntryDto>.InternalError(
                "An error occurred while loading the codex entry."));
        }
    }

    public class MarkReadRequest
    {
        public int SecondsSpent { get; set; }
    }

    [HttpPost("entries/{slug}/read")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<MarkReadResultDto>>> MarkRead(
        string slug,
        [FromBody] MarkReadRequest? request,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var seconds = request?.SecondsSpent ?? 0;
            var result = await _progress.MarkReadAsync(slug, aspNetUserId, seconds, ct);
            return Ok(ApiResponse<MarkReadResultDto>.Ok(result));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<MarkReadResultDto>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<MarkReadResultDto>.NotFound($"Codex entry '{slug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking codex entry {Slug} as read", slug);
            return StatusCode(500, ApiResponse<MarkReadResultDto>.InternalError(
                "An error occurred while recording the read."));
        }
    }

    // ── Bookmarks ──────────────────────────────────────────────────

    public class BookmarkToggleResult
    {
        public bool IsBookmarked { get; set; }
    }

    [HttpPost("entries/{slug}/bookmark")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<BookmarkToggleResult>>> ToggleBookmark(
        string slug,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var isBookmarked = await _progress.ToggleBookmarkAsync(slug, aspNetUserId, ct);
            return Ok(ApiResponse<BookmarkToggleResult>.Ok(new BookmarkToggleResult
            {
                IsBookmarked = isBookmarked,
            }));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<BookmarkToggleResult>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<BookmarkToggleResult>.NotFound($"Codex entry '{slug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling bookmark for codex entry {Slug}", slug);
            return StatusCode(500, ApiResponse<BookmarkToggleResult>.InternalError(
                "An error occurred while toggling the bookmark."));
        }
    }

    // ── Quizzes ───────────────────────────────────────────────────

    [HttpGet("quizzes/{quizSlug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<QuizDto>>> GetQuiz(
        string quizSlug,
        CancellationToken ct = default)
    {
        try
        {
            var quiz = await _quizzes.GetQuizAsync(quizSlug, ct);
            return Ok(ApiResponse<QuizDto>.Ok(quiz));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<QuizDto>.NotFound($"Quiz '{quizSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching quiz {Slug}", quizSlug);
            return StatusCode(500, ApiResponse<QuizDto>.InternalError(
                "An error occurred while loading the quiz."));
        }
    }

    [HttpPost("quizzes/{quizSlug}/grade")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<QuizGradeResultDto>>> GradeQuiz(
        string quizSlug,
        [FromBody] QuizSubmissionDto submission,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var result = await _quizzes.GradeQuizAsync(quizSlug, submission, aspNetUserId, ct);
            return Ok(ApiResponse<QuizGradeResultDto>.Ok(result));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<QuizGradeResultDto>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<QuizGradeResultDto>.NotFound($"Quiz '{quizSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error grading quiz {Slug}", quizSlug);
            return StatusCode(500, ApiResponse<QuizGradeResultDto>.InternalError(
                "An error occurred while grading the quiz."));
        }
    }

    // ── Glossary ──────────────────────────────────────────────────

    [HttpGet("glossary")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<GlossaryTermDto>>>> GetGlossary(
        CancellationToken ct = default)
    {
        try
        {
            var terms = await _glossary.GetGlossaryAsync(ct);
            return Ok(ApiResponse<List<GlossaryTermDto>>.Ok(terms));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching glossary");
            return StatusCode(500, ApiResponse<List<GlossaryTermDto>>.InternalError(
                "An error occurred while loading the glossary."));
        }
    }

    public class GlossaryHoverResult
    {
        public bool NewlyLearned { get; set; }
    }

    [HttpPost("glossary/{termSlug}/hover")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<GlossaryHoverResult>>> RecordGlossaryHover(
        string termSlug,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var newlyLearned = await _glossary.RecordGlossaryHoverAsync(termSlug, aspNetUserId, ct);
            return Ok(ApiResponse<GlossaryHoverResult>.Ok(new GlossaryHoverResult
            {
                NewlyLearned = newlyLearned,
            }));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<GlossaryHoverResult>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<GlossaryHoverResult>.NotFound($"Glossary term '{termSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording glossary hover for {Slug}", termSlug);
            return StatusCode(500, ApiResponse<GlossaryHoverResult>.InternalError(
                "An error occurred while recording the glossary hover."));
        }
    }

    // ── History Atlas ──────────────────────────────────────────────

    [HttpGet("history")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<HistoryAtlasDataDto>>> GetHistoryAtlasData(
        CancellationToken ct = default)
    {
        try
        {
            var data = await _history.GetHistoryAtlasDataAsync(ct);
            return Ok(ApiResponse<HistoryAtlasDataDto>.Ok(data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching history atlas data");
            return StatusCode(500, ApiResponse<HistoryAtlasDataDto>.InternalError(
                "An error occurred while loading the history atlas."));
        }
    }

    // ── Interactive Labs ──────────────────────────────────────────

    public class LabCompleteRequest
    {
        public int ScorePct { get; set; }
    }

    [HttpGet("labs")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<AtlasLabSummaryDto>>>> GetLabs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var labs = await _history.GetLabsAsync(aspNetUserId, ct);
            var paged = labs.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<AtlasLabSummaryDto>>.Ok(paged));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas labs");
            return StatusCode(500, ApiResponse<PagedResult<AtlasLabSummaryDto>>.InternalError(
                "An error occurred while loading the labs."));
        }
    }

    [HttpGet("labs/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AtlasLabDetailDto>>> GetLab(
        string slug,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetCurrentUserId();
            var lab = await _history.GetLabBySlugAsync(slug, aspNetUserId, ct);
            return Ok(ApiResponse<AtlasLabDetailDto>.Ok(lab));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<AtlasLabDetailDto>.NotFound($"Lab '{slug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas lab {Slug}", slug);
            return StatusCode(500, ApiResponse<AtlasLabDetailDto>.InternalError(
                "An error occurred while loading the lab."));
        }
    }

    [HttpPost("labs/{labSlug}/complete")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<LabCompletionResultDto>>> CompleteLab(
        string labSlug,
        [FromBody] LabCompleteRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var result = await _history.RecordLabCompletionAsync(labSlug, aspNetUserId, request.ScorePct, ct);
            return Ok(ApiResponse<LabCompletionResultDto>.Ok(result));
        }
        catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "scorePct")
        {
            return BadRequest(ApiResponse<LabCompletionResultDto>.ValidationError(
                "Lab score must be between 0 and 100 inclusive."));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<LabCompletionResultDto>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<LabCompletionResultDto>.NotFound($"Lab '{labSlug}' not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing lab {LabSlug}", labSlug);
            return StatusCode(500, ApiResponse<LabCompletionResultDto>.InternalError(
                "An error occurred while recording the lab completion."));
        }
    }

    // ── History Interactions ──────────────────────────────────────

    [HttpPost("history/ports/{portId:int}/dock")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<HistoryInteractionResultDto>>> DockAtPort(
        int portId,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var result = await _history.RecordPortDockAsync(portId, aspNetUserId, ct);
            return Ok(ApiResponse<HistoryInteractionResultDto>.Ok(result));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<HistoryInteractionResultDto>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<HistoryInteractionResultDto>.NotFound($"Historical port {portId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error docking at port {PortId}", portId);
            return StatusCode(500, ApiResponse<HistoryInteractionResultDto>.InternalError(
                "An error occurred while recording the port dock."));
        }
    }

    [HttpPost("history/voyages/{voyageId:int}/explore")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<HistoryInteractionResultDto>>> ExploreVoyage(
        int voyageId,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var result = await _history.RecordVoyageExploreAsync(voyageId, aspNetUserId, ct);
            return Ok(ApiResponse<HistoryInteractionResultDto>.Ok(result));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<HistoryInteractionResultDto>.Unauthorized());
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<HistoryInteractionResultDto>.NotFound($"Famous voyage {voyageId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exploring voyage {VoyageId}", voyageId);
            return StatusCode(500, ApiResponse<HistoryInteractionResultDto>.InternalError(
                "An error occurred while recording the voyage exploration."));
        }
    }

    // ── Progress ──────────────────────────────────────────────────

    [HttpGet("progress")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserAtlasProgressDto>>> GetProgress(
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var progress = await _history.GetUserProgressAsync(aspNetUserId, ct);
            return Ok(ApiResponse<UserAtlasProgressDto>.Ok(progress));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<UserAtlasProgressDto>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching atlas progress");
            return StatusCode(500, ApiResponse<UserAtlasProgressDto>.InternalError(
                "An error occurred while loading atlas progress."));
        }
    }
}

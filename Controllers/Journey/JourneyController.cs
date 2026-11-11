using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract;

namespace SailNexus.Controllers.Journey;

[ApiController]
[Route("api/journey")]
[Authorize]
public class JourneyController : ApiControllerBase
{
    private readonly IJourneyManager _journey;
    private readonly ILogger<JourneyController> _logger;

    public JourneyController(IJourneyManager journey, ILogger<JourneyController> logger)
    {
        _journey = journey;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<JourneyResponse>>> GetJourney(
        [FromQuery] DateTime? since,
        [FromQuery] DateTime? until,
        [FromQuery] string? types,
        [FromQuery] string? threadKey,
        [FromQuery] int? boatId,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 100,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();

            var query = new JourneyQuery
            {
                Since = since,
                Until = until,
                Types = ParseTypes(types),
                ThreadKey = threadKey,
                BoatListingId = boatId,
                Cursor = cursor,
                Limit = limit,
            };

            var response = await _journey.GetJourneyAsync(aspNetUserId, query, ct);
            return Ok(ApiResponse<JourneyResponse>.Ok(response));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to journey endpoint");
            return Unauthorized(ApiResponse<JourneyResponse>.Unauthorized());
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for journey endpoint");
            return BadRequest(ApiResponse<JourneyResponse>.BadRequest(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error building journey timeline");
            return StatusCode(500, ApiResponse<JourneyResponse>.InternalError(
                "An error occurred while loading the voyage timeline."));
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<JourneySummary>>> GetSummary(CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var summary = await _journey.GetSummaryAsync(aspNetUserId, ct);
            return Ok(ApiResponse<JourneySummary>.Ok(summary));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access attempt to journey summary endpoint");
            return Unauthorized(ApiResponse<JourneySummary>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error building journey summary");
            return StatusCode(500, ApiResponse<JourneySummary>.InternalError(
                "An error occurred while loading the voyage summary."));
        }
    }

    [HttpGet("milestones")]
    public async Task<ActionResult<ApiResponse<List<JourneyMilestone>>>> GetMilestones(CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var milestones = await _journey.GetMilestonesAsync(aspNetUserId, ct);
            return Ok(ApiResponse<List<JourneyMilestone>>.Ok(milestones));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<List<JourneyMilestone>>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching journey milestones");
            return StatusCode(500, ApiResponse<List<JourneyMilestone>>.InternalError(
                "An error occurred while loading commendations."));
        }
    }

    [HttpGet("insights")]
    public async Task<ActionResult<ApiResponse<JourneyInsights>>> GetInsights(CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var insights = await _journey.GetInsightsAsync(aspNetUserId, ct);
            return Ok(ApiResponse<JourneyInsights>.Ok(insights));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<JourneyInsights>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error computing journey insights");
            return StatusCode(500, ApiResponse<JourneyInsights>.InternalError(
                "An error occurred while computing insights."));
        }
    }

    [HttpGet("thread/{threadKey}")]
    public Task<ActionResult<ApiResponse<JourneyResponse>>> GetThread(
        string threadKey,
        CancellationToken ct = default) =>
        GetJourney(since: null, until: null, types: null, threadKey: threadKey, boatId: null,
            cursor: null, limit: 200, ct: ct);

    [HttpGet("boat/{boatId:int}")]
    public Task<ActionResult<ApiResponse<JourneyResponse>>> GetForBoat(
        int boatId,
        CancellationToken ct = default) =>
        GetJourney(since: null, until: null, types: null, threadKey: null, boatId: boatId,
            cursor: null, limit: 200, ct: ct);

    private static IReadOnlyList<JourneyEventType>? ParseTypes(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var parsed = new List<JourneyEventType>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<JourneyEventType>(part, ignoreCase: true, out var t))
            {
                parsed.Add(t);
            }
        }
        return parsed.Count == 0 ? null : parsed;
    }
}

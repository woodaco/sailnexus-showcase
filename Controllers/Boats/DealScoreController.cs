using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Exposes the canonical deal-score thresholds so the SPA can render filter
/// dropdowns and badges off the same source of truth used by the backend
/// deal-analysis engine and search filters.
/// </summary>
[ApiController]
[Route("api/deal-score-thresholds")]
[AllowAnonymous]
public class DealScoreController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DealScoreThreshold>>), 200)]
    public ActionResult<ApiResponse<PagedResult<DealScoreThreshold>>> GetThresholds(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        var paged = DealScoreThresholds.Buckets.ToPagedResult(page, pageSize);
        return Ok(ApiResponse<PagedResult<DealScoreThreshold>>.Ok(paged, "Deal-score thresholds retrieved"));
    }
}

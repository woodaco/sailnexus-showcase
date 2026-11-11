using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Buyer-broker inquiry surface for a listing: contact, schedule a
/// showing, request a survey, and financing inquiry / calculator.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingInquiriesController : ApiControllerBase
{
    private readonly IInquiryManager _inquiryManager;
    private readonly ILogger<BoatListingInquiriesController> _logger;

    public BoatListingInquiriesController(
        IInquiryManager inquiryManager,
        ILogger<BoatListingInquiriesController> logger)
    {
        _inquiryManager = inquiryManager;
        _logger = logger;
    }

    [HttpPost("{id:int}/contact-broker")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<InquirySubmissionResult>>> ContactBroker(int id, [FromBody] ContactBrokerRequest request, CancellationToken ct = default)
    {
        var userId = GetCurrentUserIdAsInt();
        var result = await _inquiryManager.SubmitBrokerInquiryAsync(id, request, userId);

        if (!result.Success)
        {
            if (result.Message.Contains("not found"))
            {
                return NotFound(ApiResponse<InquirySubmissionResult>.NotFound(result.Message));
            }
            return StatusCode(500, ApiResponse<InquirySubmissionResult>.InternalError(result.Message));
        }

        return Ok(ApiResponse<InquirySubmissionResult>.Ok(
            new InquirySubmissionResult(true, result.Message, result.InquiryId, null),
            result.Message));
    }

    [HttpPost("{id:int}/schedule-showing")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<InquirySubmissionResult>>> ScheduleShowing(int id, [FromBody] ScheduleShowingRequest request, CancellationToken ct = default)
    {
        var userId = GetCurrentUserIdAsInt();
        var result = await _inquiryManager.ScheduleShowingAsync(id, request, userId);

        if (!result.Success)
        {
            if (result.Message.Contains("not found"))
            {
                return NotFound(ApiResponse<InquirySubmissionResult>.NotFound(result.Message));
            }
            return StatusCode(500, ApiResponse<InquirySubmissionResult>.InternalError(result.Message));
        }

        return Ok(ApiResponse<InquirySubmissionResult>.Ok(
            new InquirySubmissionResult(true, result.Message, null, result.RequestId),
            result.Message));
    }

    [HttpPost("{id:int}/request-survey")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<InquirySubmissionResult>>> RequestSurvey(int id, [FromBody] SurveyRequestDto request, CancellationToken ct = default)
    {
        var userId = GetCurrentUserIdAsInt();
        var result = await _inquiryManager.RequestSurveyAsync(id, request, userId);

        if (!result.Success)
        {
            if (result.Message.Contains("not found"))
            {
                return NotFound(ApiResponse<InquirySubmissionResult>.NotFound(result.Message));
            }
            return StatusCode(500, ApiResponse<InquirySubmissionResult>.InternalError(result.Message));
        }

        return Ok(ApiResponse<InquirySubmissionResult>.Ok(
            new InquirySubmissionResult(true, result.Message, null, result.RequestId),
            result.Message));
    }

    [HttpPost("{id:int}/financing-inquiry")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<FinancingCalculationResult>>> SubmitFinancingInquiry(int id, [FromBody] FinancingInquiryRequest request, CancellationToken ct = default)
    {
        var userId = GetCurrentUserIdAsInt();
        var (inquiryResult, calculation) = await _inquiryManager.SubmitFinancingInquiryAsync(id, request, userId);

        if (!inquiryResult.Success)
        {
            if (inquiryResult.Message.Contains("not found"))
            {
                return NotFound(ApiResponse<FinancingCalculationResult>.NotFound(inquiryResult.Message));
            }
            return StatusCode(500, ApiResponse<FinancingCalculationResult>.InternalError(inquiryResult.Message));
        }

        return Ok(ApiResponse<FinancingCalculationResult>.Ok(calculation, "Financing inquiry submitted successfully"));
    }

    [HttpPost("{id:int}/calculate-financing")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<FinancingCalculationResult>>> CalculateFinancing(int id, [FromBody] FinancingCalculationRequest request, CancellationToken ct = default)
    {
        var result = await _inquiryManager.CalculateFinancingAsync(id, request);

        if (result.Notes?.Contains("not found") == true)
        {
            return NotFound(ApiResponse<FinancingCalculationResult>.NotFound(result.Notes));
        }

        return Ok(ApiResponse<FinancingCalculationResult>.Ok(result, "Financing calculated successfully"));
    }

    private int? GetCurrentUserIdAsInt()
    {
        var userIdClaim = GetCurrentUserId();
        if (!string.IsNullOrEmpty(userIdClaim) && int.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }

    /// <summary>
    /// Result envelope for inquiry submission endpoints
    /// (broker contact / schedule showing / request survey) — replaces the
    /// legacy anonymous <c>{ success, message, inquiryId | requestId }</c>
    /// body so the response can ride the canonical
    /// <see cref="ApiResponse{T}"/> envelope (T-0677).
    /// </summary>
    public sealed record InquirySubmissionResult(
        bool Success,
        string Message,
        int? InquiryId,
        int? RequestId);
}

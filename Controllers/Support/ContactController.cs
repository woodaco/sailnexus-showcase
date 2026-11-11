using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Support;
using SailNexus.Managers.Abstract.Support;
using SailNexus.Models.Support;
using Microsoft.EntityFrameworkCore;

namespace SailNexus.Controllers.Support;

/// <summary>
/// Public contact-form intake + admin triage. POST is anonymous by design
/// (the user chose anonymous + rate-limited so prospects can reach out without
/// an account); read/update are admin-only.
/// </summary>
[ApiController]
[Route("api/contact")]
public class ContactController : ApiControllerBase
{
    private readonly IContactManager _contact;
    private readonly SailboatNexusContext _db;
    private readonly ILogger<ContactController> _logger;

    public ContactController(
        IContactManager contact,
        SailboatNexusContext db,
        ILogger<ContactController> logger)
    {
        _contact = contact;
        _db = db;
        _logger = logger;
    }

    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<ContactSubmissionResultDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ContactSubmissionResultDto>), 429)]
    public async Task<ActionResult<ApiResponse<ContactSubmissionResultDto>>> Submit(
        [FromBody] ContactSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<ContactSubmissionResultDto>.ValidationError(
                "Please complete every field with a valid email and a message of at least 10 characters."));
        }

        // Link the submission to the business user when the caller is signed in;
        // anonymous submissions leave UserId null.
        int? userId = null;
        var aspNetUserId = GetCurrentUserId();
        if (!string.IsNullOrEmpty(aspNetUserId))
        {
            userId = await _db.Users
                .AsNoTracking()
                .Where(u => u.AspNetUserId == aspNetUserId)
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        try
        {
            var result = await _contact.CreateAsync(request, userId, GetClientIpAddress(), cancellationToken);
            return Ok(ApiResponse<ContactSubmissionResultDto>.Ok(result, result.Message));
        }
        catch (ContactRateLimitExceededException ex)
        {
            return StatusCode(429, ApiResponse<ContactSubmissionResultDto>.Fail(ex.Message, "RATE_LIMITED"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to store contact submission");
            return StatusCode(500, ApiResponse<ContactSubmissionResultDto>.InternalError(
                "We couldn't send your message right now. Please try again shortly."));
        }
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ContactSubmissionDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<ContactSubmissionDto>>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] ContactSubmissionStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _contact.GetSubmissionsAsync(page, pageSize, status, cancellationToken);
        return Ok(ApiResponse<PagedResult<ContactSubmissionDto>>.Ok(result));
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    [ProducesResponseType(typeof(ApiResponse<ContactSubmissionDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ContactSubmissionDto>), 404)]
    public async Task<ActionResult<ApiResponse<ContactSubmissionDto>>> UpdateStatus(
        int id,
        [FromBody] UpdateContactSubmissionStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _contact.UpdateStatusAsync(id, request.Status, request.AdminNotes, cancellationToken);
        if (updated is null)
            return NotFound(ApiResponse<ContactSubmissionDto>.NotFound($"No contact submission with id {id}."));

        return Ok(ApiResponse<ContactSubmissionDto>.Ok(updated));
    }
}

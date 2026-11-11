using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin endpoints for managing OAuth (Google + Apple) credentials.
/// Secrets are stored encrypted via IDataProtector and are NEVER returned
/// in GET responses — only boolean "Configured" flags are surfaced so the
/// UI can show "••• saved" vs "not set".
///
/// Changes take effect on the next process restart; ASP.NET external
/// auth handlers are registered at startup and cannot be hot-swapped.
/// </summary>
[ApiController]
[Route("api/admin/oauth")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class OAuthConfigurationController : ControllerBase
{
    private readonly IOAuthConfigurationService _service;
    private readonly ILogger<OAuthConfigurationController> _logger;

    public OAuthConfigurationController(
        IOAuthConfigurationService service,
        ILogger<OAuthConfigurationController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<OAuthConfigurationDto>>> Get(CancellationToken cancellationToken)
    {
        var row = await _service.GetRawAsync(cancellationToken);
        var dto = new OAuthConfigurationDto
        {
            GoogleEnabled = row.GoogleEnabled,
            GoogleClientId = row.GoogleClientId,
            GoogleSecretConfigured = !string.IsNullOrEmpty(row.GoogleClientSecretEncrypted),
            AppleEnabled = row.AppleEnabled,
            AppleClientId = row.AppleClientId,
            AppleTeamId = row.AppleTeamId,
            AppleKeyId = row.AppleKeyId,
            ApplePrivateKeyConfigured = !string.IsNullOrEmpty(row.ApplePrivateKeyEncrypted),
            CallbackBaseUrl = row.CallbackBaseUrl ?? string.Empty,
            FrontendCallbackPath = row.FrontendCallbackPath ?? "/auth/oauth/callback",
            UpdatedAt = row.UpdatedAt
        };
        return Ok(ApiResponse<OAuthConfigurationDto>.Ok(dto, "OAuth configuration retrieved"));
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<OAuthConfigurationDto>>> Update(
        [FromBody] OAuthConfigurationUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(ApiResponse<OAuthConfigurationDto>.Fail("Request body required", "INVALID_REQUEST"));
        }

        await _service.UpdateAsync(new OAuthConfigurationUpdateInput
        {
            GoogleEnabled = request.GoogleEnabled,
            GoogleClientId = request.GoogleClientId,
            GoogleClientSecretPlaintext = request.GoogleClientSecret,
            AppleEnabled = request.AppleEnabled,
            AppleClientId = request.AppleClientId,
            AppleTeamId = request.AppleTeamId,
            AppleKeyId = request.AppleKeyId,
            ApplePrivateKeyPemPlaintext = request.ApplePrivateKey,
            CallbackBaseUrl = request.CallbackBaseUrl,
            FrontendCallbackPath = request.FrontendCallbackPath
        }, cancellationToken);

        _logger.LogInformation("OAuth configuration updated by admin {User}", User.Identity?.Name);

        // Re-read to return current state (minus secrets).
        return await Get(cancellationToken);
    }
}

public class OAuthConfigurationDto
{
    public bool GoogleEnabled { get; set; }
    public string? GoogleClientId { get; set; }
    public bool GoogleSecretConfigured { get; set; }

    public bool AppleEnabled { get; set; }
    public string? AppleClientId { get; set; }
    public string? AppleTeamId { get; set; }
    public string? AppleKeyId { get; set; }
    public bool ApplePrivateKeyConfigured { get; set; }

    public string CallbackBaseUrl { get; set; } = string.Empty;
    public string FrontendCallbackPath { get; set; } = "/auth/oauth/callback";
    public DateTime? UpdatedAt { get; set; }
}

public class OAuthConfigurationUpdateRequest
{
    public bool? GoogleEnabled { get; set; }
    public string? GoogleClientId { get; set; }
    public string? GoogleClientSecret { get; set; }

    public bool? AppleEnabled { get; set; }
    public string? AppleClientId { get; set; }
    public string? AppleTeamId { get; set; }
    public string? AppleKeyId { get; set; }
    public string? ApplePrivateKey { get; set; }

    public string? CallbackBaseUrl { get; set; }
    public string? FrontendCallbackPath { get; set; }
}

using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Services.Integration;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Admin-facing passthrough for the Python AntiBotFetcher observability
/// API. Thin wrapper that forwards GET /api/v1/anti-bot/status and
/// POST /api/v1/anti-bot/reset* from the Python scraper service, with
/// a 10-second in-memory cache on the status snapshot so the admin UI
/// can poll frequently without hammering the Python process.
/// </summary>
[ApiController]
[Route("api/anti-bot")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class AntiBotController : ApiControllerBase
{
    private const string StatusCacheKey = "anti_bot_status_snapshot";
    private static readonly TimeSpan StatusCacheTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IMemoryCache _cache;
    private readonly IAntiBotConfigurationManager _configManager;
    private readonly ILogger<AntiBotController> _logger;

    public AntiBotController(
        IPythonScraperHttpClient pythonClient,
        IMemoryCache cache,
        IAntiBotConfigurationManager configManager,
        ILogger<AntiBotController> logger)
    {
        _pythonClient = pythonClient;
        _cache = cache;
        _configManager = configManager;
        _logger = logger;
    }

    /// <summary>Get the full anti-bot pipeline snapshot (cached 10s).</summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<object>>> GetStatus(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(StatusCacheKey, out object? cached) && cached != null)
        {
            return Ok(ApiResponse<object>.Ok(cached));
        }

        try
        {
            using var client = _pythonClient.CreateClient(RequestTimeout);

            var response = await client.GetAsync(_pythonClient.BuildUrl("/api/v1/anti-bot/status"), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Python anti-bot status returned {StatusCode}: {Body}", response.StatusCode, body);
                return StatusCode((int)response.StatusCode, new { error = "Python anti-bot status unavailable" });
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var snapshot = SailNexus.Infrastructure.JsonKeyCaseConverter.ToCamelCase(json);

            _cache.Set(StatusCacheKey, snapshot!, StatusCacheTtl);
            return Ok(ApiResponse<object>.Ok(snapshot));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch anti-bot status from Python service");
            return ScraperErrorResults.ServerError(HttpContext, "anti-bot status fetch failed");
        }
    }

    [HttpPost("reset/{domain}")]
    public async Task<ActionResult<ApiResponse<object>>> ResetDomain(string domain, CancellationToken cancellationToken)
    {
        try
        {
            using var client = _pythonClient.CreateClient(RequestTimeout);

            var response = await client.PostAsync(
                _pythonClient.BuildUrl($"/api/v1/anti-bot/reset/{Uri.EscapeDataString(domain)}"),
                null,
                cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            // Invalidate the status cache so the next GET fetches fresh state
            _cache.Remove(StatusCacheKey);

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode((int)response.StatusCode, new { error = body });
            }
            return Ok(ApiResponse<object>.Ok(SailNexus.Infrastructure.JsonKeyCaseConverter.ToCamelCase(body)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset anti-bot state for {Domain}", domain);
            return StatusCode(500, ApiResponse<object>.InternalError("anti-bot reset failed"));
        }
    }

    /// <summary>
    /// Per-domain policy override. Pins a fetch strategy
    /// (auto/playwright/flaresolverr/direct) and optional proxy pool for the
    /// given domain so the strategy learner can't override an operator's
    /// decision. Strategy "auto" clears the override and re-enables the
    /// learner for that domain.
    /// </summary>
    [HttpPost("config/domain/{domain}")]
    public async Task<ActionResult<ApiResponse<DomainStrategyCacheDto>>> SetDomainPolicy(
        string domain,
        [FromBody] SetDomainPolicyRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            request ??= new SetDomainPolicyRequest();
            request.Domain = string.IsNullOrWhiteSpace(domain) ? request.Domain : domain;
            if (string.IsNullOrWhiteSpace(request.Domain))
                return BadRequest(ApiResponse<DomainStrategyCacheDto>.ValidationError("Domain is required"));

            var entry = await _configManager.SetDomainPolicyAsync(request, cancellationToken);

            // Invalidate the cached status snapshot so the admin UI sees the
            // updated policy on its next 10s poll without waiting for the TTL.
            _cache.Remove(StatusCacheKey);

            return Ok(ApiResponse<DomainStrategyCacheDto>.Ok(new DomainStrategyCacheDto
            {
                Domain = entry.Domain,
                NeedsFlareSolverr = entry.NeedsFlareSolverr,
                UseProxy = entry.UseProxy,
                LastProxyId = entry.LastProxyId,
                SuccessCount = entry.SuccessCount,
                FailureCount = entry.FailureCount,
                LastSuccessAt = entry.LastSuccessAt,
                UpdatedAt = entry.UpdatedAt
            }));
        }
        catch (ArgumentException aex)
        {
            return BadRequest(ApiResponse<DomainStrategyCacheDto>.ValidationError(aex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set anti-bot domain policy for {Domain}", domain);
            return StatusCode(500, ApiResponse<DomainStrategyCacheDto>.InternalError("anti-bot domain policy update failed"));
        }
    }

    [HttpPost("reset-all")]
    public async Task<ActionResult<ApiResponse<object>>> ResetAll(CancellationToken cancellationToken)
    {
        try
        {
            using var client = _pythonClient.CreateClient(RequestTimeout);

            var response = await client.PostAsync(_pythonClient.BuildUrl("/api/v1/anti-bot/reset-all"), null, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            _cache.Remove(StatusCacheKey);

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode((int)response.StatusCode, new { error = body });
            }
            return Ok(ApiResponse<object>.Ok(SailNexus.Infrastructure.JsonKeyCaseConverter.ToCamelCase(body)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset all anti-bot state");
            return StatusCode(500, ApiResponse<object>.InternalError("anti-bot reset-all failed"));
        }
    }
}

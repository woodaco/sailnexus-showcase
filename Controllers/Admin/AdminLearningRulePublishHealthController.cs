using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Services.AdaptiveLearning;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// W4-10 — Admin diagnostics for the learning-rule Redis publisher.
///
/// <para>
/// Exposes <see cref="ILearningRulePublishHealth"/>'s in-process counters
/// so operators can spot a publisher outage at a glance: total publishes,
/// failures, last success / failure timestamps, last failure kind +
/// message. Polled by the admin adaptive-learning page.
/// </para>
///
/// <para>
/// Read-only. Counter values are since-process-start; <c>FailureCount</c>
/// resets on restart. Pair with the
/// <c>learning_rule_publish_failed</c> metric for cross-restart trend
/// graphs.
/// </para>
/// </summary>
[ApiController]
[Route("api/admin/adaptive-learning/publish-health")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class AdminLearningRulePublishHealthController : ControllerBase
{
    private readonly ILearningRulePublishHealth _health;

    public AdminLearningRulePublishHealthController(ILearningRulePublishHealth health)
    {
        _health = health;
    }

    /// <summary>
    /// Return the in-process publisher-health snapshot. Wrapped in the
    /// canonical <see cref="ApiResponse{T}"/> envelope so the SPA can
    /// consume via <c>apiService.get</c>.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<LearningRulePublishHealthSnapshot>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<LearningRulePublishHealthSnapshot>> Get()
    {
        var snapshot = _health.Snapshot();
        return Ok(ApiResponse<LearningRulePublishHealthSnapshot>.Ok(
            snapshot, "Learning-rule publisher health retrieved"));
    }
}

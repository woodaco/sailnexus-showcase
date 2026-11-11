using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.MarketMap;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Hubs;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Market Map fixtures for MarketMap.feature.
///
/// The recluster itself runs as a Hangfire job that hands off to the
/// Python clustering worker (Qdrant + LLM), neither of which runs in the
/// E2E stack, so the feature cannot wait for real progress events or
/// real cluster rows. These endpoints let it (a) read back the audit row
/// the recluster endpoint writes, and (b) push the same
/// SemanticIntelligenceHub messages the stream consumer sends, with the
/// production payload records, so the page's reaction is exercised.
/// </summary>
public sealed partial class TestFixturesController
{
    public sealed record MarketMapReclusterAuditDto(
        int Id,
        string ChangeType,
        string Algorithm,
        string? ResultingAnalysisId,
        bool Success);

    public sealed record HubAnalysisProgressBody(string AnalysisId, string Stage, double Percent, string? Message);

    public sealed record HubAnalysisCompleteBody(string AnalysisId, bool Success);

    [HttpGet("market-map/config-audits/{auditId:int}")]
    [ProducesResponseType(typeof(ApiResponse<MarketMapReclusterAuditDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMarketMapConfigAudit(
        int auditId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var audit = await db.SemanticConfigChangeAudits.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == auditId, ct);
        if (audit is null)
        {
            return NotFound(ApiResponse<MarketMapReclusterAuditDto>.NotFound($"Audit {auditId} not found."));
        }

        // The manager serialises the ReclusterRequest with default options,
        // so read it back the same way and report the wire algorithm the
        // Hangfire job was enqueued with.
        var request = string.IsNullOrEmpty(audit.PayloadJson)
            ? null
            : JsonSerializer.Deserialize<ReclusterRequest>(audit.PayloadJson);
        return Ok(ApiResponse<MarketMapReclusterAuditDto>.Ok(new MarketMapReclusterAuditDto(
            audit.Id,
            audit.ChangeType,
            request?.Algorithm.ToWire() ?? string.Empty,
            audit.ResultingAnalysisId,
            audit.Success)));
    }

    [HttpPost("signalr/semantic/analysis-progress")]
    public async Task<IActionResult> SignalRSemanticAnalysisProgress([FromBody] HubAnalysisProgressBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<SemanticIntelligenceHub>>();
        var payload = new AnalysisProgressPayload
        {
            AnalysisId = body.AnalysisId,
            Stage = body.Stage,
            Percent = body.Percent,
            Message = body.Message,
        };
        await hub.Clients.Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.AnalysisProgressUpdate, payload, ct);
        return Ok();
    }

    [HttpPost("signalr/semantic/analysis-complete")]
    public async Task<IActionResult> SignalRSemanticAnalysisComplete([FromBody] HubAnalysisCompleteBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<SemanticIntelligenceHub>>();
        var payload = new AnalysisCompletePayload { AnalysisId = body.AnalysisId, Success = body.Success };
        await hub.Clients.Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.AnalysisCompleted, payload, ct);
        return Ok();
    }
}

using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Owns FixturePipelineRun persistence and the matching
/// "PipelineStatusUpdate" SignalR broadcast. Putting both writes behind a
/// single service keeps the "persistence and realtime share one source of
/// truth" invariant from the architecture guide — even though the
/// upstream signal arrives over HTTP from Python today rather than via a
/// Redis stream.
/// </summary>
public sealed class FixturePipelineRunService : IFixturePipelineRunService
{
    private const string PipelineStatusUpdateEvent = "PipelineStatusUpdate";
    private const string AdminGroup = "Admins";

    private readonly SailboatNexusContext _context;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<FixturePipelineRunService> _logger;

    public FixturePipelineRunService(
        SailboatNexusContext context,
        IHubContext<ScraperHub> hubContext,
        ILogger<FixturePipelineRunService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<FixturePipelineRun> UpsertAndBroadcastAsync(
        PipelineRunStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await _context.FixturePipelineRuns
            .FirstOrDefaultAsync(r => r.PythonRunId == request.PythonRunId, cancellationToken);

        if (existing != null)
        {
            existing.Status = request.Status ?? existing.Status;
            existing.FixturesCaptured = request.FixturesCaptured;
            existing.ListingsExtracted = request.ListingsExtracted;
            existing.ModelsExtracted = request.ModelsExtracted;
            existing.CurrentFixture = request.CurrentFixture;
            existing.ErrorMessage = request.ErrorMessage;
            existing.DurationMs = request.DurationMs;
            existing.CompletedAt = request.CompletedAt;
            existing.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            existing = new FixturePipelineRun
            {
                PythonRunId = request.PythonRunId,
                Status = request.Status ?? "idle",
                StartedAt = request.StartedAt ?? DateTime.UtcNow,
                FixturesCaptured = request.FixturesCaptured,
                ListingsExtracted = request.ListingsExtracted,
                ModelsExtracted = request.ModelsExtracted,
                CurrentFixture = request.CurrentFixture,
                ErrorMessage = request.ErrorMessage,
                DurationMs = request.DurationMs,
                TriggeredBy = request.TriggeredBy,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.FixturePipelineRuns.Add(existing);
        }

        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _hubContext.Clients.Group(AdminGroup).SendAsync(
                PipelineStatusUpdateEvent,
                new
                {
                    id = existing.Id,
                    status = existing.Status,
                    fixturesCaptured = existing.FixturesCaptured,
                    listingsExtracted = existing.ListingsExtracted,
                    modelsExtracted = existing.ModelsExtracted,
                    currentFixture = existing.CurrentFixture,
                    durationMs = existing.DurationMs,
                    errorMessage = existing.ErrorMessage,
                    timestamp = DateTime.UtcNow,
                    streamPhase = request.StreamPhase,
                    streamThinkingTokens = request.StreamThinkingTokens,
                    streamOutputTokens = request.StreamOutputTokens,
                    streamSpeed = request.StreamSpeed,
                    streamElapsed = request.StreamElapsed
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast PipelineStatusUpdate for run {RunId}",
                existing.Id);
        }

        return existing;
    }
}

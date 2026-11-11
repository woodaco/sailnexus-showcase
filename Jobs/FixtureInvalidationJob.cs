using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Fixtures;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Hangfire job that asks the Python scraper service to archive a promoted
/// fixture (move its directory under <c>fixtures/archived/</c>) when the
/// source listing has been removed or delisted.
/// </summary>
public class FixtureInvalidationJob
{
    private readonly IPromotedFixtureRepository _repo;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<FixtureInvalidationJob> _logger;

    public FixtureInvalidationJob(
        IPromotedFixtureRepository repo,
        IPythonScraperHttpClient pythonClient,
        IHubContext<ScraperHub> hubContext,
        ILogger<FixtureInvalidationJob> logger)
    {
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _pythonClient = pythonClient ?? throw new ArgumentNullException(nameof(pythonClient));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [AutomaticRetry(Attempts = 2)]
    [Queue("monitoring")]
    public async Task RunAsync(int promotedFixtureId, string reason)
    {
        var row = await _repo.GetByIdAsync(promotedFixtureId);
        if (row is null)
        {
            _logger.LogWarning("FixtureInvalidationJob: row {Id} not found", promotedFixtureId);
            return;
        }

        if (row.Status == PromotedFixtureStatus.Invalidated)
        {
            _logger.LogInformation("FixtureInvalidationJob: row {Id} already invalidated", row.Id);
            return;
        }

        using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(60));

        var payload = new
        {
            promoted_fixture_id = row.Id,
            site = row.Site,
            fixture_name = row.FixtureName,
            reason
        };

        try
        {
            var response = await client.PostAsJsonAsync(
                _pythonClient.BuildUrl("/api/v1/fixtures/invalidate"),
                payload);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    $"Python returned {(int)response.StatusCode}: {Trim(body, 500)}");
            }

            await _repo.MarkInvalidatedAsync(row.Id, reason);
            await BroadcastAsync(row.Id, reason);

            _logger.LogInformation(
                "FixtureInvalidationJob: invalidated row {Id} ({Site}/{Name}) reason={Reason}",
                row.Id, row.Site, row.FixtureName, reason);
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("FixtureInvalidationJob: Python timeout for row {Id}", row.Id);
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "FixtureInvalidationJob: Python unreachable for row {Id}", row.Id);
            throw;
        }
    }

    private async Task BroadcastAsync(int promotedFixtureId, string reason)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Fixtures.FixturePromotionInvalidated, new
            {
                promotedFixtureId,
                reason,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast FixturePromotionInvalidated for {Id}", promotedFixtureId);
        }
    }

    private static string Trim(string input, int max)
        => string.IsNullOrEmpty(input) ? string.Empty : (input.Length <= max ? input : input[..max]);
}

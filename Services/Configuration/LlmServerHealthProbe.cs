using SailNexus.DTOs.Configuration;
using System.Text.Json;

namespace SailNexus.Services.Configuration;

/// <inheritdoc />
public class LlmServerHealthProbe : ILlmServerHealthProbe
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<LlmServerHealthProbe> _logger;

    public LlmServerHealthProbe(IHttpClientFactory httpClientFactory, ILogger<LlmServerHealthProbe> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ServerTestResult> TestLlmConnectionAsync(string baseUrl, string? apiKey = null, CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        string? version = null;
        List<string>? models = null;
        string? errorMessage = null;
        bool isHealthy = false;

        HttpRequestMessage AuthedGet(string url)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(apiKey))
            {
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            }
            return req;
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            // Probe /v1/models, /api/version, /api/tags in parallel. A given
            // server only speaks one of these dialects, so two will fast-fail
            // with 404 while one succeeds — total wall time tracks the
            // successful endpoint's latency, not 3× the unreachable one.
            var openAiTask = ProbeOpenAiModelsAsync(client, baseUrl, AuthedGet, cancellationToken);
            var versionTask = ProbeOllamaVersionAsync(client, baseUrl, AuthedGet, cancellationToken);
            var tagsTask = ProbeOllamaTagsAsync(client, baseUrl, AuthedGet, cancellationToken);

            await Task.WhenAll(openAiTask, versionTask, tagsTask).ConfigureAwait(false);

            var openAiModels = await openAiTask.ConfigureAwait(false);
            version = await versionTask.ConfigureAwait(false);
            var tagsModels = await tagsTask.ConfigureAwait(false);

            if (openAiModels is { Count: > 0 })
            {
                models = openAiModels;
                isHealthy = true;
            }
            else if (tagsModels is { Count: > 0 })
            {
                models = tagsModels;
                isHealthy = true;
            }
            else if (openAiModels is not null || tagsModels is not null || !string.IsNullOrEmpty(version))
            {
                // Reachable but empty model list — still mark healthy so the
                // admin UI doesn't flag a brand-new server as offline.
                isHealthy = true;
                models = openAiModels ?? tagsModels ?? new List<string>();
            }

            stopwatch.Stop();

            if (!isHealthy)
            {
                errorMessage = "Server did not respond to any known API format (/v1/models, /api/version, /api/tags)";
            }
        }
        catch (TaskCanceledException)
        {
            stopwatch.Stop();
            errorMessage = "Connection timed out";
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            errorMessage = $"Connection failed: {ex.Message}";
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            errorMessage = $"Unexpected error: {ex.Message}";
            _logger.LogError(ex, "Unexpected error testing LLM connection to {Url}", baseUrl);
        }

        return new ServerTestResult
        {
            IsHealthy = isHealthy,
            ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
            ErrorMessage = errorMessage,
            LoadedModels = models,
            ServerVersion = version,
            TestedAt = DateTime.UtcNow
        };
    }

    private async Task<List<string>?> ProbeOpenAiModelsAsync(
        HttpClient client, string baseUrl, Func<string, HttpRequestMessage> authedGet, CancellationToken cancellationToken)
    {
        try
        {
            using var req = authedGet($"{baseUrl}/v1/models");
            using var response = await client.SendAsync(req, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(content);
            if (!doc.RootElement.TryGetProperty("data", out var dataArray)
                || dataArray.ValueKind != JsonValueKind.Array)
                return null;
            var models = new List<string>();
            foreach (var model in dataArray.EnumerateArray())
            {
                if (model.TryGetProperty("id", out var idProp))
                    models.Add(idProp.GetString() ?? "unknown");
            }
            return models;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (JsonException) { return null; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error probing {BaseUrl}/v1/models", baseUrl);
            return null;
        }
    }

    private async Task<string?> ProbeOllamaVersionAsync(
        HttpClient client, string baseUrl, Func<string, HttpRequestMessage> authedGet, CancellationToken cancellationToken)
    {
        try
        {
            using var req = authedGet($"{baseUrl}/api/version");
            using var response = await client.SendAsync(req, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(content);
            return doc.RootElement.TryGetProperty("version", out var versionProp)
                ? versionProp.GetString()
                : null;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (JsonException) { return null; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error probing {BaseUrl}/api/version", baseUrl);
            return null;
        }
    }

    private async Task<List<string>?> ProbeOllamaTagsAsync(
        HttpClient client, string baseUrl, Func<string, HttpRequestMessage> authedGet, CancellationToken cancellationToken)
    {
        try
        {
            using var req = authedGet($"{baseUrl}/api/tags");
            using var response = await client.SendAsync(req, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(content);
            if (!doc.RootElement.TryGetProperty("models", out var modelsProp)
                || modelsProp.ValueKind != JsonValueKind.Array)
                return null;
            var models = new List<string>();
            foreach (var model in modelsProp.EnumerateArray())
            {
                if (model.TryGetProperty("name", out var nameProp))
                    models.Add(nameProp.GetString() ?? "unknown");
            }
            return models;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (JsonException) { return null; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error probing {BaseUrl}/api/tags", baseUrl);
            return null;
        }
    }
}

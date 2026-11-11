using SailNexus.DTOs.Common;
using SailNexus.DTOs.Llm;
using System.Text.Json;

namespace SailNexus.Services.Integration;

/// <summary>
/// Implementation of <see cref="ILlmRouterClient"/>. Replaces the Router
/// slice of the old PythonLlmClient god partial.
/// </summary>
public class LlmRouterClient : ILlmRouterClient
{
    private readonly PythonLlmClientHttp _http;
    private readonly ILogger<LlmRouterClient> _logger;

    public LlmRouterClient(
        PythonLlmClientHttp http,
        ILogger<LlmRouterClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<string?> GetRouterStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var request = _http.CreateRequestWithAuth(HttpMethod.Get, "/api/v1/llm/router/status");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }
            return await response.Content.ReadAsStringAsync(cts.Token);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("GetRouterStatusAsync failed: {Error}", ex.Message);
            return null;
        }
    }

    public async Task<LlmLoadBalancerMetricsDto?> GetLoadBalancerMetricsAsync()
    {
        try
        {
            var request = _http.CreateRequestWithAuth(HttpMethod.Get, "/api/v1/llm/router/metrics");
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Router metrics endpoint returned {StatusCode}", response.StatusCode);
                return null;
            }

            var body = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (!root.TryGetProperty("success", out var successEl) || !successEl.GetBoolean())
            {
                return null;
            }

            var dto = new LlmLoadBalancerMetricsDto
            {
                ActiveWorkers = PythonLlmJsonHelpers.ReadInt(root, "active_workers"),
                TotalWorkers = PythonLlmJsonHelpers.ReadInt(root, "total_workers"),
                QueueDepth = PythonLlmJsonHelpers.ReadInt(root, "queue_depth"),
                ActiveRequests = PythonLlmJsonHelpers.ReadInt(root, "active_requests"),
                AvgDurationMs = PythonLlmJsonHelpers.ReadDecimal(root, "avg_duration_ms") ?? 0m,
                SuccessRate = PythonLlmJsonHelpers.ReadDecimal(root, "success_rate") ?? 0m,
                MemoryPercent = PythonLlmJsonHelpers.ReadDecimal(root, "memory_percent"),
                Strategy = PythonLlmJsonHelpers.ReadString(root, "strategy") ?? string.Empty,
                AsOfUtc = PythonLlmJsonHelpers.ReadDateTime(root, "as_of_utc") ?? DateTime.UtcNow,
            };

            if (root.TryGetProperty("servers", out var serversEl) && serversEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in serversEl.EnumerateArray())
                {
                    dto.Servers.Add(new LlmServerMetricDto
                    {
                        ServerId = PythonLlmJsonHelpers.ReadInt(s, "server_id"),
                        Name = PythonLlmJsonHelpers.ReadString(s, "name") ?? string.Empty,
                        Url = PythonLlmJsonHelpers.ReadString(s, "url") ?? string.Empty,
                        QueueDepth = PythonLlmJsonHelpers.ReadInt(s, "queue_depth"),
                        Active = PythonLlmJsonHelpers.ReadInt(s, "active"),
                        AvgDurationMs = PythonLlmJsonHelpers.ReadDecimal(s, "avg_duration_ms") ?? 0m,
                        SuccessRate = PythonLlmJsonHelpers.ReadDecimal(s, "success_rate") ?? 0m,
                        IsHealthy = s.TryGetProperty("is_healthy", out var ihEl) && ihEl.ValueKind == JsonValueKind.True,
                        CircuitState = PythonLlmJsonHelpers.ReadString(s, "circuit_state") ?? string.Empty,
                        CpuPercent = PythonLlmJsonHelpers.ReadDecimal(s, "cpu_percent"),
                        MemoryPercent = PythonLlmJsonHelpers.ReadDecimal(s, "memory_percent"),
                        GpuMemoryPercent = PythonLlmJsonHelpers.ReadDecimal(s, "gpu_memory_percent"),
                    });
                }
            }

            return dto;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("GetLoadBalancerMetricsAsync failed: {Error}", ex.Message);
            return null;
        }
    }

    public async Task<bool> PingRouterAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var request = _http.CreateRequestWithAuth(HttpMethod.Get, "/api/v1/llm/router/health");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            var json = JsonSerializer.Deserialize<JsonElement>(body);
            return json.TryGetProperty("healthy", out var healthy) && healthy.GetBoolean();
        }
        catch (Exception ex)
        {
            _logger.LogDebug("PingRouterAsync failed: {Error}", ex.Message);
            return false;
        }
    }

    public async Task<bool> ResetRouterCircuitAsync(int serverId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = _http.CreateRequestWithAuth(HttpMethod.Post, $"/api/v1/llm/router/reset/{serverId}");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            var json = JsonSerializer.Deserialize<JsonElement>(body);
            return json.TryGetProperty("success", out var success) && success.GetBoolean();
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ResetRouterCircuitAsync failed: {Error}", ex.Message);
            return false;
        }
    }

    public async Task<int> ResetAllRouterCircuitsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var request = _http.CreateRequestWithAuth(HttpMethod.Post, "/api/v1/llm/router/reset-all");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return 0;
            }
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            var json = JsonSerializer.Deserialize<JsonElement>(body);
            if (json.TryGetProperty("reset_count", out var count) && count.ValueKind == JsonValueKind.Number)
            {
                return count.GetInt32();
            }
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("ResetAllRouterCircuitsAsync failed: {Error}", ex.Message);
            return 0;
        }
    }
}

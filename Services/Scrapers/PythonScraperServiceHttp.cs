using Polly;
using Polly.CircuitBreaker;
using Polly.Extensions.Http;
using Polly.Timeout;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using SailNexus.Utilities;
using System.Net;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Shared HTTP + Polly + concurrency-gate helper used by the narrow
/// Python-scraper client implementations (Health, Workers, Crawl4Ai
/// sessions, Boat scraping, Ops/data extraction). Owns the typed HttpClient
/// registered via <c>AddHttpClient&lt;PythonScraperServiceHttp&gt;</c> so
/// the existing "python-scraper-service" name + PythonScraperAuthHandler
/// pipeline + circuit-breaker state are preserved verbatim after T-0688
/// Wave D killed the god <c>PythonScraperService</c> partial class.
///
/// Scoped lifetime — but the singleton-state pieces (circuit breaker,
/// settings-change subscription) work correctly per request scope because
/// the HttpClient pool keeps the underlying handler chain stable across
/// scopes. The circuit breaker is rebuilt on every scope creation, which
/// is acceptable since the failure-count threshold is intentionally low
/// (5 consecutive failures) — Python service downtime is detected within
/// seconds either way.
/// </summary>
public sealed class PythonScraperServiceHttp : IDisposable
{
    private readonly ILogger<PythonScraperServiceHttp> _logger;
    private readonly IAsyncPolicy<HttpResponseMessage> _circuitBreakerPolicy;
    // No `volatile` modifier — field is published via Volatile.Write and read
    // via Volatile.Read at every consumer.
    private IAsyncPolicy<HttpResponseMessage> _resilientPolicy;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly IScraperConcurrencyGate _concurrencyGate;

    public HttpClient HttpClient { get; }
    public IPythonScraperHttpClient PythonClient => _pythonClient;

    public PythonScraperServiceHttp(
        HttpClient httpClient,
        IPythonScraperHttpClient pythonClient,
        ILogger<PythonScraperServiceHttp> logger,
        ISystemSettingsLiveStore liveStore,
        IScraperConcurrencyGate concurrencyGate)
    {
        HttpClient = httpClient;
        _pythonClient = pythonClient;
        _logger = logger;
        _liveStore = liveStore;
        _concurrencyGate = concurrencyGate;

        // BaseAddress + auth handler are wired by AddHttpClient<PythonScraperServiceHttp>
        // in ServiceCollectionExtensions. Delegate timeout enforcement to the Polly
        // TimeoutPolicy below — it is rebuilt from SystemSettings.DefaultTimeout
        // whenever the admin updates the setting. HttpClient.Timeout is immutable
        // after the first request, so we set it to Infinite to get out of the way.
        HttpClient.Timeout = Timeout.InfiniteTimeSpan;

        // Circuit breaker is built ONCE per helper instance and persisted across
        // rebuilds. It tracks state (open/half-open/closed) and recreating it on
        // every settings change would lose that state, defeating the purpose.
        _circuitBreakerPolicy = HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => !r.IsSuccessStatusCode && r.StatusCode >= HttpStatusCode.InternalServerError)
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (result, duration) =>
                {
                    _logger.LogError("Python service circuit breaker opened for {Duration}s. Error: {Error}",
                        duration.TotalSeconds, result.Exception?.Message ?? result.Result?.StatusCode.ToString());
                },
                onReset: () =>
                {
                    _logger.LogInformation("Python service circuit breaker reset, operations resumed");
                },
                onHalfOpen: () =>
                {
                    _logger.LogInformation("Python service circuit breaker half-open, testing connection");
                });

        _resilientPolicy = BuildResilientPolicy(_liveStore.Current, _circuitBreakerPolicy, _logger);

        // React to admin settings changes by rebuilding the retry+timeout
        // wrapper with the new values. The circuit breaker stays the same
        // instance so its state is preserved across rebuilds.
        _liveStore.Changed += OnSettingsChanged;
    }

    public void Dispose()
    {
        _liveStore.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged(SystemSettings settings)
    {
        var rebuilt = BuildResilientPolicy(settings, _circuitBreakerPolicy, _logger);
        Volatile.Write(ref _resilientPolicy, rebuilt);
        _logger.LogInformation(
            "PythonScraperServiceHttp Polly rebuilt: DefaultTimeout={Timeout}s, RetryAttempts={Retry}",
            settings.DefaultTimeout, settings.RetryAttempts);
    }

    /// <summary>
    /// Builds the per-call resilience pipeline (timeout + retry, wrapped by
    /// the singleton circuit breaker) from the current SystemSettings.
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> BuildResilientPolicy(
        SystemSettings settings,
        IAsyncPolicy<HttpResponseMessage> circuitBreaker,
        ILogger logger)
    {
        var perCallTimeoutSeconds = Math.Max(1, settings.DefaultTimeout);
        var timeoutPolicy = Policy.TimeoutAsync<HttpResponseMessage>(
            TimeSpan.FromSeconds(perCallTimeoutSeconds),
            TimeoutStrategy.Pessimistic);

        var maxRetries = Math.Max(0, settings.RetryAttempts);
        var retryPolicy = HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .OrResult(r => !r.IsSuccessStatusCode && IsRetryableStatusCode(r.StatusCode))
            .WaitAndRetryAsync(
                retryCount: maxRetries,
                sleepDurationProvider: retryAttempt =>
                {
                    var delay = TimeSpan.FromSeconds(Math.Pow(2, retryAttempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
                    return delay > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : delay;
                },
                onRetry: (outcome, duration, retryCount, context) =>
                {
                    var exception = outcome.Exception;
                    var result = outcome.Result;
                    var statusCode = result?.StatusCode.ToString() ?? "N/A";
                    var errorMessage = exception?.Message ?? $"HTTP {statusCode}";

                    logger.LogWarning("Python service retry attempt {RetryCount}/{MaxRetries} after {Duration}ms delay. Error: {Error}",
                        retryCount, maxRetries, duration.TotalMilliseconds, errorMessage);
                });

        // Wrap order: Circuit Breaker (outermost) -> Retry -> Timeout (innermost)
        return Policy.WrapAsync(circuitBreaker, retryPolicy, timeoutPolicy);
    }

    private static bool IsRetryableStatusCode(HttpStatusCode statusCode)
    {
        return statusCode == HttpStatusCode.RequestTimeout ||
               statusCode == HttpStatusCode.TooManyRequests ||
               statusCode == HttpStatusCode.BadGateway ||
               statusCode == HttpStatusCode.ServiceUnavailable ||
               statusCode == HttpStatusCode.GatewayTimeout ||
               statusCode == HttpStatusCode.InternalServerError;
    }

    /// <summary>
    /// Executes <paramref name="httpCall"/> under the Polly pipeline.
    /// Acquires a scraper-concurrency lease for the call duration when
    /// <paramref name="gateTag"/> is non-null. Throws
    /// <see cref="PythonServiceUnavailableException"/> /
    /// <see cref="PythonServiceAuthenticationException"/> on terminal
    /// failures so callers can surface a structured error.
    /// </summary>
    public async Task<T?> ExecuteWithResilienceAsync<T>(
        Func<Task<HttpResponseMessage>> httpCall,
        string operationName,
        string? gateTag = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Executing Python service operation: {Operation}", operationName);

        IDisposable? lease = null;
        if (gateTag != null)
        {
            lease = await _concurrencyGate.AcquireAsync(gateTag, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return await ExecuteWithResilienceCoreAsync<T>(httpCall, operationName);
        }
        finally
        {
            lease?.Dispose();
        }
    }

    private async Task<T?> ExecuteWithResilienceCoreAsync<T>(
        Func<Task<HttpResponseMessage>> httpCall,
        string operationName)
    {
        HttpResponseMessage response;
        try
        {
            // Snapshot the current policy — it may be rebuilt mid-flight by
            // SettingsChanged, but each call uses a stable reference.
            var policy = Volatile.Read(ref _resilientPolicy);
            response = await policy.ExecuteAsync(async () =>
            {
                var result = await httpCall();
                if (!result.IsSuccessStatusCode)
                {
                    var errorContent = await result.Content.ReadAsStringAsync();
                    _logger.LogWarning("Python service {Operation} failed with {StatusCode}: {Error}",
                        operationName, result.StatusCode, errorContent);
                }
                return result;
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python service {Operation} connection failed: {Error}", operationName, ex.Message);
            throw new PythonServiceUnavailableException(
                $"Python scraper service is unreachable during '{operationName}': {ex.Message}", ex);
        }
        catch (BrokenCircuitException ex)
        {
            _logger.LogWarning("Python service {Operation} circuit breaker is open: {Error}", operationName, ex.Message);
            throw new PythonServiceUnavailableException(
                $"Python scraper service circuit breaker is open during '{operationName}': {ex.Message}", ex);
        }
        catch (TimeoutRejectedException ex)
        {
            _logger.LogWarning("Python service {Operation} timed out: {Error}", operationName, ex.Message);
            throw new PythonServiceUnavailableException(
                $"Python scraper service timed out during '{operationName}': {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException || ex.CancellationToken == default)
        {
            _logger.LogWarning("Python service {Operation} HTTP request timed out: {Error}", operationName, ex.Message);
            throw new PythonServiceUnavailableException(
                $"Python scraper service HTTP request timed out during '{operationName}': {ex.Message}", ex);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.LogWarning("Python service {Operation} authentication failed, API key may be missing or invalid", operationName);
            throw new PythonServiceAuthenticationException(
                $"Python scraper service authentication failed during '{operationName}' - API key may be missing or invalid");
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("Python service {Operation} failed with status {StatusCode}: {Error}",
                operationName, response.StatusCode, errorContent);
            throw new PythonServiceUnavailableException(
                $"Python scraper service returned {response.StatusCode} during '{operationName}': {errorContent}");
        }

        var json = await response.Content.ReadAsStringAsync();

        if (typeof(T) == typeof(string))
        {
            return (T)(object)json;
        }
        else if (typeof(T) == typeof(byte[]))
        {
            return (T)(object)await response.Content.ReadAsByteArrayAsync();
        }

        var result = JsonSerializer.Deserialize<T>(json);
        _logger.LogDebug("Python service {Operation} completed successfully", operationName);
        return result;
    }
}

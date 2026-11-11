using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using SailNexus.Models.Scrapers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for handling scraper errors with retry, circuit breaker, and fallback mechanisms.
/// Following IDesign methodology - this service handles pure error processing logic.
/// Database operations are handled by IScraperErrorBoundaryManager.
/// </summary>
public class ScraperErrorBoundaryService : IScraperErrorBoundaryService
{
    private readonly ILogger<ScraperErrorBoundaryService> _logger;

    // Error tracking per scraper (in-memory)
    private readonly ConcurrentDictionary<int, ScraperErrorStatistics> _errorStats = new();

    // Circuit breakers per scraper
    private readonly ConcurrentDictionary<int, IAsyncPolicy> _circuitBreakers = new();

    // Recovery attempts tracking
    private readonly ConcurrentDictionary<int, DateTime> _lastRecoveryAttempt = new();

    private static readonly TimeSpan RecoveryThrottleInterval = TimeSpan.FromMinutes(5);

    public ScraperErrorBoundaryService(ILogger<ScraperErrorBoundaryService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScraperOperationResult<T>> ExecuteWithFallbackAsync<T>(
        Func<Task<T>> primaryOperation,
        Func<Task<T>>? fallbackOperation,
        ScraperOperationContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new ScraperOperationResult<T>
        {
            Metadata = new Dictionary<string, object>(context.Metadata)
        };

        try
        {
            _logger.LogDebug("Executing scraper operation {OperationType} for scraper {ScraperConfigurationId}",
                context.OperationType, context.ScraperConfigurationId);

            // Try primary operation first
            var primaryResult = await ExecuteWithRetryAsync(primaryOperation, context, 2).ConfigureAwait(false);
            if (primaryResult.Success)
            {
                result.Data = primaryResult.Data;
                result.Success = true;
            }
            else
            {
                throw primaryResult.Error ?? new Exception("Primary operation failed");
            }

            _logger.LogDebug("Primary operation succeeded for scraper {ScraperConfigurationId}", context.ScraperConfigurationId);
            RecordSuccess(context.ScraperConfigurationId);
        }
        catch (Exception primaryError)
        {
            _logger.LogWarning(primaryError, "Primary operation failed for scraper {ScraperConfigurationId}: {Error}",
                context.ScraperConfigurationId, primaryError.Message);

            result.Error = primaryError;
            result.ErrorMessage = primaryError.Message;
            result.ErrorCategory = ClassifyError(primaryError);

            // Record failure
            RecordFailure(context.ScraperConfigurationId, primaryError);

            // Try fallback if available and allowed
            if (fallbackOperation != null && context.AllowFallback)
            {
                try
                {
                    _logger.LogInformation("Attempting fallback operation for scraper {ScraperConfigurationId}", context.ScraperConfigurationId);

                    var fallbackResult = await ExecuteWithRetryAsync(fallbackOperation, context, 1).ConfigureAwait(false);
                    if (fallbackResult.Success)
                    {
                        result.Data = fallbackResult.Data;
                        result.Success = true;
                        result.UsedFallback = true;
                    }
                    else
                    {
                        throw fallbackResult.Error ?? new Exception("Fallback operation failed");
                    }

                    _logger.LogInformation("Fallback operation succeeded for scraper {ScraperConfigurationId}", context.ScraperConfigurationId);
                }
                catch (Exception fallbackError)
                {
                    _logger.LogError(fallbackError, "Fallback operation also failed for scraper {ScraperConfigurationId}: {Error}",
                        context.ScraperConfigurationId, fallbackError.Message);

                    result.Error = fallbackError;
                    result.ErrorMessage = $"Primary: {primaryError.Message}; Fallback: {fallbackError.Message}";
                    result.Success = false;

                    RecordFailure(context.ScraperConfigurationId, fallbackError);
                }
            }
            else
            {
                result.Success = false;
            }
        }
        finally
        {
            stopwatch.Stop();
            result.ElapsedTime = stopwatch.Elapsed;

            _logger.LogDebug("Scraper operation {OperationType} for scraper {ScraperConfigurationId} completed in {ElapsedMs}ms. Success: {Success}, UsedFallback: {UsedFallback}",
                context.OperationType, context.ScraperConfigurationId, stopwatch.ElapsedMilliseconds, result.Success, result.UsedFallback);
        }

        return result;
    }

    public async Task<ScraperOperationResult<T>> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        ScraperOperationContext context,
        int maxRetries = 3)
    {
        var circuitBreaker = GetOrCreateCircuitBreaker(context.ScraperConfigurationId);
        var stopwatch = Stopwatch.StartNew();
        var result = new ScraperOperationResult<T>();

        try
        {
            // Define retry policy
            var retryPolicy = Policy
                .Handle<Exception>(ex => IsRetryableException(ex))
                .WaitAndRetryAsync(
                    retryCount: maxRetries,
                    sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                    onRetry: (outcome, timespan, retryCount, pollyContext) =>
                    {
                        _logger.LogWarning("Retry attempt {RetryCount}/{MaxRetries} for scraper {ScraperConfigurationId} after {Delay}ms",
                            retryCount, maxRetries, context.ScraperConfigurationId, timespan.TotalMilliseconds);
                        result.RetryCount = retryCount;
                    });

            // Define timeout policy
            var timeoutPolicy = Policy.TimeoutAsync(context.Timeout, TimeoutStrategy.Pessimistic);

            // Combine policies
            var combinedPolicy = Policy.WrapAsync(retryPolicy, timeoutPolicy, circuitBreaker);

            result.Data = await combinedPolicy.ExecuteAsync(async () =>
            {
                return await operation().ConfigureAwait(false);
            });

            result.Success = true;
            return result;
        }
        catch (BrokenCircuitException ex)
        {
            _logger.LogError("Circuit breaker is open for scraper {ScraperConfigurationId}", context.ScraperConfigurationId);
            result.Error = ex;
            result.ErrorMessage = "Service temporarily unavailable due to repeated failures";
            result.ErrorCategory = "CircuitBreakerOpen";
            result.Success = false;
            return result;
        }
        catch (TimeoutRejectedException ex)
        {
            _logger.LogError("Operation timed out for scraper {ScraperConfigurationId} after {Timeout}s",
                context.ScraperConfigurationId, context.Timeout.TotalSeconds);
            result.Error = ex;
            result.ErrorMessage = $"Operation timed out after {context.Timeout.TotalSeconds}s";
            result.ErrorCategory = "Timeout";
            result.Success = false;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Operation failed for scraper {ScraperConfigurationId} after {RetryCount} retries: {Error}",
                context.ScraperConfigurationId, result.RetryCount, ex.Message);
            result.Error = ex;
            result.ErrorMessage = ex.Message;
            result.ErrorCategory = ClassifyError(ex);
            result.Success = false;
            return result;
        }
        finally
        {
            stopwatch.Stop();
            result.ElapsedTime = stopwatch.Elapsed;
        }
    }

    public string ClassifyError(Exception exception)
    {
        return exception switch
        {
            HttpRequestException _ => "Network",
            SocketException _ => "Network",
            TimeoutException _ => "Timeout",
            TimeoutRejectedException _ => "Timeout",
            TaskCanceledException _ => "Timeout",
            BrokenCircuitException _ => "CircuitBreakerOpen",
            _ when exception.Message.Contains("bot", StringComparison.OrdinalIgnoreCase) => "BotDetection",
            _ when exception.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase) => "RateLimit",
            _ when exception.Message.Contains("429") => "RateLimit",
            _ when exception.Message.Contains("403") => "BotDetection",
            _ when exception.Message.Contains("process", StringComparison.OrdinalIgnoreCase) => "ProcessCrash",
            _ => "Unknown"
        };
    }

    public ScraperErrorCode ClassifyErrorCode(Exception exception)
    {
        return exception switch
        {
            HttpRequestException => ScraperErrorCode.NetworkError,
            SocketException => ScraperErrorCode.ConnectionRefused,
            TimeoutException => ScraperErrorCode.TimeoutError,
            TaskCanceledException => ScraperErrorCode.TimeoutError,
            BrokenCircuitException => ScraperErrorCode.HeartbeatTimeout,
            _ when exception.Message.Contains("bot", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.BotDetection,
            _ when exception.Message.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.CloudflareBlock,
            _ when exception.Message.Contains("captcha", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.CaptchaRequired,
            _ when exception.Message.Contains("429") => ScraperErrorCode.Http429,
            _ when exception.Message.Contains("403") => ScraperErrorCode.Http403,
            _ when exception.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.RateLimit,
            _ when exception.Message.Contains("crash", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.ProcessCrash,
            _ when exception.Message.Contains("browser", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.BrowserCrash,
            _ when exception.Message.Contains("llm", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.LlmError,
            _ when exception.Message.Contains("json", StringComparison.OrdinalIgnoreCase) => ScraperErrorCode.JsonParseError,
            _ => ScraperErrorCode.Unknown
        };
    }

    public RecoveryStrategy DetermineRecoveryStrategy(Exception error, ScraperErrorStatistics stats)
    {
        var errorCategory = ClassifyError(error);

        _logger.LogDebug("Determining recovery strategy for error category {ErrorCategory}, error rate {ErrorRate:P2}",
            errorCategory, stats.ErrorRate);

        return errorCategory switch
        {
            "Network" when stats.ErrorRate < 0.3 => RecoveryStrategy.Retry,
            "Timeout" when stats.ErrorRate < 0.5 => RecoveryStrategy.Retry,
            "BotDetection" => RecoveryStrategy.FallbackToDifferentScraper,
            "RateLimit" => RecoveryStrategy.TemporaryDisable,
            "ProcessCrash" => RecoveryStrategy.RestartProcess,
            "CircuitBreakerOpen" => RecoveryStrategy.UseCache,
            _ when stats.ErrorRate > 0.8 => RecoveryStrategy.SwitchToManualMode,
            _ when stats.ErrorRate > 0.5 => RecoveryStrategy.TemporaryDisable,
            _ => RecoveryStrategy.Retry
        };
    }

    public void RecordSuccess(int scraperId)
    {
        var stats = _errorStats.GetOrAdd(scraperId, _ => new ScraperErrorStatistics { ScraperConfigurationId = scraperId });
        Interlocked.Increment(ref stats._totalRequests);

        // Circuit breaker will reset automatically on successful calls
    }

    public void RecordFailure(int scraperId, Exception error)
    {
        var stats = _errorStats.GetOrAdd(scraperId, _ => new ScraperErrorStatistics { ScraperConfigurationId = scraperId });
        Interlocked.Increment(ref stats._totalRequests);
        Interlocked.Increment(ref stats._failedRequests);
        stats.LastError = DateTime.UtcNow;

        var errorCategory = ClassifyError(error);
        stats.ErrorsByCategory.AddOrUpdate(errorCategory, 1, (_, count) => count + 1);
    }

    public bool CanAttemptRecovery(int scraperId)
    {
        if (_lastRecoveryAttempt.TryGetValue(scraperId, out var lastAttempt))
        {
            return DateTime.UtcNow - lastAttempt >= RecoveryThrottleInterval;
        }
        return true;
    }

    public void RecordRecoveryAttempt(int scraperId)
    {
        _lastRecoveryAttempt[scraperId] = DateTime.UtcNow;
    }

    public ScraperErrorStatistics GetInMemoryStatistics(int scraperId)
    {
        return _errorStats.GetOrAdd(scraperId, _ => new ScraperErrorStatistics { ScraperConfigurationId = scraperId });
    }

    // Private Helper Methods

    private IAsyncPolicy GetOrCreateCircuitBreaker(int scraperId)
    {
        return _circuitBreakers.GetOrAdd(scraperId, _ =>
            Policy
                .Handle<Exception>()
                .CircuitBreakerAsync(
                    exceptionsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromMinutes(2),
                    onBreak: (exception, timespan) =>
                    {
                        _logger.LogWarning("Circuit breaker opened for scraper {ScraperConfigurationId} for {Duration}s",
                            scraperId, timespan.TotalSeconds);
                    },
                    onReset: () =>
                    {
                        _logger.LogInformation("Circuit breaker reset for scraper {ScraperConfigurationId}", scraperId);
                    }));
    }

    private bool IsRetryableException(Exception exception)
    {
        return exception switch
        {
            HttpRequestException _ => true,
            SocketException _ => true,
            TaskCanceledException ex when !ex.CancellationToken.IsCancellationRequested => true, // Timeout, not cancellation
            TimeoutException _ => true,
            _ when exception.Message.Contains("500") => true,
            _ when exception.Message.Contains("502") => true,
            _ when exception.Message.Contains("503") => true,
            _ when exception.Message.Contains("504") => true,
            _ => false
        };
    }
}

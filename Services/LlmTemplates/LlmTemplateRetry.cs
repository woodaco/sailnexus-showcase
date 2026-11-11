using System.Net.Sockets;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Exponential-backoff retry shared across the three narrow LLM-template
/// services produced by the T-0688 split. Previously a private partial
/// method on the LlmTemplateGenerationService god-class.
/// </summary>
internal static class LlmTemplateRetry
{
    public static async Task<T> ExecuteWithRetryAsync<T>(
        ILogger logger,
        Func<Task<T>> operation,
        string operationName,
        int maxRetries = 3,
        int baseDelayMs = 1000,
        int maxDelayMs = 30000)
    {
        var attempt = 0;
        Exception? lastException = null;

        while (attempt <= maxRetries)
        {
            try
            {
                if (attempt > 0)
                {
                    logger.LogWarning("Retrying {OperationName}, attempt {Attempt}/{MaxRetries}",
                        operationName, attempt, maxRetries);
                }

                var result = await operation();

                if (attempt > 0)
                {
                    logger.LogInformation("Successfully completed {OperationName} after {Attempt} retries",
                        operationName, attempt);
                }

                return result;
            }
            catch (Exception ex) when (attempt < maxRetries && IsRetriableException(ex))
            {
                lastException = ex;
                attempt++;

                var delay = Math.Min(
                    (int)(baseDelayMs * Math.Pow(2, attempt - 1)),
                    maxDelayMs);

                // Add jitter (±25% of delay)
                var jitter = Random.Shared.Next(-delay / 4, delay / 4);
                delay = Math.Max(100, delay + jitter);

                logger.LogWarning(ex,
                    "Failed {OperationName} on attempt {Attempt}/{MaxRetries}, retrying in {Delay}ms. Error: {Error}",
                    operationName, attempt, maxRetries, delay, ex.Message);

                await Task.Delay(delay);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex,
                    "Failed {OperationName} on attempt {Attempt}/{MaxRetries} with non-retriable error: {Error}",
                    operationName, attempt + 1, maxRetries, ex.Message);

                return default!; // Return default instead of throwing
            }
        }

        logger.LogDebug(lastException,
            "Failed {OperationName} after {MaxRetries} attempts, giving up",
            operationName, maxRetries);

        return default!; // Return default instead of throwing
    }

    private static bool IsRetriableException(Exception ex)
    {
        return ex switch
        {
            HttpRequestException => true,
            TaskCanceledException => true,
            SocketException => true,
            TimeoutException => true,
            InvalidOperationException when ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) => true,
            InvalidOperationException when ex.Message.Contains("connection", StringComparison.OrdinalIgnoreCase) => true,
            InvalidOperationException when ex.Message.Contains("network", StringComparison.OrdinalIgnoreCase) => true,
            _ => false
        };
    }
}

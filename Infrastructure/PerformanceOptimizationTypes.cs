namespace SailNexus.Infrastructure;

public enum CacheOperation
{
    Hit,
    Miss,
    Set,
    Remove,
    Clear
}

public class CacheHealthStatus
{
    public bool IsHealthy { get; set; }
    public long TotalHits { get; set; }
    public long TotalMisses { get; set; }
    public long TotalWrites { get; set; }
    public long TotalErrors { get; set; }
    public double HitRate { get; set; }
    public long CompressionSavings { get; set; }
    public int L1CacheCount { get; set; }
    public int BatchQueueSize { get; set; }
    public DateTime LastUpdated { get; set; }
    public long RedisMemoryUsage { get; set; }
    public int ConnectedClients { get; set; }
    public bool IsConnected { get; set; }
    public TimeSpan ResponseTime { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PerformanceTimer : IDisposable
{
    private readonly string _operationName;
    private readonly Action<string, long> _recordMetric;
    private readonly System.Diagnostics.Stopwatch _stopwatch;

    public PerformanceTimer(string operationName, Action<string, long> recordMetric)
    {
        _operationName = operationName;
        _recordMetric = recordMetric;
        _stopwatch = System.Diagnostics.Stopwatch.StartNew();
    }

    public void Dispose()
    {
        _stopwatch.Stop();
        _recordMetric?.Invoke(_operationName, _stopwatch.ElapsedMilliseconds);
    }
}

/// <summary>
/// SocketsHttpHandler pool policy for object pooling
/// </summary>
public class SocketsHttpHandlerPoolPolicy : Microsoft.Extensions.ObjectPool.IPooledObjectPolicy<System.Net.Http.SocketsHttpHandler>
{
    private readonly IConfiguration _configuration;

    public SocketsHttpHandlerPoolPolicy(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public System.Net.Http.SocketsHttpHandler Create()
    {
        return new System.Net.Http.SocketsHttpHandler()
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(_configuration.GetValue<int>("HttpClient:PooledConnectionLifetimeMinutes", 15)),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(_configuration.GetValue<int>("HttpClient:PooledConnectionIdleTimeoutMinutes", 5)),
            MaxConnectionsPerServer = _configuration.GetValue<int>("HttpClient:MaxConnectionsPerServer", 50),
            EnableMultipleHttp2Connections = true,
            ConnectTimeout = TimeSpan.FromSeconds(_configuration.GetValue<int>("HttpClient:ConnectTimeoutSeconds", 30)),
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };
    }

    public bool Return(System.Net.Http.SocketsHttpHandler obj)
    {
        // SocketsHttpHandler is designed to be reused
        return true;
    }
}


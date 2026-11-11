namespace SailNexus.Services.Integration;

/// <summary>
/// Default implementation of <see cref="IPythonScraperHttpClient"/>.
///
/// Delegates to the <c>"python-shared-client"</c> named <see cref="HttpClient"/>
/// registered in <c>ServiceCollectionExtensions</c>. That named client is
/// wired through <c>PythonScraperAuthHandler</c> (adds <c>X-API-Key</c>,
/// <c>X-Request-ID</c>, and request signatures for signed endpoints) and
/// the shared <c>SocketsHttpHandler</c> connection pool, so every
/// consumer of this abstraction gets the same auth + retry + pooling
/// story as the typed Python clients (<c>ILlmGenerationClient</c> et al,
/// <c>ISemanticSearchClient</c> / <c>ISemanticRecommendationsClient</c>, etc.).
///
/// Registered as a singleton. The factory it wraps is thread-safe.
/// </summary>
public class PythonScraperHttpClient : IPythonScraperHttpClient
{
    private const string NamedClientId = "python-shared-client";
    private const string DefaultBaseUrl = "http://python-scraper:8001";
    private const int DefaultTimeoutMinutes = 5;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public PythonScraperHttpClient(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public HttpClient CreateClient(TimeSpan? timeout = null)
    {
        // The named client already has BaseAddress, connection pool, and
        // the auth handler attached. Do NOT set X-API-Key here — the
        // handler adds it per request and duplicate headers cause the
        // Python side to concatenate them into a 130-char key.
        var client = _httpClientFactory.CreateClient(NamedClientId);

        // Always set an explicit per-call Timeout so a stalled Python
        // service can never hold an HttpClient open indefinitely. Caller
        // override wins; otherwise honor PythonScraperService:TimeoutMinutes
        // from configuration (default 5 minutes — matches appsettings.json).
        var configuredMinutes = _configuration.GetValue<int>(
            "PythonScraperService:TimeoutMinutes",
            DefaultTimeoutMinutes);
        client.Timeout = timeout ?? TimeSpan.FromMinutes(configuredMinutes);
        return client;
    }

    public string BuildUrl(string path)
    {
        var baseUrl = _configuration["PythonScraperService:BaseUrl"] ?? DefaultBaseUrl;
        if (string.IsNullOrEmpty(path))
        {
            return baseUrl;
        }
        return path.StartsWith("/", StringComparison.Ordinal)
            ? $"{baseUrl}{path}"
            : $"{baseUrl}/{path}";
    }
}

namespace SailNexus.Constants;

/// <summary>
/// SearXNG endpoint defaults. The deployed URL comes from the
/// <c>SEARXNG_BASE_URL</c> environment variable; the placeholder is only what a
/// fresh database holds until that variable is set (see .env.example).
/// </summary>
public static class SearxngDefaults
{
    /// <summary>Documented example host, used when no URL is configured.</summary>
    public const string PlaceholderBaseUrl = "http://searxng.example.internal:8568";

    /// <summary>Environment variable holding the real SearXNG base URL.</summary>
    public const string BaseUrlEnvVar = "SEARXNG_BASE_URL";

    /// <summary>
    /// Optional comma-separated list of previous default URLs. A stored URL that
    /// matches one of these (or the placeholder) is repointed to the configured
    /// URL on startup; an admin-entered custom URL is never touched.
    /// </summary>
    public const string StaleBaseUrlsEnvVar = "SEARXNG_STALE_BASE_URLS";

    /// <summary>The configured SearXNG base URL, or the placeholder when unset.</summary>
    public static string ResolveBaseUrl()
    {
        var configured = Environment.GetEnvironmentVariable(BaseUrlEnvVar);
        return string.IsNullOrWhiteSpace(configured)
            ? PlaceholderBaseUrl
            : configured.Trim().TrimEnd('/');
    }

    /// <summary>URLs that count as an unconfigured default rather than an admin choice.</summary>
    public static IReadOnlyList<string> StaleBaseUrls()
    {
        var stale = new List<string> { PlaceholderBaseUrl };
        var configured = Environment.GetEnvironmentVariable(StaleBaseUrlsEnvVar);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            stale.AddRange(configured
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(url => url.TrimEnd('/')));
        }
        return stale;
    }
}

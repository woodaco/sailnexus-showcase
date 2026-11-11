namespace SailNexus.Services.Integration;

/// <summary>
/// Single source of truth for calling the Python scraper service over HTTP.
///
/// Every controller, service, job, and manager that needs to POST/GET to
/// the Python FastAPI backend goes through this abstraction. Before
/// consolidation, ~16 callsites hand-rolled the same
/// <c>IHttpClientFactory.CreateClient() + X-API-Key header +
/// PythonScraperService:BaseUrl URL</c> dance; this interface replaces
/// all of them.
/// </summary>
public interface IPythonScraperHttpClient
{
    HttpClient CreateClient(TimeSpan? timeout = null);

    string BuildUrl(string path);
}

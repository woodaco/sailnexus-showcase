namespace SailNexus.Tests.E2E.Configuration;

/// <summary>
/// Configuration for E2E tests loaded from appsettings.e2e.json
/// </summary>
public class E2EConfiguration
{
    public const string SectionName = "E2E";

    public string BaseUrl { get; set; } = "http://localhost:5000";
    public string FrontendUrl { get; set; } = "http://localhost:3456";
    public bool Headless { get; set; } = true;
    public int SlowMo { get; set; } = 0;
    public int Timeout { get; set; } = 30000;
    public bool VideoRecording { get; set; } = true;
    public bool TracingEnabled { get; set; } = true;
    public bool ScreenshotsOnFailure { get; set; } = true;
    public string Browser { get; set; } = "chromium";
    public ViewportConfiguration Viewport { get; set; } = new();
    public TestFixturesClientConfiguration TestFixtures { get; set; } = new();
}

public class TestFixturesClientConfiguration
{
    /// <summary>
    /// X-API-Key header value for /api/admin/test-fixtures/* calls.
    /// Matches the backend's <c>PythonScraperService:ApiKey</c> (the
    /// existing scheme that gates the controller). Override per
    /// environment via <c>E2E_FIXTURES_API_KEY</c>.
    /// </summary>
    public string ApiKey { get; set; } = "test-api-key-for-e2e";
}

public class ViewportConfiguration
{
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
}

public class TestUsersConfiguration
{
    public const string SectionName = "TestUsers";

    public TestUserCredentials Standard { get; set; } = new();
    public TestUserCredentials Admin { get; set; } = new();
    public TestUserCredentials Pro { get; set; } = new();
}

public class TestUserCredentials
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class TestDataConfiguration
{
    public const string SectionName = "TestData";

    public int SeedBoatsCount { get; set; } = 50;
    public int SeedUsersCount { get; set; } = 5;
}

using System.Collections.Concurrent;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;

namespace SailNexus.Tests.E2E.Hooks;

/// <summary>
/// Reqnroll hooks that run before/after each feature.
/// Manages a pool of isolated server fixtures (one per collection) and a shared Playwright browser.
/// Collections run in parallel; features within a collection run sequentially.
/// </summary>
[Binding]
public class FeatureHooks
{
    // One shared Playwright browser across all collections (thread-safe: contexts are isolated)
    private static PlaywrightFixture? _sharedPlaywright;
    private static readonly SemaphoreSlim _playwrightLock = new(1, 1);

    // One server fixture per collection, lazy-created on first use
    private static readonly ConcurrentDictionary<string, Lazy<Task<E2ETestServerFixture>>> _serverPool = new();

    // Frontend build coordination: only one fixture runs npm build; others wait
    private static readonly SemaphoreSlim _frontendBuildLock = new(1, 1);
    private static volatile bool _frontendBuilt;

    /// <summary>
    /// Maps each feature title (from .feature files) to its collection name.
    /// </summary>
    private static readonly Dictionary<string, string> FeatureToCollection = new(StringComparer.OrdinalIgnoreCase)
    {
        // Auth collection
        ["User Login"] = "Auth",
        ["User Registration"] = "Auth",
        ["Multi-Factor Authentication (MFA)"] = "Auth",

        // Boats collection
        ["Boat Search"] = "Boats",
        ["Boat Details"] = "Boats",
        ["Boat Comparison"] = "Boats",
        ["User Favorites"] = "Boats",

        // User collection
        ["User Dashboard"] = "User",
        ["User Profile Management"] = "User",
        ["Price Alerts"] = "User",
        ["Saved Searches"] = "User",

        // Admin collection
        ["Scraper Management"] = "Admin",
        ["User Management"] = "Admin",
        ["System Monitoring"] = "Admin",

        // Subscription collection
        ["Subscription Pricing"] = "Subscription",
        ["Subscription Checkout"] = "Subscription",
        ["Billing Management"] = "Subscription",

        // RealTime collection
        ["SignalR Real-Time Notifications"] = "RealTime",

        // New feature coverage
        ["Password Reset"] = "Auth",
        ["App Settings"] = "User",
        ["Deal Finder"] = "User",
        ["Notifications Center"] = "User",
        ["AI Recommendations"] = "User",
        ["Submit Listing"] = "User",
        ["Market Analysis"] = "User",
        ["User Analytics"] = "User",
    };

    [BeforeFeature(Order = 1)]
    public static async Task InitializePlaywrightAsync(FeatureContext featureContext)
    {
        // Ensure Playwright browser is created (once, shared across all collections)
        await _playwrightLock.WaitAsync();
        try
        {
            if (_sharedPlaywright == null)
            {
                _sharedPlaywright = new PlaywrightFixture();
                await _sharedPlaywright.InitializeAsync();
            }
        }
        finally
        {
            _playwrightLock.Release();
        }

        // Resolve which collection this feature belongs to
        var featureTitle = featureContext.FeatureInfo.Title;
        var collectionName = FeatureToCollection.TryGetValue(featureTitle, out var name)
            ? name
            : "Default";

        // Get or create the server fixture for this collection
        var serverFixture = await GetOrCreateServerFixtureAsync(collectionName);

        // Store fixtures in feature context for use in scenario hooks and step definitions
        featureContext.Set(_sharedPlaywright!, "PlaywrightFixture");
        featureContext.Set(serverFixture, "ServerFixture");
        featureContext.Set(serverFixture.FrontendUrl, "FrontendUrl");
    }

    /// <summary>
    /// Gets or lazily creates an isolated server fixture for the given collection.
    /// Each collection gets its own database and Kestrel server on a unique port.
    /// </summary>
    private static async Task<E2ETestServerFixture> GetOrCreateServerFixtureAsync(string collectionName)
    {
        var lazy = _serverPool.GetOrAdd(collectionName, name =>
            new Lazy<Task<E2ETestServerFixture>>(() => CreateServerFixtureAsync(name)));

        return await lazy.Value;
    }

    private static async Task<E2ETestServerFixture> CreateServerFixtureAsync(string collectionName)
    {
        var databaseName = $"E2ETestDb_{collectionName}";

        // Determine if this fixture should build the frontend.
        // Only the first fixture to reach this point builds; others skip and wait.
        var shouldBuild = false;
        await _frontendBuildLock.WaitAsync();
        try
        {
            if (!_frontendBuilt)
            {
                shouldBuild = true;
                _frontendBuilt = true;
            }
        }
        finally
        {
            _frontendBuildLock.Release();
        }

        var fixture = new E2ETestServerFixture(
            databaseName: databaseName,
            collectionName: collectionName,
            shouldBuildFrontend: shouldBuild);

        await fixture.InitializeAsync();

        Console.WriteLine($"[E2E:{collectionName}] Server ready at {fixture.BaseUrl} (DB: {databaseName})");
        return fixture;
    }

    [AfterFeature]
    public static Task CleanupFeatureAsync(FeatureContext featureContext)
    {
        // Browser context cleanup is handled in ScenarioHooks.
        // Server fixtures are shared across features in a collection, cleaned up in AfterTestRun.
        return Task.CompletedTask;
    }

    [AfterTestRun]
    public static async Task CleanupTestRunAsync()
    {
        // Dispose all server fixtures in the pool
        foreach (var kvp in _serverPool)
        {
            try
            {
                if (kvp.Value.IsValueCreated)
                {
                    var fixture = await kvp.Value.Value;
                    await fixture.DisposeAsync();
                    Console.WriteLine($"[E2E:{kvp.Key}] Server disposed");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[E2E:{kvp.Key}] Warning: Error disposing server: {ex.Message}");
            }
        }
        _serverPool.Clear();

        // Dispose shared Playwright browser
        if (_sharedPlaywright != null)
        {
            await _sharedPlaywright.DisposeAsync();
            _sharedPlaywright = null;
        }

        _frontendBuilt = false;
    }
}

/// <summary>
/// Hook to register custom step argument transformations
/// </summary>
[Binding]
public class StepArgumentTransformations
{
    /// <summary>
    /// Transforms "yes"/"no" strings to boolean
    /// </summary>
    [StepArgumentTransformation]
    public bool TransformYesNoToBoolean(string value)
    {
        return value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Transforms price strings like "$50,000" to decimal
    /// </summary>
    [StepArgumentTransformation(@"\$?([\d,]+)")]
    public decimal TransformPriceToDecimal(string value)
    {
        var cleanValue = value.Replace("$", "").Replace(",", "");
        return decimal.Parse(cleanValue);
    }

    /// <summary>
    /// Transforms length strings like "34ft" to decimal
    /// </summary>
    [StepArgumentTransformation(@"(\d+(?:\.\d+)?)\s*(?:ft|feet)?")]
    public decimal TransformLengthToDecimal(string value)
    {
        var cleanValue = value.Replace("ft", "").Replace("feet", "").Trim();
        return decimal.Parse(cleanValue);
    }
}

/// <summary>
/// Custom output helper for test logging
/// </summary>
[Binding]
public class OutputHooks
{
    private readonly ScenarioContext _scenarioContext;

    public OutputHooks(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    [BeforeScenario]
    public void LogScenarioStart()
    {
        var scenarioInfo = _scenarioContext.ScenarioInfo;
        Console.WriteLine($"[E2E] Starting scenario: {scenarioInfo.Title}");
        Console.WriteLine($"[E2E] Tags: {string.Join(", ", scenarioInfo.Tags)}");
    }

    [AfterScenario]
    public void LogScenarioEnd()
    {
        var scenarioInfo = _scenarioContext.ScenarioInfo;
        var status = _scenarioContext.TestError == null ? "PASSED" : "FAILED";

        Console.WriteLine($"[E2E] Scenario '{scenarioInfo.Title}' {status}");

        if (_scenarioContext.TestError != null)
        {
            Console.WriteLine($"[E2E] Error: {_scenarioContext.TestError.Message}");
        }
    }
}

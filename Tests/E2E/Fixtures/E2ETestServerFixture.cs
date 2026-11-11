using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Auth;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Testing.Contracts;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.Integration.Fixtures;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace SailNexus.Tests.E2E.Fixtures;

/// <summary>
/// E2E test server fixture that wraps TestWebApplicationFactory
/// and provides test data seeding and JWT token generation for browser tests.
/// </summary>
public class E2ETestServerFixture : IAsyncLifetime
{
    private readonly TestWebApplicationFactory? _factory;
    private HttpClient? _apiClient;
    private bool _dataSeeded;
    private Process? _frontendProcess;
    private int _frontendPort;
    private bool _useViteDev;

    /// <summary>
    /// External-stack mode is opt-in via <c>E2E_USE_EXTERNAL_STACK=1</c>.
    /// When set, the fixture skips its in-process backend bootstrap
    /// entirely — no <see cref="TestWebApplicationFactory"/>, no
    /// frontend build, no in-process Kestrel. <see cref="BaseUrl"/>
    /// + <see cref="FrontendUrl"/> point at the URL given by
    /// <c>E2E_BASE_URL</c> (or <c>E2E_FRONTEND_URL</c>), which the
    /// <c>scripts/e2e-stack.sh</c> wrapper sets to the running
    /// docker-compose backend on port 7108.
    ///
    /// Per-scenario reset goes through
    /// <c>POST /api/admin/test-fixtures/reset?scenario=...</c>; the
    /// returned snapshot is mirrored into <see cref="Snapshot"/>.
    /// </summary>
    private readonly bool _externalStack;
    private readonly string? _externalBaseUrl;
    private readonly string? _externalFixturesApiKey;

    /// <summary>
    /// The X-API-Key the fixture uses for /api/admin/test-fixtures/*
    /// calls. Cached at construction time, BEFORE
    /// <see cref="TestWebApplicationFactory"/> is built — that factory's
    /// ctor calls <c>ApplyTestEnvironmentDefaults</c> which pollutes
    /// process env vars (including <c>PythonScraperService__ApiKey</c>)
    /// with integration-test values. Re-reading env later returns the
    /// wrong key. Callers (e.g. <see cref="Helpers.TestFixturesClient"/>)
    /// must read this property instead of re-resolving from env.
    /// </summary>
    public string? FixturesApiKey => _externalFixturesApiKey;
    private HttpClient? _externalFixturesClient;

    /// <summary>
    /// Snapshot returned by the most recent <see cref="ResetTestDataAsync"/>
    /// (or its initial seed) when running in external-stack mode. In
    /// in-process mode this stays at <see cref="E2ESeedSnapshot.Empty"/>
    /// and step files keep using the legacy <c>SeededX</c> properties.
    /// </summary>
    public E2ESeedSnapshot Snapshot { get; private set; } = E2ESeedSnapshot.Empty;

    /// <summary>
    /// The scenario the database was last seeded for, or null before the
    /// first reset. Hooks compare against it so a scenario tagged for a
    /// different seed (e.g. @favorites-limit-50 inside a Default feature)
    /// gets its own reset, and the next untagged scenario gets one back.
    /// </summary>
    public E2ESeedScenario? CurrentSeedScenario { get; private set; }

    public HttpClient ApiClient => _apiClient ?? throw new InvalidOperationException("Server not initialized");

    /// <summary>
    /// The real backend URL. In external-stack mode this is the value
    /// of <c>E2E_BASE_URL</c> (the docker-compose backend at
    /// <c>http://localhost:7108</c>). In in-process mode it's the
    /// Kestrel host the factory bound to.
    /// </summary>
    public string BaseUrl => _externalStack
        ? _externalBaseUrl ?? throw new InvalidOperationException(
            "E2E_USE_EXTERNAL_STACK=1 requires E2E_BASE_URL to be set.")
        : _factory!.RealBaseUrl ?? "http://localhost:5000";

    /// <summary>
    /// The frontend URL Playwright navigates to. In external-stack
    /// mode the prod backend image bakes the SvelteKit build into
    /// wwwroot/dist, so this is the same as <see cref="BaseUrl"/>.
    /// In in-process mode it's either the Kestrel-served static build
    /// or the Vite dev server, depending on <c>E2E_USE_VITE</c>.
    /// </summary>
    public string FrontendUrl => _externalStack
        ? Environment.GetEnvironmentVariable("E2E_FRONTEND_URL") ?? BaseUrl
        : _useViteDev ? $"http://localhost:{_frontendPort}" : BaseUrl;

    // Test user IDs for consistent test data
    public const string StandardUserId = "e2e-standard-user-id";
    public const string AdminUserId = "e2e-admin-user-id";
    public const string ProUserId = "e2e-pro-user-id";
    public const string BasicUserId = "e2e-basic-user-id";
    public const string DisabledUserId = "e2e-disabled-user-id";
    public const string UnverifiedUserId = "e2e-unverified-user-id";

    // Test emails matching configuration
    public const string StandardUserEmail = "e2e-user@test.com";
    public const string AdminUserEmail = "e2e-admin@test.com";
    public const string ProUserEmail = "e2e-pro@test.com";
    public const string BasicUserEmail = "e2e-basic@test.com";
    public const string DisabledUserEmail = "e2e-disabled@test.com";
    public const string UnverifiedUserEmail = "e2e-unverified@test.com";

    // Concurrency lock for ResetTestDataAsync - instance-level since each collection has its own fixture.
    // Within a collection, scenarios run sequentially but the lock prevents any edge-case overlap.
    private readonly SemaphoreSlim _resetLock = new(1, 1);

    // Static synchronization for frontend build/deploy across parallel test collections.
    // Only one fixture builds and copies frontend files at a time; others wait.
    private static readonly SemaphoreSlim _frontendBuildSemaphore = new(1, 1);
    private static volatile bool _frontendDeployed;

    // Collection name for log disambiguation
    private readonly string _collectionName;

    // Seeded entity references for test access
    private readonly List<User> _seededUsers = new();
    private readonly List<BoatListing> _seededBoats = new();
    private readonly List<AlertSubscription> _seededAlerts = new();
    private readonly List<SavedSearch> _seededSearches = new();
    private readonly List<UserFavorite> _seededFavorites = new();
    private readonly List<UserBoatView> _seededBoatViews = new();
    private readonly List<PriceHistory> _seededPriceHistories = new();
    private readonly List<ScraperRun> _seededScraperRuns = new();
    private readonly List<ScraperActivityLog> _seededActivityLogs = new();

    /// <summary>
    /// Gets all seeded users for test reference.
    /// </summary>
    public IReadOnlyList<User> SeededUsers => _seededUsers.AsReadOnly();

    /// <summary>
    /// Gets all seeded boat listings for test reference.
    /// </summary>
    public IReadOnlyList<BoatListing> SeededBoats => _seededBoats.AsReadOnly();

    /// <summary>
    /// Gets all seeded alert subscriptions for test reference.
    /// </summary>
    public IReadOnlyList<AlertSubscription> SeededAlerts => _seededAlerts.AsReadOnly();

    /// <summary>
    /// Gets all seeded saved searches for test reference.
    /// </summary>
    public IReadOnlyList<SavedSearch> SeededSearches => _seededSearches.AsReadOnly();

    /// <summary>
    /// Gets all seeded favorites for test reference.
    /// </summary>
    public IReadOnlyList<UserFavorite> SeededFavorites => _seededFavorites.AsReadOnly();

    /// <summary>
    /// Gets all seeded boat views for test reference.
    /// </summary>
    public IReadOnlyList<UserBoatView> SeededBoatViews => _seededBoatViews.AsReadOnly();

    /// <summary>
    /// Gets all seeded price histories for test reference.
    /// </summary>
    public IReadOnlyList<PriceHistory> SeededPriceHistories => _seededPriceHistories.AsReadOnly();

    /// <summary>
    /// Gets all seeded scraper runs for test reference.
    /// </summary>
    public IReadOnlyList<ScraperRun> SeededScraperRuns => _seededScraperRuns.AsReadOnly();

    /// <summary>
    /// Gets all seeded scraper activity logs for test reference.
    /// </summary>
    public IReadOnlyList<ScraperActivityLog> SeededActivityLogs => _seededActivityLogs.AsReadOnly();

    /// <summary>
    /// Whether this fixture should build the frontend during InitializeAsync.
    /// When running in parallel, only the first fixture builds; others skip and wait.
    /// </summary>
    public bool ShouldBuildFrontend { get; set; } = true;

    public E2ETestServerFixture()
        : this(databaseName: "E2ETestDb", collectionName: "Default", shouldBuildFrontend: true)
    {
    }

    public E2ETestServerFixture(string databaseName, string collectionName, bool shouldBuildFrontend = true)
    {
        _collectionName = collectionName;
        ShouldBuildFrontend = shouldBuildFrontend;

        // Pick mode FIRST. External mode skips factory construction
        // entirely — the real backend lives in a docker container we
        // never own. In-process mode builds the factory the same way
        // it always has.
        _externalStack = string.Equals(
            Environment.GetEnvironmentVariable("E2E_USE_EXTERNAL_STACK"),
            "1",
            StringComparison.Ordinal);

        if (_externalStack)
        {
            _externalBaseUrl = Environment.GetEnvironmentVariable("E2E_BASE_URL")
                ?? throw new InvalidOperationException(
                    "E2E_USE_EXTERNAL_STACK=1 set without E2E_BASE_URL. " +
                    "scripts/e2e-stack.sh exports both — call the suite via that wrapper.");
            // Resolution order matters: E2E_FIXTURES_API_KEY is the
            // explicit, caller-set key (e2e-stack.sh exports it). Only
            // fall back to PythonScraperService__ApiKey if the explicit
            // key is unset AND the env var doesn't carry the integration-
            // test sentinel that TestWebApplicationFactory's static ctor
            // injects into the process. Without that filter, whichever
            // collection fixture is constructed AFTER the integration
            // factory's class-load caches the polluted value and every
            // /api/admin/test-fixtures/* call 401s. Symptoms: the same
            // scenario passes in isolation but 17+ scraper/signalr
            // scenarios fail with 401 in a full suite run.
            const string IntegrationTestSentinel = "test-api-key-for-integration-tests";
            var pythonKey = Environment.GetEnvironmentVariable("PythonScraperService__ApiKey");
            if (string.Equals(pythonKey, IntegrationTestSentinel, StringComparison.Ordinal))
                pythonKey = null;
            _externalFixturesApiKey = Environment.GetEnvironmentVariable("E2E_FIXTURES_API_KEY")
                ?? pythonKey
                ?? "test-api-key-for-e2e";

            // CRITICAL: do NOT construct TestWebApplicationFactory here.
            // Its static ctor calls ApplyTestEnvironmentDefaults() which
            // pollutes process env vars — including
            // PythonScraperService__ApiKey, set to the integration-test
            // key "test-api-key-for-integration-tests". When the next
            // E2ETestServerFixture (a different collection) runs, line
            // above re-reads PythonScraperService__ApiKey from env, gets
            // the polluted integration-test value, and every subsequent
            // /api/admin/test-fixtures/* call 401s against the real
            // backend (which expects "test-api-key-for-e2e"). External
            // mode never touches _factory anyway — its accessor blocks
            // access. Leaving _factory null here is the load-bearing fix.
            _factory = null;
            return;
        }

        _factory = new TestWebApplicationFactory(
            databaseName: databaseName,
            useRealDatabase: false,
            mockExternalServices: true,
            useRealKestrelPort: true
        );
    }

    /// <summary>
    /// Build (lazily) the HTTP client used by external-stack mode to
    /// talk to <c>/api/admin/test-fixtures/*</c>. Holds the X-API-Key
    /// header so callers don't have to.
    /// </summary>
    private HttpClient EnsureFixturesClient()
    {
        if (_externalFixturesClient is not null) return _externalFixturesClient;
        if (!_externalStack || _externalBaseUrl is null)
            throw new InvalidOperationException("Fixtures client only available in external-stack mode.");

        var c = new HttpClient
        {
            BaseAddress = new Uri(_externalBaseUrl),
            // Reset+migrate against an empty SQL Server volume can take
            // 30-90s on first call; default 100s would cut it close.
            Timeout = TimeSpan.FromSeconds(180),
        };
        if (!string.IsNullOrEmpty(_externalFixturesApiKey))
            c.DefaultRequestHeaders.Add("X-API-Key", _externalFixturesApiKey);
        _externalFixturesClient = c;
        return c;
    }

    public async Task InitializeAsync()
    {
        if (_externalStack)
        {
            // External mode: backend is a docker-compose container we
            // don't own. Bring it up (idempotent — no-op if already
            // healthy) so EVERY entry point gets a current backend
            // before scenarios start: CLI `dotnet test`, VS Code Test
            // Explorer ▶ (which bypasses MSBuild's VSTest target so
            // the csproj `BeforeTargets="VSTest"` hook does NOT fire
            // here — the fixture is the only place that catches every
            // entry point), launch.json debug. Skip when the wrapper
            // script already ran compose up itself.
            await EnsureExternalStackUpAsync();
            await WaitForUrlAsync(BaseUrl + "/api/health/live", timeoutSeconds: 180);
            Snapshot = await ResetExternalAsync(E2ESeedScenario.Default);

            // ApiClient is the unauthenticated HTTP client step files
            // can use as a base. Authenticated calls must go through
            // /api/auth/login (the seeded e2e users have known
            // passwords — see E2ETestFixtureConstants.DefaultPassword)
            // and attach the returned Bearer token themselves. The
            // legacy in-process flow pre-attached a JWT here via
            // GetStandardUserToken() which signed tokens locally with
            // the in-process JWT key — that key isn't shared with the
            // backend container in external mode, so the legacy path
            // would fail auth. Per-step explicit login is the correct
            // production-parity path.
            _apiClient = new HttpClient { BaseAddress = new Uri(BaseUrl) };
            return;
        }

        // Reset ID counters for consistent test data
        TestDataBuilder.ResetIdCounters();

        // Determine frontend serving mode:
        // Default: Build frontend to static files and serve from Kestrel (single process, reliable)
        // Opt-in: E2E_USE_VITE=true starts a Vite dev server (useful for debugging)
        var useViteEnv = Environment.GetEnvironmentVariable("E2E_USE_VITE");
        _useViteDev = string.Equals(useViteEnv, "true", StringComparison.OrdinalIgnoreCase);

        // Build and deploy frontend static files BEFORE starting Kestrel,
        // so they are available in wwwroot/dist when the server starts.
        if (!_useViteDev)
        {
            if (ShouldBuildFrontend)
            {
                await BuildAndDeployFrontendAsync();
            }
            else
            {
                // Another fixture is building the frontend; wait for wwwroot/dist/index.html to appear
                await WaitForFrontendBuildAsync();
            }
        }

        // Seed data first - this triggers the parent factory's TestServer host creation.
        // The Kestrel host is started separately AFTER the parent is fully initialized
        // to avoid HostFactoryResolver static state conflicts.
        await SeedTestDataAsync();

        // Now start the real Kestrel host on a TCP port for Playwright
        _factory!.StartKestrelHost();

        // Verify the backend Kestrel server is actually responding
        Console.WriteLine($"[E2E:{_collectionName}] Backend started at {BaseUrl}");
        Console.WriteLine($"[E2E:{_collectionName}] Verifying backend is responsive...");
        await WaitForUrlAsync(BaseUrl, timeoutSeconds: 45);
        Console.WriteLine($"[E2E:{_collectionName}] Backend health check passed");

        // Now create API client pointing at the real Kestrel URL with standard user auth
        _apiClient = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl)
        };
        var standardToken = GetStandardUserToken();
        _apiClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", standardToken);

        if (_useViteDev)
        {
            // Legacy Vite mode: start dev server as a separate process
            var skipFrontend = Environment.GetEnvironmentVariable("E2E_SKIP_FRONTEND");
            if (!string.Equals(skipFrontend, "true", StringComparison.OrdinalIgnoreCase))
            {
                await StartFrontendAsync();
            }
            else
            {
                var portEnv = Environment.GetEnvironmentVariable("E2E_FRONTEND_PORT");
                _frontendPort = int.TryParse(portEnv, out var p) ? p : 3456;
            }
        }
        else
        {
            Console.WriteLine($"[E2E:{_collectionName}] Frontend served statically from Kestrel at {BaseUrl}");
        }
    }

    public async Task DisposeAsync()
    {
        _apiClient?.Dispose();
        _externalFixturesClient?.Dispose();

        // Kill frontend process tree (in-process Vite mode only).
        if (_frontendProcess != null && !_frontendProcess.HasExited)
        {
            try
            {
                _frontendProcess.Kill(entireProcessTree: true);
                await _frontendProcess.WaitForExitAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[E2E:{_collectionName}] Warning: Failed to kill frontend process: {ex.Message}");
            }
            _frontendProcess.Dispose();
        }

        // External-stack mode never built the factory's host (placeholder
        // construction skipped useRealKestrelPort), so DisposeAsync is a
        // no-op there but harmless to call. Skip explicitly so the
        // fixture's lifecycle is self-documenting.
        if (!_externalStack)
        {
            await _factory!.DisposeAsync();
        }
    }

    private async Task StartFrontendAsync()
    {
        _frontendPort = GetAvailablePort();

        var frontendDir = FindFrontendDirectory();
        if (frontendDir == null)
        {
            throw new InvalidOperationException(
                "Could not find frontend directory. Set E2E_SKIP_FRONTEND=true to skip auto-start.");
        }

        Console.WriteLine($"[E2E:{_collectionName}] Starting Vite dev server on port {_frontendPort}...");
        Console.WriteLine($"[E2E:{_collectionName}] Backend URL: {BaseUrl}");

        _frontendProcess = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "npx",
                Arguments = $"vite dev --port {_frontendPort}",
                WorkingDirectory = frontendDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                Environment =
                {
                    // Use PROXY_TARGET_URL (not VITE_ prefixed) so it's available to vite.config.ts
                    // for the proxy target, but NOT exposed to client code via import.meta.env.
                    // This ensures the client uses relative URLs (/api/...) through the Vite proxy
                    // instead of making direct cross-origin requests to the backend.
                    ["PROXY_TARGET_URL"] = BaseUrl
                }
            }
        };

        // On Windows, npx needs to be called via cmd
        if (OperatingSystem.IsWindows())
        {
            _frontendProcess.StartInfo.FileName = "cmd.exe";
            _frontendProcess.StartInfo.Arguments = $"/c npx vite dev --port {_frontendPort}";
        }

        _frontendProcess.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
                Console.WriteLine($"[Vite] {e.Data}");
        };
        _frontendProcess.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
                Console.WriteLine($"[Vite:err] {e.Data}");
        };

        _frontendProcess.Start();
        _frontendProcess.BeginOutputReadLine();
        _frontendProcess.BeginErrorReadLine();

        // Wait for Vite to be ready (90s to allow first-time compilation)
        await WaitForUrlAsync($"http://localhost:{_frontendPort}", timeoutSeconds: 90);
        Console.WriteLine($"[E2E:{_collectionName}] Vite dev server ready at {FrontendUrl}");
    }

    /// <summary>
    /// Builds the frontend to static files and copies them to wwwroot/dist
    /// so Kestrel can serve them directly (no Vite process needed).
    /// </summary>
    private async Task BuildAndDeployFrontendAsync()
    {
        // Fast path: if another fixture already built and deployed, skip entirely
        if (_frontendDeployed) return;

        // Serialize all build/deploy work across parallel test collections
        await _frontendBuildSemaphore.WaitAsync();
        try
        {
            // Double-check after acquiring the lock
            if (_frontendDeployed) return;

            var frontendDir = FindFrontendDirectory();
            if (frontendDir == null)
            {
                throw new InvalidOperationException(
                    "Could not find frontend directory. Set E2E_USE_VITE=true to use Vite dev server, or ensure the frontend directory exists.");
            }

            var projectRoot = Directory.GetParent(frontendDir)!.FullName;
            var buildOutputDir = Path.Combine(frontendDir, "build");
            var wwwrootDist = Path.Combine(projectRoot, "wwwroot", "dist");

            Console.WriteLine($"[E2E:{_collectionName}] Frontend directory: {frontendDir}");
            Console.WriteLine($"[E2E:{_collectionName}] Build output: {buildOutputDir}");
            Console.WriteLine($"[E2E:{_collectionName}] wwwroot/dist: {wwwrootDist}");

            // Check if a build already exists
            var buildIndexHtml = Path.Combine(buildOutputDir, "index.html");
            if (!File.Exists(buildIndexHtml))
            {
                Console.WriteLine($"[E2E:{_collectionName}] No frontend build found, running 'npm run build'...");

                var buildProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "npm",
                        Arguments = OperatingSystem.IsWindows() ? "/c npm run build" : "run build",
                        WorkingDirectory = frontendDir,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };

                buildProcess.Start();
                var stdout = await buildProcess.StandardOutput.ReadToEndAsync();
                var stderr = await buildProcess.StandardError.ReadToEndAsync();

                // Wait up to 120 seconds for the build
                var completed = await Task.Run(() => buildProcess.WaitForExit(120_000));
                if (!completed)
                {
                    try { buildProcess.Kill(entireProcessTree: true); } catch { }
                    throw new TimeoutException("Frontend build timed out after 120 seconds.");
                }

                if (buildProcess.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Frontend build failed with exit code {buildProcess.ExitCode}.\nStdout: {stdout}\nStderr: {stderr}");
                }

                Console.WriteLine($"[E2E:{_collectionName}] Frontend build completed successfully.");
            }
            else
            {
                Console.WriteLine($"[E2E:{_collectionName}] Using existing frontend build.");
            }

            // Verify the build output exists
            if (!File.Exists(buildIndexHtml))
            {
                throw new InvalidOperationException(
                    $"Frontend build output not found at {buildIndexHtml}. Run 'cd frontend && npm run build' manually.");
            }

            // Copy build output to wwwroot/dist (skip if already deployed and valid,
            // since another fixture's Kestrel may have the files locked for serving)
            var deployedIndex = Path.Combine(wwwrootDist, "index.html");
            var deployedAppDir = Path.Combine(wwwrootDist, "_app");
            var needsCopy = true;
            // Skip copy if the _app directory already has immutable chunks (another fixture deployed them)
            if (Directory.Exists(deployedAppDir) && Directory.GetFiles(deployedAppDir, "*.js", SearchOption.AllDirectories).Length > 0)
            {
                Console.WriteLine($"[E2E:{_collectionName}] wwwroot/dist/_app already has JS files, skipping copy.");
                needsCopy = false;
            }
            else if (File.Exists(deployedIndex))
            {
                var existingContent = await ReadFileWithRetryAsync(deployedIndex);
                if (existingContent != null && (existingContent.Contains("_app/") || existingContent.Contains("sveltekit")))
                {
                    Console.WriteLine($"[E2E:{_collectionName}] wwwroot/dist already has valid SvelteKit app, skipping copy.");
                    needsCopy = false;
                }
            }

            if (needsCopy)
            {
                Console.WriteLine($"[E2E:{_collectionName}] Copying frontend build to {wwwrootDist}...");
                CopyDirectory(buildOutputDir, wwwrootDist);

                // Verify the deployed index.html is the real SvelteKit app (not a placeholder)
                if (File.Exists(deployedIndex))
                {
                    var content = await ReadFileWithRetryAsync(deployedIndex);
                    if (content != null && (content.Contains("_app/") || content.Contains("sveltekit")))
                    {
                        Console.WriteLine($"[E2E:{_collectionName}] Verified: wwwroot/dist/index.html is the real SvelteKit app.");
                    }
                    else if (content != null && content.Contains("Test Environment"))
                    {
                        throw new InvalidOperationException(
                            "wwwroot/dist/index.html is still the placeholder. The build output was not copied correctly.");
                    }
                }
            }

            // Mark as deployed so no other fixture attempts build/copy
            _frontendDeployed = true;
        }
        finally
        {
            _frontendBuildSemaphore.Release();
        }
    }

    /// <summary>
    /// Waits for the frontend build to be completed by another fixture.
    /// Polls for wwwroot/dist/index.html to appear with real SvelteKit content.
    /// Uses retry logic for file reads to handle IOException from parallel file locks on Windows.
    /// </summary>
    private async Task WaitForFrontendBuildAsync()
    {
        var frontendDir = FindFrontendDirectory();
        if (frontendDir == null) return;

        var projectRoot = Directory.GetParent(frontendDir)!.FullName;
        var deployedIndex = Path.Combine(projectRoot, "wwwroot", "dist", "index.html");

        Console.WriteLine($"[E2E:{_collectionName}] Waiting for frontend build from another fixture...");

        var deadline = DateTime.UtcNow.AddSeconds(180); // 3 minutes max
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(deployedIndex))
            {
                var content = await ReadFileWithRetryAsync(deployedIndex);
                if (content != null && (content.Contains("_app/") || content.Contains("sveltekit")))
                {
                    Console.WriteLine($"[E2E:{_collectionName}] Frontend build ready (detected SvelteKit app).");
                    return;
                }
            }

            await Task.Delay(500);
        }

        throw new TimeoutException(
            $"[E2E:{_collectionName}] Timed out waiting for frontend build at {deployedIndex}");
    }

    /// <summary>
    /// Recursively copies a directory, overwriting existing files.
    /// Uses retry with exponential backoff for IOException (file locks on Windows).
    /// </summary>
    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var destFile = Path.Combine(destDir, Path.GetFileName(file));
            CopyFileWithRetry(file, destFile);
        }

        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            var destSubDir = Path.Combine(destDir, Path.GetFileName(dir));
            CopyDirectory(dir, destSubDir);
        }
    }

    /// <summary>
    /// Copies a single file with retry logic and exponential backoff for IOException.
    /// On Windows, parallel test collections and Kestrel servers can lock files temporarily.
    /// </summary>
    private static void CopyFileWithRetry(string source, string dest, int maxRetries = 5)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                File.Copy(source, dest, overwrite: true);
                return;
            }
            catch (IOException) when (i < maxRetries - 1)
            {
                // Exponential backoff: 100ms, 200ms, 400ms, 800ms
                Thread.Sleep(100 * (int)Math.Pow(2, i));
            }
            catch (IOException)
            {
                // Final attempt failed - file is persistently locked by another process
                // (e.g., Kestrel actively serving it). This is acceptable since the
                // locked file means it was already deployed with the same content.
                Console.WriteLine($"[E2E] Warning: Could not copy {Path.GetFileName(source)} after {maxRetries} retries (file locked), skipping.");
            }
        }
    }

    /// <summary>
    /// Reads a file with retry logic for IOException (file locks on Windows).
    /// Returns null if the file could not be read after all retries.
    /// </summary>
    private static async Task<string?> ReadFileWithRetryAsync(string filePath, int maxRetries = 5)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return await File.ReadAllTextAsync(filePath);
            }
            catch (IOException) when (i < maxRetries - 1)
            {
                // Exponential backoff: 200ms, 400ms, 800ms, 1600ms
                await Task.Delay(200 * (int)Math.Pow(2, i));
            }
            catch (IOException)
            {
                // All retries exhausted
                Console.WriteLine($"[E2E] Warning: Could not read {Path.GetFileName(filePath)} after {maxRetries} retries (file locked).");
                return null;
            }
        }
        return null;
    }

    private static readonly SemaphoreSlim _stackUpSemaphore = new(1, 1);
    private static volatile bool _stackUpRan;

    /// <summary>
    /// Idempotently brings up the sailnexus-e2e docker compose stack. Runs
    /// once per test process. C# Dev Kit's Test Explorer invokes
    /// vstest.console directly on the test DLL and never executes MSBuild's
    /// VSTest target, so the csproj BeforeTargets="VSTest" hook does NOT
    /// fire from Test Explorer ▶. This method is the single entry point
    /// every test path goes through (CLI, Test Explorer, debug), so it's
    /// the only place that's guaranteed to run before scenarios start.
    /// SAILNEXUS_SKIP_E2E_STACK=true (set by ./scripts/e2e-stack.sh test)
    /// short-circuits this when the wrapper already brought the stack up.
    /// </summary>
    private static async Task EnsureExternalStackUpAsync()
    {
        if (_stackUpRan) return;
        if (string.Equals(Environment.GetEnvironmentVariable("SAILNEXUS_SKIP_E2E_STACK"), "true", StringComparison.OrdinalIgnoreCase))
        {
            _stackUpRan = true;
            return;
        }

        await _stackUpSemaphore.WaitAsync();
        try
        {
            if (_stackUpRan) return;

            var repoRoot = FindRepoRoot();
            if (repoRoot is null)
            {
                Console.WriteLine("[E2E] Could not locate repo root; skipping compose up.");
                _stackUpRan = true;
                return;
            }

            Console.WriteLine("[E2E] Ensuring sailnexus-e2e stack is current (compose up -d --build --wait)...");
            var psi = new ProcessStartInfo
            {
                FileName = "docker",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.ArgumentList.Add("compose");
            psi.ArgumentList.Add("-p"); psi.ArgumentList.Add("sailnexus-e2e");
            psi.ArgumentList.Add("-f"); psi.ArgumentList.Add("docker-compose.e2e.yml");
            psi.ArgumentList.Add("up");
            psi.ArgumentList.Add("-d");
            psi.ArgumentList.Add("--build");
            psi.ArgumentList.Add("--wait");

            using var proc = Process.Start(psi)!;
            var stdoutTask = proc.StandardOutput.ReadToEndAsync();
            var stderrTask = proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();
            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            if (!string.IsNullOrWhiteSpace(stdout)) Console.WriteLine($"[E2E:compose] {stdout}");
            if (!string.IsNullOrWhiteSpace(stderr)) Console.WriteLine($"[E2E:compose:err] {stderr}");
            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"docker compose up failed with exit {proc.ExitCode}. See output above. " +
                    "Run `./scripts/e2e-stack.sh status` to inspect.");
            }
            _stackUpRan = true;
        }
        finally
        {
            _stackUpSemaphore.Release();
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docker-compose.e2e.yml")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    private static async Task WaitForUrlAsync(string url, int timeoutSeconds = 60)
    {
        using var client = new HttpClient(new HttpClientHandler
        {
            // Don't follow redirects - we just want to know if the server is alive
            AllowAutoRedirect = false
        })
        { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var response = await client.GetAsync(url);
                // Accept ANY response - if the server responds at all, it's ready.
                // SvelteKit dev server may return 500 during SSR compilation or 302 redirects.
                Console.WriteLine($"[E2E] Health check {url} returned {(int)response.StatusCode}");
                return;
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"[E2E] Health check failed: {ex.GetType().Name}: {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                Console.WriteLine($"[E2E] Health check timeout: {ex.GetType().Name}: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[E2E] Health check unexpected: {ex.GetType().Name}: {ex.Message}");
            }

            await Task.Delay(1000);
        }

        throw new TimeoutException($"Timed out waiting for {url} after {timeoutSeconds}s");
    }

    private static int GetAvailablePort()
    {
        // Check for explicit port override
        var portEnv = Environment.GetEnvironmentVariable("E2E_FRONTEND_PORT");
        if (int.TryParse(portEnv, out var explicitPort))
        {
            return explicitPort;
        }

        // Find a random available port
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string? FindFrontendDirectory()
    {
        var currentDir = Directory.GetCurrentDirectory();
        var dir = new DirectoryInfo(currentDir);

        while (dir != null)
        {
            var frontendPath = Path.Combine(dir.FullName, "frontend");
            if (Directory.Exists(frontendPath) &&
                File.Exists(Path.Combine(frontendPath, "package.json")))
            {
                return frontendPath;
            }

            dir = dir.Parent;
        }

        return null;
    }

    /// <summary>
    /// Seeds the database with test data for E2E tests.
    /// </summary>
    public async Task SeedTestDataAsync()
    {
        if (_dataSeeded) return;

        using var scope = _factory!.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

        await context.Database.EnsureCreatedAsync();
        await identityContext.Database.EnsureCreatedAsync();

        // Seed Identity users (ApplicationUser + roles) for authentication
        await SeedIdentityUsersAsync(scope.ServiceProvider);

        // Seed test users first (other entities depend on users)
        await SeedUsersAsync(context);

        // Seed boat listings
        await SeedBoatListingsAsync(context);

        // Seed user favorites (depends on users and boats)
        await SeedUserFavoritesAsync(context);

        // Seed user boat views for recently-viewed and activity timeline (depends on users and boats)
        await SeedUserBoatViewsAsync(context);

        // Seed saved searches (depends on users)
        await SeedSavedSearchesAsync(context);

        // Seed price alerts (depends on users and boats)
        await SeedPriceAlertsAsync(context);

        // Seed price histories (depends on boats)
        await SeedPriceHistoriesAsync(context);

        // Seed scraper configurations
        await SeedScraperConfigurationsAsync(context);

        // Seed scraper runs (depends on scraper configurations)
        await SeedScraperRunsAsync(context);

        // Seed scraper activity logs (depends on scraper runs)
        await SeedScraperActivityLogsAsync(context);

        _dataSeeded = true;
    }

    /// <summary>
    /// Resets the database and re-seeds test data.
    /// Call this between tests if needed for clean state.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        await _resetLock.WaitAsync();
        try
        {
            using var scope = _factory!.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

            // Clear all tracked references
            _seededUsers.Clear();
            _seededBoats.Clear();
            _seededAlerts.Clear();
            _seededSearches.Clear();
            _seededFavorites.Clear();
            _seededBoatViews.Clear();
            _seededPriceHistories.Clear();
            _seededScraperRuns.Clear();
            _seededActivityLogs.Clear();

            // Clear all rows from both contexts using row-level RemoveRange.
            // This avoids EnsureDeletedAsync/EnsureCreatedAsync which corrupt the
            // InMemory provider's internal key tracking on subsequent re-seeds.
            // ClearAllEntitiesAsync also clears the change tracker internally.
            await ClearAllEntitiesAsync(context);
            await ClearAllEntitiesAsync(identityContext);

            // Reset ID counters
            TestDataBuilder.ResetIdCounters();

            // Re-seed
            _dataSeeded = false;
            await SeedTestDataAsync();
        }
        finally
        {
            _resetLock.Release();
        }
    }

    /// <summary>
    /// Resets the SailboatNexusContext InMemory database completely and re-seeds.
    /// Also resets Identity user IsActive flags to match expected seed state,
    /// since previous scenarios may have toggled user statuses via the API.
    /// Uses row-level RemoveRange to clear ALL entity types (175+ DbSets), avoiding
    /// EnsureDeletedAsync/EnsureCreatedAsync which corrupt the InMemory provider's
    /// internal key tracking and cause duplicate key errors on re-seed.
    /// </summary>
    public Task ResetTestDataAsync() => ResetTestDataAsync(E2ESeedScenario.Default);

    public async Task ResetTestDataAsync(E2ESeedScenario scenario)
    {
        // External-stack mode: reset is an HTTP call, not an EF
        // operation. The backend container's TestFixturesController
        // handles the heavy lifting (drop schemas, run migrations,
        // run partial seeders, return snapshot). Lock isn't needed
        // because the seeder serializes server-side via a static
        // SemaphoreSlim that covers every caller process.
        CurrentSeedScenario = scenario;
        if (_externalStack)
        {
            Snapshot = await ResetExternalAsync(scenario);
            return;
        }

        // Serialize access - multiple scenarios from different features can run in parallel,
        // all sharing this static fixture. Without the lock, concurrent calls corrupt the
        // shared _seeded* lists (Collection was modified) and EF change tracker (already tracked).
        await _resetLock.WaitAsync();
        try
        {
            // Clear tracked seed references BEFORE database reset
            _seededUsers.Clear();
            _seededBoats.Clear();
            _seededAlerts.Clear();
            _seededSearches.Clear();
            _seededFavorites.Clear();
            _seededBoatViews.Clear();
            _seededPriceHistories.Clear();
            _seededScraperRuns.Clear();
            _seededActivityLogs.Clear();

            // Reset ID counters for consistent seed data
            TestDataBuilder.ResetIdCounters();

            // Use a scope to get the context, clear all rows, and re-seed
            using var scope = _factory!.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            // Clear all rows using row-level RemoveRange to avoid InMemory key tracking corruption
            await ClearAllEntitiesAsync(context);

            // Reset Identity user IsActive flags to match expected seed state.
            // Previous scenarios may have toggled user statuses via the API, which
            // updates Identity.IsActive. We skip full Identity re-creation (expensive
            // password hashing ~100ms/user) and only reset the IsActive property.
            // Always set unconditionally to avoid stale state from prior test runs.
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            // Disabled user must have IsActive = false (always set unconditionally)
            var disabledIdentityUser = await userManager.FindByIdAsync(DisabledUserId);
            if (disabledIdentityUser != null)
            {
                disabledIdentityUser.IsActive = false;
                var disableResult = await userManager.UpdateAsync(disabledIdentityUser);
                if (!disableResult.Succeeded)
                {
                    // Fallback: update directly via IdentityContext if UserManager fails
                    var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
                    var directUser = await identityContext.Users.FindAsync(DisabledUserId);
                    if (directUser != null)
                    {
                        directUser.IsActive = false;
                        await identityContext.SaveChangesAsync();
                    }
                }
            }

            // Active users must have IsActive = true (always set unconditionally)
            var activeUserIds = new[] { StandardUserId, AdminUserId, ProUserId, BasicUserId };
            foreach (var userId in activeUserIds)
            {
                var identityUser = await userManager.FindByIdAsync(userId);
                if (identityUser != null)
                {
                    identityUser.IsActive = true;
                    var activateResult = await userManager.UpdateAsync(identityUser);
                    if (!activateResult.Succeeded)
                    {
                        // Fallback: update directly via IdentityContext if UserManager fails
                        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
                        var directUser = await identityContext.Users.FindAsync(userId);
                        if (directUser != null)
                        {
                            directUser.IsActive = true;
                            await identityContext.SaveChangesAsync();
                        }
                    }
                }
            }

            // Re-seed with fresh data
            await SeedUsersAsync(context);
            await SeedBoatListingsAsync(context);
            await SeedUserFavoritesAsync(context);
            await SeedUserBoatViewsAsync(context);
            await SeedSavedSearchesAsync(context);
            await SeedPriceAlertsAsync(context);
            await SeedPriceHistoriesAsync(context);
            await SeedScraperConfigurationsAsync(context);
            await SeedScraperRunsAsync(context);
            await SeedScraperActivityLogsAsync(context);

            _dataSeeded = true;
        }
        finally
        {
            _resetLock.Release();
        }
    }

    /// <summary>
    /// Seeds a specific test scenario with custom data.
    /// </summary>
    public async Task SeedScenarioAsync(TestDataScenario scenario)
    {
        // External-stack mode: the test process has no DI/EF handle.
        // Delegate to the backend container's TestFixturesController
        // which runs the equivalent server-side seed against the live
        // database. The controller-side switch mirrors the cases below.
        if (_externalStack)
        {
            using var fixturesClient = new TestFixturesClient(this);
            await fixturesClient.SeedScenarioAsync(scenario.ToString());
            return;
        }

        using var scope = _factory!.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        switch (scenario)
        {
            case TestDataScenario.BasicSet:
                await SeedBasicSetAsync(context);
                break;
            case TestDataScenario.SearchTesting:
                await SeedSearchTestingSetAsync(context);
                break;
            case TestDataScenario.ComparisonTesting:
                await SeedComparisonTestingSetAsync(context);
                break;
            case TestDataScenario.AlertTesting:
                await SeedAlertTestingSetAsync(context);
                break;
            case TestDataScenario.PremiumFeatures:
                await SeedPremiumFeaturesSetAsync(context);
                break;
        }
    }

    #region Identity Seeding

    /// <summary>
    /// Seeds ASP.NET Identity users and roles so the login endpoint can validate credentials.
    /// Must be called before SeedUsersAsync since User.AspNetUserId references these records.
    /// </summary>
    private static async Task SeedIdentityUsersAsync(IServiceProvider serviceProvider)
    {
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // Create roles
        string[] roles = { "SuperAdmin", "Admin", "Moderator", "User", "Pro" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Create identity users with known passwords for E2E tests
        // IsActive is set directly during creation to avoid silent failures from post-creation updates
        var testUsers = new[]
        {
            (Id: StandardUserId, Email: StandardUserEmail, Password: "TestPassword123!", Roles: new[] { "User" }, IsActive: true),
            (Id: AdminUserId, Email: AdminUserEmail, Password: "TestPassword123!", Roles: new[] { "Admin", "SuperAdmin" }, IsActive: true),
            (Id: ProUserId, Email: ProUserEmail, Password: "TestPassword123!", Roles: new[] { "User", "Pro" }, IsActive: true),
            (Id: BasicUserId, Email: BasicUserEmail, Password: "TestPassword123!", Roles: new[] { "User" }, IsActive: true),
            (Id: DisabledUserId, Email: DisabledUserEmail, Password: "TestPassword123!", Roles: new[] { "User" }, IsActive: false),
        };

        foreach (var (id, email, password, userRoles, isActive) in testUsers)
        {
            if (await userManager.FindByIdAsync(id) != null) continue;

            var appUser = new ApplicationUser
            {
                Id = id,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                IsActive = isActive
            };

            var result = await userManager.CreateAsync(appUser, password);
            if (result.Succeeded)
            {
                foreach (var role in userRoles)
                {
                    await userManager.AddToRoleAsync(appUser, role);
                }
            }
            else
            {
                throw new InvalidOperationException(
                    $"Failed to create Identity user {email}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
            }
        }
    }

    #endregion

    #region User Seeding

    private async Task SeedUsersAsync(SailboatNexusContext context)
    {
        // Create users with different roles and configurations
        var standardUser = TestDataBuilder.User()
            .WithId(1)
            .WithEmail(StandardUserEmail)
            .WithName("E2E", "User")
            .WithAspNetUserId(StandardUserId)
            .AsStandardUser()
            .WithBoatPreferences(minPrice: 50000, maxPrice: 300000, minLength: 30, maxLength: 50)
            .WithPreferredMakes("Catalina", "Beneteau", "Hunter")
            .WithPreferredLocations("San Diego, CA", "Annapolis, MD")
            .Build();

        var adminUser = TestDataBuilder.User()
            .WithId(2)
            .WithEmail(AdminUserEmail)
            .WithName("E2E", "Admin")
            .WithAspNetUserId(AdminUserId)
            .AsAdmin()
            .Build();

        var proUser = TestDataBuilder.User()
            .WithId(3)
            .WithEmail(ProUserEmail)
            .WithName("E2E", "ProUser")
            .WithAspNetUserId(ProUserId)
            .AsPremiumUser()
            .WithBoatPreferences(minPrice: 100000, maxPrice: 500000, minLength: 40, maxLength: 60)
            .WithBluewaterPreference(true, 3.5m)
            .WithNotificationSettings(email: true, sms: true, push: true, frequencyHours: 1)
            .Build();

        var basicUser = TestDataBuilder.User()
            .WithId(4)
            .WithEmail(BasicUserEmail)
            .WithName("E2E", "BasicUser")
            .WithAspNetUserId(BasicUserId)
            .AsStandardUser()
            .WithBoatPreferences(minPrice: 0, maxPrice: 100000, minLength: 25, maxLength: 35)
            .Build();

        var disabledUser = TestDataBuilder.User()
            .WithId(5)
            .WithEmail(DisabledUserEmail)
            .WithName("E2E", "DisabledUser")
            .WithAspNetUserId(DisabledUserId)
            .AsStandardUser()
            .IsInactive()
            .Build();

        _seededUsers.AddRange(new[] { standardUser, adminUser, proUser, basicUser, disabledUser });
        await context.Users.AddRangeAsync(_seededUsers);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Boat Listing Seeding

    private async Task SeedBoatListingsAsync(SailboatNexusContext context)
    {
        var boats = new List<BoatListing>();

 // Seed diverse boat inventory for testing
        // Beneteau boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Beneteau", "Oceanis 40.1")
            .WithYear(2022)
            .WithPrice(285000)
            .WithDimensions(39.5m, 13.0m, 6.8m)
            .WithLocation("San Diego", "CA")
            .AsCruisingSailboat()
            .WithBroker("Pacific Yacht Sales", "Pacific Yachts", "(619) 555-0101", "sales@pacificyachts.com")
            .WithConditionScore(85)
            .WithDealScore(72)
            .WithDescription("Well-maintained 2022 Beneteau Oceanis 40.1 with all factory options.")
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Beneteau", "First 45")
            .WithYear(2019)
            .WithPrice(325000)
            .WithDimensions(45.2m, 14.2m, 7.5m)
            .WithLocation("Newport", "RI")
            .AsRacingSailboat()
            .WithConditionScore(90)
            .WithDealScore(68)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Beneteau", "Oceanis 46")
            .WithYear(2020)
            .WithPrice(395000)
            .WithDimensions(46.0m, 14.8m, 7.2m)
            .WithLocation("Annapolis", "MD")
            .AsCruisingSailboat()
            .IsEnriched()
            .WithDealScore(75)
            .Build());

        // Catalina boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Catalina", "34")
            .WithYear(2015)
            .WithPrice(95000)
            .WithDimensions(34.0m, 11.5m, 5.0m)
            .WithLocation("San Francisco", "CA")
            .AsCruisingSailboat()
            .WithCondition("Good")
            .WithConditionScore(70)
            .WithDealScore(82)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Catalina", "385")
            .WithYear(2018)
            .WithPrice(175000)
            .WithDimensions(38.5m, 12.5m, 5.8m)
            .WithLocation("Seattle", "WA")
            .AsCruisingSailboat()
            .WithDealScore(78)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Catalina", "445")
            .WithYear(2021)
            .WithPrice(425000)
            .WithDimensions(44.5m, 13.8m, 6.5m)
            .WithLocation("Miami", "FL")
            .AsCruisingSailboat()
            .IsEnriched()
            .Build());

        // Hunter boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Hunter", "33")
            .WithYear(2012)
            .WithPrice(65000)
            .WithDimensions(33.0m, 11.0m, 4.8m)
            .WithLocation("Charleston", "SC")
            .AsCruisingSailboat()
            .WithCondition("Fair")
            .WithConditionScore(55)
            .WithDealScore(88)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Hunter", "410")
            .WithYear(2016)
            .WithPrice(145000)
            .WithDimensions(41.0m, 13.5m, 5.5m)
            .WithLocation("San Diego", "CA")
            .AsCruisingSailboat()
            .WithDealScore(80)
            .Build());

        // Jeanneau boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Jeanneau", "Sun Odyssey 44")
            .WithYear(2017)
            .WithPrice(215000)
            .WithDimensions(44.0m, 14.0m, 6.5m)
            .WithLocation("Annapolis", "MD")
            .AsCruisingSailboat()
            .IsEnriched()
            .WithConditionScore(82)
            .WithDealScore(74)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Jeanneau", "Sun Odyssey 49")
            .WithYear(2020)
            .WithPrice(385000)
            .WithDimensions(49.0m, 15.0m, 7.0m)
            .WithLocation("Newport", "RI")
            .AsCruisingSailboat()
            .Build());

        // Bavaria boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Bavaria", "Cruiser 46")
            .WithYear(2018)
            .WithPrice(265000)
            .WithDimensions(46.0m, 14.5m, 6.8m)
            .WithLocation("Miami", "FL")
            .AsCruisingSailboat()
            .WithDealScore(76)
            .Build());

        // Lagoon catamarans
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Lagoon", "42")
            .WithYear(2019)
            .WithPrice(495000)
            .WithDimensions(42.0m, 24.0m, 4.2m)
            .WithLocation("Fort Lauderdale", "FL")
            .AsCatamaran()
            .WithConditionScore(92)
            .WithDealScore(65)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Lagoon", "450")
            .WithYear(2021)
            .WithPrice(625000)
            .WithDimensions(45.0m, 25.5m, 4.5m)
            .WithLocation("San Diego", "CA")
            .AsCatamaran()
            .Build());

        // Fountaine Pajot catamaran
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Fountaine Pajot", "Lucia 40")
            .WithYear(2020)
            .WithPrice(475000)
            .WithDimensions(40.0m, 22.0m, 4.0m)
            .WithLocation("Miami", "FL")
            .AsCatamaran()
            .WithDealScore(70)
            .Build());

        // High-end boat
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Nautor Swan", "54")
            .WithYear(2015)
            .WithPrice(950000)
            .WithDimensions(54.0m, 15.0m, 9.5m)
            .WithLocation("Newport", "RI")
            .WithHullMaterial("Fiberglass")
            .WithCondition("Excellent")
            .WithConditionScore(95)
            .WithDealScore(60)
            .IsEnriched()
            .Build());

        // Budget boats
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("MacGregor", "26M")
            .WithYear(2008)
            .WithPrice(18000)
            .WithDimensions(26.0m, 8.0m, 1.5m)
            .WithLocation("Chicago", "IL")
            .WithCondition("Fair")
            .WithConditionScore(45)
            .WithDealScore(90)
            .Build());

        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Catalina", "22")
            .WithYear(2005)
            .WithPrice(12000)
            .WithDimensions(22.0m, 7.8m, 3.5m)
            .WithLocation("Houston", "TX")
            .WithCondition("Good")
            .WithDealScore(92)
            .Build());

        // Sold boat for testing filters
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Beneteau", "Oceanis 38")
            .WithYear(2016)
            .WithPrice(175000)
            .WithLocation("San Diego", "CA")
            .AsCruisingSailboat()
            .IsSold(DateTime.UtcNow.AddDays(-14))
            .Build());

        // Inactive listing
        boats.Add(TestDataBuilder.Boat()
            .WithMakeModel("Hunter", "356")
            .WithYear(2010)
            .WithPrice(85000)
            .WithLocation("Seattle", "WA")
            .AsCruisingSailboat()
            .IsInactive()
            .Build());

        _seededBoats.AddRange(boats);
        await context.BoatListings.AddRangeAsync(_seededBoats);
        await context.SaveChangesAsync();
    }


    #endregion

    #region User Favorites Seeding

    private async Task SeedUserFavoritesAsync(SailboatNexusContext context)
    {
        var standardUser = _seededUsers.First(u => u.Email == StandardUserEmail);
        var proUser = _seededUsers.First(u => u.Email == ProUserEmail);

        // Standard user favorites (3 total to match Dashboard feature expectations)
        var beneteauBoat = _seededBoats.First(b => b.Make == "Beneteau" && b.Model == "Oceanis 40.1");
        var catalinaBoat = _seededBoats.First(b => b.Make == "Catalina" && b.Model == "34");
        var hunterBoat33 = _seededBoats.First(b => b.Make == "Hunter" && b.Model == "33");

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(standardUser)
            .ForBoat(beneteauBoat)
            .WithNotes("Great boat, need to schedule showing")
            .Build());

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(standardUser)
            .ForBoat(catalinaBoat)
            .WithNotes("Budget-friendly option")
            .Build());

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(standardUser)
            .ForBoat(hunterBoat33)
            .WithNotes("Affordable cruiser worth considering")
            .Build());

        // Pro user favorites
        var lagoonBoat = _seededBoats.First(b => b.Make == "Lagoon" && b.Model == "42");
        var swanBoat = _seededBoats.First(b => b.Make == "Nautor Swan");
        var jeanneauBoat = _seededBoats.First(b => b.Make == "Jeanneau" && b.Model == "Sun Odyssey 44");

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(proUser)
            .ForBoat(lagoonBoat)
            .WithNotes("Top catamaran choice")
            .Build());

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(proUser)
            .ForBoat(swanBoat)
            .WithNotes("Dream boat - premium option")
            .Build());

        _seededFavorites.Add(TestDataBuilder.Favorite()
            .ForUser(proUser)
            .ForBoat(jeanneauBoat)
            .Build());

        await context.UserFavorites.AddRangeAsync(_seededFavorites);
        await context.SaveChangesAsync();
    }

    #endregion

    #region User Boat View Seeding

    private async Task SeedUserBoatViewsAsync(SailboatNexusContext context)
    {
        var standardUser = _seededUsers.First(u => u.Email == StandardUserEmail);
        var proUser = _seededUsers.First(u => u.Email == ProUserEmail);

        // Standard user: 5 recent views with staggered timestamps
        // These populate the recently-viewed-widget and activity-timeline on the dashboard
        var standardViewBoats = _seededBoats
            .Where(b => b.IsActive)
            .Take(5)
            .ToList();

        for (var i = 0; i < standardViewBoats.Count; i++)
        {
            _seededBoatViews.Add(new UserBoatView
            {
                UserId = standardUser.Id,
                BoatListingId = standardViewBoats[i].Id,
                // Stagger views over the last 24 hours to ensure they show in timeline
                ViewedAt = DateTime.UtcNow.AddHours(-(i * 3))
            });
        }

        // Pro user: 3 recent views
        var proViewBoats = _seededBoats
            .Where(b => b.IsActive)
            .Skip(3)
            .Take(3)
            .ToList();

        for (var i = 0; i < proViewBoats.Count; i++)
        {
            _seededBoatViews.Add(new UserBoatView
            {
                UserId = proUser.Id,
                BoatListingId = proViewBoats[i].Id,
                ViewedAt = DateTime.UtcNow.AddHours(-(i * 4))
            });
        }

        await context.UserBoatViews.AddRangeAsync(_seededBoatViews);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Saved Search Seeding

    private async Task SeedSavedSearchesAsync(SailboatNexusContext context)
    {
        var standardUser = _seededUsers.First(u => u.Email == StandardUserEmail);
        var proUser = _seededUsers.First(u => u.Email == ProUserEmail);

        // Standard user saved searches
        _seededSearches.Add(TestDataBuilder.SavedSearch()
            .WithName("San Diego Sailboats")
            .ForUser(standardUser)
            .WithLocation("San Diego, CA", 50)
            .WithPriceRange(50000, 200000)
            .WithLengthRange(30, 45)
            .WithAlertSettings(enabled: true, frequencyHours: 24)
            .WithResultCount(5)
            .WithLastRunDate(DateTime.UtcNow.AddHours(-2))
            .Build());

        _seededSearches.Add(TestDataBuilder.SavedSearch()
            .WithName("Budget Catalinas")
            .ForUser(standardUser)
            .WithMake("Catalina")
            .WithPriceRange(null, 100000)
            .WithYearRange(2005, null)
            .WithAlertSettings(enabled: true, frequencyHours: 48)
            .Build());

        // Pro user saved searches
        _seededSearches.Add(TestDataBuilder.SavedSearch()
            .WithName("Bluewater Cruisers")
            .ForUser(proUser)
            .ForCruisingSailboats()
            .WithPriceRange(200000, 500000)
            .WithBluewaterPreference(true, 3.5m)
            .WithAlertSettings(enabled: true, frequencyHours: 1)
            .WithResultCount(8)
            .Build());

        _seededSearches.Add(TestDataBuilder.SavedSearch()
            .WithName("Premium Catamarans")
            .ForUser(proUser)
            .ForCatamarans()
            .WithPriceRange(400000, 800000)
            .WithYearRange(2018, null)
            .WithAlertSettings(enabled: true, frequencyHours: 6)
            .Build());

        _seededSearches.Add(TestDataBuilder.SavedSearch()
            .WithName("East Coast Options")
            .ForUser(proUser)
            .WithLocation("Annapolis, MD", 100)
            .WithLengthRange(40, 55)
            .Build());

        await context.SavedSearches.AddRangeAsync(_seededSearches);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Price Alert Seeding

    private async Task SeedPriceAlertsAsync(SailboatNexusContext context)
    {
        var standardUser = _seededUsers.First(u => u.Email == StandardUserEmail);
        var proUser = _seededUsers.First(u => u.Email == ProUserEmail);

        // Standard user alerts
        var beneteauBoat = _seededBoats.First(b => b.Make == "Beneteau" && b.Model == "Oceanis 40.1");

        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Beneteau 40.1 Price Drop")
            .ForUser(standardUser)
            .ForBoat(beneteauBoat)
            .WithTargetPrice(250000)
            .WithPercentageDropThreshold(10)
            .WithNotificationSettings(email: true, push: true)
            .Build());

        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Any Catalina Under $80k")
            .ForUser(standardUser)
            .WithMake("Catalina")
            .WithPriceRange(null, 80000)
            .WithYearRange(2010, null)
            .Build());

        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("San Diego Deals Under $200k")
            .ForUser(standardUser)
            .WithPriceRange(null, 200000)
            .WithNotificationSettings(email: true, push: false)
            .Build());

        // Pro user alerts - including smart alerts
        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Great Deals on Cruisers")
            .ForUser(proUser)
            .AsGreatDealAlert(minDealScore: 80)
            .WithLengthRange(40, 55)
            .WithPriceRange(150000, 400000)
            .WithNotificationSettings(email: true, sms: true, push: true)
            .Build());

        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Undervalued Boats")
            .ForUser(proUser)
            .AsUndervaluedAlert(minConditionScore: 70)
            .WithPriceRange(100000, 300000)
            .Build());

        var lagoonBoat = _seededBoats.First(b => b.Make == "Lagoon" && b.Model == "42");
        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Similar to My Favorite Lagoon")
            .ForUser(proUser)
            .AsSimilarToBoatAlert(lagoonBoat, similarityThreshold: 0.75m)
            .Build());

        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Similar to All Favorites")
            .ForUser(proUser)
            .AsSimilarToFavoritesAlert(0.7m)
            .Build());

        // Triggered alert for testing
        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Triggered Test Alert")
            .ForUser(standardUser)
            .WithMake("Hunter")
            .WithPriceRange(null, 100000)
            .IsTriggered(DateTime.UtcNow.AddDays(-1))
            .Build());

        // Inactive alert
        _seededAlerts.Add(TestDataBuilder.AlertSubscription()
            .WithName("Old Inactive Alert")
            .ForUser(standardUser)
            .WithMake("Bavaria")
            .IsInactive()
            .Build());

        await context.AlertSubscriptions.AddRangeAsync(_seededAlerts);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Price History Seeding

    private async Task SeedPriceHistoriesAsync(SailboatNexusContext context)
    {
        // Add price history for boats with significant price changes
        var beneteauBoat = _seededBoats.First(b => b.Make == "Beneteau" && b.Model == "Oceanis 40.1");
        var catalinaBoat = _seededBoats.First(b => b.Make == "Catalina" && b.Model == "34");
        var hunterBoat = _seededBoats.First(b => b.Make == "Hunter" && b.Model == "33");

        // Beneteau price history - gradual decrease
        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(beneteauBoat)
            .WithPrice(310000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-90))
            .Build());

        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(beneteauBoat)
            .WithPrice(299000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-60))
            .Build());

        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(beneteauBoat)
            .WithPrice(285000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-30))
            .WithNotes("Price reduced for quick sale")
            .Build());

        // Catalina price history - stable
        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(catalinaBoat)
            .WithPrice(99000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-120))
            .Build());

        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(catalinaBoat)
            .WithPrice(95000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-60))
            .Build());

        // Hunter price history - significant drop
        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(hunterBoat)
            .WithPrice(85000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-90))
            .Build());

        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(hunterBoat)
            .WithPrice(75000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-45))
            .Build());

        _seededPriceHistories.Add(TestDataBuilder.PriceHistory()
            .ForBoat(hunterBoat)
            .WithPrice(65000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-14))
            .WithNotes("Motivated seller - 23% price reduction")
            .Build());

        await context.PriceHistories.AddRangeAsync(_seededPriceHistories);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Scraper Configuration Seeding

    private static async Task SeedScraperConfigurationsAsync(SailboatNexusContext context)
    {
        var scrapers = new[]
        {
            new ScraperConfiguration
            {
                Id = 1,
                Name = "SailboatData Scraper",
                Description = "Scrapes boat specifications and listings from SailboatData.com",
                TargetUrl = "https://www.sailboatdata.com",
                IsActive = true,
                Status = ScraperStatus.Idle,
                IntervalMinutes = 60,
                LastRun = DateTime.UtcNow.AddMinutes(-35),
                NextRun = DateTime.UtcNow.AddMinutes(25),
                SuccessfulRuns = 47,
                FailedRuns = 2,
                TotalItemsScraped = 1523,
                CreatedAt = DateTime.UtcNow.AddDays(-90),
                CreatedBy = "system"
            },
            new ScraperConfiguration
            {
                Id = 2,
                Name = "Test Marketplace Scraper",
                Description = "Scrapes listings from test marketplace",
                TargetUrl = "https://www.boattrader.com",
                IsActive = true,
                Status = ScraperStatus.Idle,
                IntervalMinutes = 120,
                LastRun = DateTime.UtcNow.AddHours(-3),
                NextRun = DateTime.UtcNow.AddMinutes(60),
                SuccessfulRuns = 23,
                FailedRuns = 1,
                TotalItemsScraped = 856,
                CreatedAt = DateTime.UtcNow.AddDays(-60),
                CreatedBy = "admin"
            },
            new ScraperConfiguration
            {
                Id = 3,
                Name = "Active Scraper",
                Description = "Currently running scraper for YachtWorld listings",
                TargetUrl = "https://www.yachtworld.com",
                IsActive = true,
                Status = ScraperStatus.Running,
                IntervalMinutes = 90,
                LastRun = DateTime.UtcNow.AddMinutes(-5),
                SuccessfulRuns = 31,
                FailedRuns = 0,
                TotalItemsScraped = 2104,
                CreatedAt = DateTime.UtcNow.AddDays(-45),
                CreatedBy = "admin"
            },
            new ScraperConfiguration
            {
                Id = 4,
                Name = "Failing Scraper",
                Description = "Scraper that has been experiencing errors",
                TargetUrl = "https://www.sailboatlistings.com",
                IsActive = true,
                Status = ScraperStatus.Error,
                IntervalMinutes = 180,
                LastRun = DateTime.UtcNow.AddHours(-1),
                LastError = "Connection timeout after 30 seconds",
                SuccessfulRuns = 12,
                FailedRuns = 8,
                TotalItemsScraped = 341,
                CreatedAt = DateTime.UtcNow.AddDays(-30),
                CreatedBy = "admin"
            },
            new ScraperConfiguration
            {
                Id = 5,
                Name = "Disabled Scraper",
                Description = "Scraper that has been disabled by admin",
                TargetUrl = "https://www.boats.com",
                IsActive = false,
                Status = ScraperStatus.Disabled,
                IntervalMinutes = 240,
                LastRun = DateTime.UtcNow.AddDays(-14),
                SuccessfulRuns = 5,
                FailedRuns = 3,
                TotalItemsScraped = 120,
                CreatedAt = DateTime.UtcNow.AddDays(-60),
                CreatedBy = "admin"
            }
        };

        await context.ScraperConfigurations.AddRangeAsync(scrapers);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Scraper Run Seeding

    private async Task SeedScraperRunsAsync(SailboatNexusContext context)
    {
        var runs = new List<ScraperRun>();

        // Run 1: Completed run for SailboatData Scraper (Id=1) - large batch
        runs.Add(new ScraperRun
        {
            Id = 1,
            ScraperConfigurationId = 1,
            StartTime = DateTime.UtcNow.AddHours(-2),
            EndTime = DateTime.UtcNow.AddHours(-2).AddMinutes(12),
            Status = ScraperRunStatus.Completed,
            ItemsFound = 156,
            ItemsProcessed = 150,
            ItemsAdded = 42,
            ItemsUpdated = 98,
            ItemsSkipped = 10,
            ItemsErrored = 0,
            HttpRequests = 312,
            HttpErrors = 0,
            BytesDownloaded = 4_500_000,
            AverageResponseTime = 245.5,
            LogOutput = "Completed successfully: 150 items processed, 42 new listings added"
        });

        // Run 2: Failed run for Failing Scraper (Id=4)
        runs.Add(new ScraperRun
        {
            Id = 2,
            ScraperConfigurationId = 4,
            StartTime = DateTime.UtcNow.AddHours(-1),
            EndTime = DateTime.UtcNow.AddHours(-1).AddMinutes(3),
            Status = ScraperRunStatus.Failed,
            ItemsFound = 23,
            ItemsProcessed = 8,
            ItemsAdded = 3,
            ItemsUpdated = 5,
            ItemsSkipped = 0,
            ItemsErrored = 15,
            HttpRequests = 45,
            HttpErrors = 12,
            BytesDownloaded = 350_000,
            AverageResponseTime = 8500.0,
            ErrorMessage = "Connection timeout after 30 seconds while scraping https://www.sailboatlistings.com/page/4",
            StackTrace = "System.Net.Http.HttpRequestException: Connection timed out\n  at System.Net.Http.HttpClient.SendAsync()",
            Errors = new List<string>
            {
                "Timeout on /page/4: Connection timeout after 30s",
                "Timeout on /page/5: Connection timeout after 30s",
                "Parse error on listing #12847: Missing required field 'price'",
                "HTTP 503 on /page/6: Service Unavailable"
            },
            LogOutput = "Failed: Connection timeout while processing page 4"
        });

        // Run 3: Currently running run for Active Scraper (Id=3)
        runs.Add(new ScraperRun
        {
            Id = 3,
            ScraperConfigurationId = 3,
            StartTime = DateTime.UtcNow.AddMinutes(-5),
            EndTime = null,
            LastHeartbeat = DateTime.UtcNow.AddSeconds(-15),
            Status = ScraperRunStatus.Running,
            ItemsFound = 67,
            ItemsProcessed = 34,
            ItemsAdded = 12,
            ItemsUpdated = 20,
            ItemsSkipped = 2,
            ItemsErrored = 0,
            HttpRequests = 89,
            HttpErrors = 0,
            BytesDownloaded = 1_200_000,
            AverageResponseTime = 320.8
        });

        // Run 4: Cancelled run for Test Marketplace Scraper (Id=2)
        runs.Add(new ScraperRun
        {
            Id = 4,
            ScraperConfigurationId = 2,
            StartTime = DateTime.UtcNow.AddHours(-5),
            EndTime = DateTime.UtcNow.AddHours(-5).AddMinutes(7),
            Status = ScraperRunStatus.Cancelled,
            ItemsFound = 45,
            ItemsProcessed = 22,
            ItemsAdded = 8,
            ItemsUpdated = 14,
            ItemsSkipped = 0,
            ItemsErrored = 0,
            HttpRequests = 55,
            HttpErrors = 0,
            BytesDownloaded = 800_000,
            AverageResponseTime = 190.3,
            LogOutput = "Run cancelled by admin after processing 22 of 45 items"
        });

        // Run 5: Completed run for SailboatData Scraper (Id=1) - older run with many items
        runs.Add(new ScraperRun
        {
            Id = 5,
            ScraperConfigurationId = 1,
            StartTime = DateTime.UtcNow.AddDays(-1),
            EndTime = DateTime.UtcNow.AddDays(-1).AddMinutes(25),
            Status = ScraperRunStatus.Completed,
            ItemsFound = 342,
            ItemsProcessed = 340,
            ItemsAdded = 87,
            ItemsUpdated = 245,
            ItemsSkipped = 8,
            ItemsErrored = 2,
            HttpRequests = 684,
            HttpErrors = 2,
            BytesDownloaded = 12_000_000,
            AverageResponseTime = 185.2,
            Errors = new List<string>
            {
                "Parse error on listing #9821: Invalid price format '$TBD'",
                "HTTP 429 on /page/12: Rate limit exceeded (retried successfully)"
            },
            LogOutput = "Completed: 340/342 items processed, 2 errors encountered"
        });

        _seededScraperRuns.AddRange(runs);
        await context.ScraperRuns.AddRangeAsync(_seededScraperRuns);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Scraper Activity Log Seeding

    private async Task SeedScraperActivityLogsAsync(SailboatNexusContext context)
    {
        var logs = new List<ScraperActivityLog>();
        var baseTime = DateTime.UtcNow.AddHours(-2);

        // Activity logs for completed run (Run Id=1, Scraper Id=1 - SailboatData)
        logs.Add(new ScraperActivityLog
        {
            Id = 1,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime,
            Phase = "initialization",
            PhaseDisplayName = "Initialization",
            CurrentAction = "Started scraping SailboatData.com",
            ProgressPercentage = 0,
            PhaseProgress = 0,
            ItemsFound = 0,
            ItemsProcessed = 0,
            ItemsSuccessful = 0,
            ItemsFailed = 0,
            TotalElapsedMs = 0,
            PagesLoaded = 0,
            RequestsMade = 0,
            ErrorsEncountered = 0,
            AverageQualityScore = 0m,
            ExtractionConfidence = 0m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 2,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime.AddSeconds(30),
            Phase = "discovery",
            PhaseDisplayName = "Page Discovery",
            CurrentAction = "Processing page 1 of listing index",
            CurrentUrl = "https://www.sailboatdata.com/sailboat?page=1",
            ProgressPercentage = 10,
            PhaseProgress = 25,
            ItemsFound = 42,
            ItemsProcessed = 0,
            ItemsSuccessful = 0,
            ItemsFailed = 0,
            TotalElapsedMs = 30000,
            PagesLoaded = 1,
            BytesDownloaded = 250_000,
            RequestsMade = 5,
            ErrorsEncountered = 0,
            AverageQualityScore = 0m,
            ExtractionConfidence = 0m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 3,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime.AddMinutes(2),
            Phase = "extraction",
            PhaseDisplayName = "Data Extraction",
            CurrentAction = "Found 15 listings on current page",
            CurrentUrl = "https://www.sailboatdata.com/sailboat?page=2",
            ProgressPercentage = 30,
            PhaseProgress = 50,
            ItemsFound = 98,
            ItemsProcessed = 42,
            ItemsSuccessful = 40,
            ItemsFailed = 0,
            TotalElapsedMs = 120000,
            PagesLoaded = 4,
            BytesDownloaded = 1_200_000,
            RequestsMade = 48,
            ErrorsEncountered = 0,
            AverageQualityScore = 0.92m,
            ExtractionConfidence = 0.88m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 4,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime.AddMinutes(5),
            Phase = "extraction",
            SubPhase = "rate_limit_check",
            PhaseDisplayName = "Data Extraction",
            SubPhaseDisplayName = "Rate Limit Check",
            CurrentAction = "Rate limit approaching - slowing down requests",
            ProgressPercentage = 55,
            PhaseProgress = 70,
            ItemsFound = 135,
            ItemsProcessed = 85,
            ItemsSuccessful = 83,
            ItemsFailed = 0,
            TotalElapsedMs = 300000,
            PagesLoaded = 8,
            BytesDownloaded = 2_800_000,
            RequestsMade = 156,
            ErrorsEncountered = 0,
            AverageQualityScore = 0.91m,
            ExtractionConfidence = 0.87m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 5,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime.AddMinutes(8),
            Phase = "extraction",
            SubPhase = "slow_response",
            PhaseDisplayName = "Data Extraction",
            SubPhaseDisplayName = "Slow Response Warning",
            CurrentAction = "Slow response from server (avg 850ms)",
            ProgressPercentage = 75,
            PhaseProgress = 85,
            ItemsFound = 150,
            ItemsProcessed = 120,
            ItemsSuccessful = 118,
            ItemsFailed = 0,
            TotalElapsedMs = 480000,
            PagesLoaded = 12,
            BytesDownloaded = 3_600_000,
            RequestsMade = 240,
            ErrorsEncountered = 0,
            AverageQualityScore = 0.90m,
            ExtractionConfidence = 0.86m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 6,
            ScraperRunId = 1,
            ScraperConfigurationId = 1,
            Timestamp = baseTime.AddMinutes(12),
            Phase = "completion",
            PhaseDisplayName = "Completion",
            CurrentAction = "Scraping completed successfully",
            ProgressPercentage = 100,
            PhaseProgress = 100,
            ItemsFound = 156,
            ItemsProcessed = 150,
            ItemsSuccessful = 150,
            ItemsFailed = 0,
            TotalElapsedMs = 720000,
            PagesLoaded = 16,
            BytesDownloaded = 4_500_000,
            RequestsMade = 312,
            ErrorsEncountered = 0,
            AverageQualityScore = 0.91m,
            ExtractionConfidence = 0.87m
        });

        // Activity logs for failed run (Run Id=2, Scraper Id=4 - Failing Scraper)
        var failBaseTime = DateTime.UtcNow.AddHours(-1);

        logs.Add(new ScraperActivityLog
        {
            Id = 7,
            ScraperRunId = 2,
            ScraperConfigurationId = 4,
            Timestamp = failBaseTime,
            Phase = "initialization",
            PhaseDisplayName = "Initialization",
            CurrentAction = "Started scraping sailboatlistings.com",
            ProgressPercentage = 0,
            PhaseProgress = 0,
            ItemsFound = 0,
            ItemsProcessed = 0,
            ItemsSuccessful = 0,
            ItemsFailed = 0,
            TotalElapsedMs = 0,
            PagesLoaded = 0,
            RequestsMade = 0,
            ErrorsEncountered = 0,
            AverageQualityScore = 0m,
            ExtractionConfidence = 0m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 8,
            ScraperRunId = 2,
            ScraperConfigurationId = 4,
            Timestamp = failBaseTime.AddMinutes(1),
            Phase = "extraction",
            PhaseDisplayName = "Data Extraction",
            CurrentAction = "Failed to parse listing - missing price field",
            CurrentUrl = "https://www.sailboatlistings.com/listing/12847",
            ProgressPercentage = 20,
            PhaseProgress = 30,
            ItemsFound = 23,
            ItemsProcessed = 5,
            ItemsSuccessful = 3,
            ItemsFailed = 2,
            TotalElapsedMs = 60000,
            PagesLoaded = 2,
            BytesDownloaded = 150_000,
            RequestsMade = 18,
            ErrorsEncountered = 2,
            AverageQualityScore = 0.65m,
            ExtractionConfidence = 0.55m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 9,
            ScraperRunId = 2,
            ScraperConfigurationId = 4,
            Timestamp = failBaseTime.AddMinutes(3),
            Phase = "error",
            PhaseDisplayName = "Error",
            CurrentAction = "Connection timeout after 30 seconds",
            CurrentUrl = "https://www.sailboatlistings.com/page/4",
            ProgressPercentage = 35,
            PhaseProgress = 100,
            ItemsFound = 23,
            ItemsProcessed = 8,
            ItemsSuccessful = 5,
            ItemsFailed = 3,
            TotalElapsedMs = 180000,
            PagesLoaded = 3,
            BytesDownloaded = 350_000,
            RequestsMade = 45,
            ErrorsEncountered = 15,
            AverageQualityScore = 0.60m,
            ExtractionConfidence = 0.48m
        });

        // Activity logs for currently running run (Run Id=3, Scraper Id=3 - Active Scraper)
        var runningBaseTime = DateTime.UtcNow.AddMinutes(-5);

        logs.Add(new ScraperActivityLog
        {
            Id = 10,
            ScraperRunId = 3,
            ScraperConfigurationId = 3,
            Timestamp = runningBaseTime,
            Phase = "initialization",
            PhaseDisplayName = "Initialization",
            CurrentAction = "Started scraping YachtWorld listings",
            ProgressPercentage = 0,
            PhaseProgress = 0,
            ItemsFound = 0,
            ItemsProcessed = 0,
            ItemsSuccessful = 0,
            ItemsFailed = 0,
            TotalElapsedMs = 0,
            PagesLoaded = 0,
            RequestsMade = 0,
            ErrorsEncountered = 0,
            AverageQualityScore = 0m,
            ExtractionConfidence = 0m
        });

        logs.Add(new ScraperActivityLog
        {
            Id = 11,
            ScraperRunId = 3,
            ScraperConfigurationId = 3,
            Timestamp = runningBaseTime.AddMinutes(2),
            Phase = "extraction",
            PhaseDisplayName = "Data Extraction",
            CurrentAction = "Processing page 3 - found 22 new listings",
            CurrentUrl = "https://www.yachtworld.com/boats-for-sale?page=3",
            ProgressPercentage = 45,
            PhaseProgress = 50,
            ItemsFound = 67,
            ItemsProcessed = 34,
            ItemsSuccessful = 32,
            ItemsFailed = 0,
            TotalElapsedMs = 120000,
            EstimatedRemainingMs = 180000,
            PagesLoaded = 3,
            BytesDownloaded = 1_200_000,
            RequestsMade = 89,
            ErrorsEncountered = 0,
            AverageQualityScore = 0.93m,
            ExtractionConfidence = 0.90m
        });

        _seededActivityLogs.AddRange(logs);
        await context.ScraperActivityLogs.AddRangeAsync(_seededActivityLogs);
        await context.SaveChangesAsync();
    }

    #endregion

    #region Scenario-Specific Seeding

    /// <summary>
    /// Seeds a basic set: 10 boats, 3 users.
    /// </summary>
    private async Task SeedBasicSetAsync(SailboatNexusContext context)
    {
        var makes = new[] { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria" };
        var random = new Random(42);

        for (int i = 0; i < 10; i++)
        {
            var boat = TestDataBuilder.Boat()
                .WithMakeModel(makes[i % makes.Length], $"Model {30 + i}")
                .WithYear(2010 + random.Next(14))
                .WithPrice(50000 + random.Next(200000))
                .WithLocation("San Diego", "CA")
                .AsCruisingSailboat()
                .Build();

            await context.BoatListings.AddAsync(boat);
        }

        for (int i = 0; i < 3; i++)
        {
            var user = TestDataBuilder.User()
                .WithEmail($"basic-user-{i}@test.com")
                .WithName("Basic", $"User{i}")
                .Build();

            await context.Users.AddAsync(user);
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds a search testing set: 50 boats with varied attributes.
    /// </summary>
    private async Task SeedSearchTestingSetAsync(SailboatNexusContext context)
    {
        var makes = new[] { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria", "Lagoon", "Fountaine Pajot", "Dufour", "Hanse", "Nautor Swan" };
        var locations = new[] { "San Diego, CA", "Annapolis, MD", "Newport, RI", "Miami, FL", "Seattle, WA", "Charleston, SC", "Fort Lauderdale, FL", "San Francisco, CA" };
        var conditions = new[] { "Excellent", "Good", "Fair" };
        var random = new Random(42);

        for (int i = 0; i < 50; i++)
        {
            var make = makes[random.Next(makes.Length)];
            var location = locations[random.Next(locations.Length)].Split(',');
            var isCatamaran = make == "Lagoon" || make == "Fountaine Pajot";

            var builder = TestDataBuilder.Boat()
                .WithMakeModel(make, $"Model {25 + random.Next(30)}")
                .WithYear(2005 + random.Next(19))
                .WithPrice(25000 + random.Next(500000))
                .WithDimensions(25 + random.Next(35), 8 + random.Next(17), 3 + random.Next(8))
                .WithLocation(location[0].Trim(), location.Length > 1 ? location[1].Trim() : "USA")
                .WithCondition(conditions[random.Next(conditions.Length)])
                .WithDealScore(40 + random.Next(55))
                .WithConditionScore(40 + random.Next(55));

            if (isCatamaran)
            {
                builder.AsCatamaran();
            }
            else
            {
                builder.AsCruisingSailboat();
            }

            await context.BoatListings.AddAsync(builder.Build());
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds 5 similar boats for comparison testing.
    /// </summary>
    private async Task SeedComparisonTestingSetAsync(SailboatNexusContext context)
    {
        var baseSpecs = new[] {
            ("Beneteau", "Oceanis 40", 2020, 275000m, 40.0m),
            ("Jeanneau", "Sun Odyssey 41", 2019, 285000m, 41.0m),
            ("Bavaria", "Cruiser 41", 2020, 260000m, 41.0m),
            ("Dufour", "410", 2021, 295000m, 40.5m),
            ("Hanse", "418", 2020, 290000m, 41.8m)
        };

        foreach (var (make, model, year, price, length) in baseSpecs)
        {
            var boat = TestDataBuilder.Boat()
                .WithMakeModel(make, model)
                .WithYear(year)
                .WithPrice(price)
                .WithLength(length)
                .WithLocation("Annapolis", "MD")
                .AsCruisingSailboat()
                .WithAccommodations(6, 2, 3)
                .IsEnriched()
                .Build();

            await context.BoatListings.AddAsync(boat);
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds boats with price history for alert testing.
    /// </summary>
    private async Task SeedAlertTestingSetAsync(SailboatNexusContext context)
    {
        // Boat with dramatic price drops
        var droppingPriceBoat = TestDataBuilder.Boat()
            .WithMakeModel("Beneteau", "Oceanis 45")
            .WithYear(2018)
            .WithPrice(275000)
            .WithLocation("Miami", "FL")
            .AsCruisingSailboat()
            .Build();

        await context.BoatListings.AddAsync(droppingPriceBoat);
        await context.SaveChangesAsync();

        // Add dramatic price history
        var priceDrops = new[] { 350000m, 325000m, 310000m, 295000m, 275000m };
        for (int i = 0; i < priceDrops.Length; i++)
        {
            var history = TestDataBuilder.PriceHistory()
                .ForBoat(droppingPriceBoat)
                .WithPrice(priceDrops[i])
                .WithRecordedDate(DateTime.UtcNow.AddDays(-((priceDrops.Length - i) * 14)))
                .Build();

            await context.PriceHistories.AddAsync(history);
        }

        // Boat with stable price
        var stableBoat = TestDataBuilder.Boat()
            .WithMakeModel("Catalina", "42")
            .WithYear(2017)
            .WithPrice(195000)
            .WithLocation("San Diego", "CA")
            .AsCruisingSailboat()
            .Build();

        await context.BoatListings.AddAsync(stableBoat);
        await context.SaveChangesAsync();

        var stableHistory = TestDataBuilder.PriceHistory()
            .ForBoat(stableBoat)
            .WithPrice(195000)
            .WithRecordedDate(DateTime.UtcNow.AddDays(-90))
            .Build();

        await context.PriceHistories.AddAsync(stableHistory);

        // Great deal boat
        var greatDealBoat = TestDataBuilder.Boat()
            .WithMakeModel("Hunter", "410")
            .WithYear(2016)
            .WithPrice(125000)
            .WithLocation("Charleston", "SC")
            .AsCruisingSailboat()
            .WithDealScore(92)
            .WithConditionScore(85)
            .WithMarketPosition(MarketPosition.Undervalued)
            .Build();

        await context.BoatListings.AddAsync(greatDealBoat);
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds data for testing premium/pro features.
    /// </summary>
    private async Task SeedPremiumFeaturesSetAsync(SailboatNexusContext context)
    {
        var proUser = TestDataBuilder.User()
            .WithEmail("premium-test@test.com")
            .WithName("Premium", "Tester")
            .AsPremiumUser()
            .Build();

        await context.Users.AddAsync(proUser);
        await context.SaveChangesAsync();

        // Add multiple saved searches for pro user
        for (int i = 0; i < 10; i++)
        {
            var search = TestDataBuilder.SavedSearch()
                .WithName($"Pro Search {i + 1}")
                .ForUser(proUser)
                .WithPriceRange(50000 + i * 50000, 100000 + i * 50000)
                .WithAlertSettings(enabled: true, frequencyHours: 1)
                .Build();

            await context.SavedSearches.AddAsync(search);
        }

        // Add multiple smart alerts
        var alertTypes = new[] { 0, 1, 10, 11, 20, 21, 30 };
        foreach (var alertType in alertTypes)
        {
            var alert = TestDataBuilder.AlertSubscription()
                .WithName($"Smart Alert Type {alertType}")
                .ForUser(proUser)
                .AsSmartAlert(alertType)
                .Build();

            await context.AlertSubscriptions.AddAsync(alert);
        }

        await context.SaveChangesAsync();
    }

    #endregion

    #region JWT Token Generation

    /// <summary>
    /// Generates a JWT token for browser-based authentication.
    /// Issuer/Audience/Key are loaded from environment variables (Jwt__Issuer,
    /// Jwt__Audience, Jwt__Key) which are set by docker-compose.e2e.yml so the
    /// backend container and the test process sign/validate the same triple.
    /// Falls back to appsettings.Testing.json for local in-process scenarios.
    /// </summary>
    public string GenerateJwtToken(string userId, string email, string[] roles)
    {
        var (issuer, audience, signingKey) = E2EJwtConfig.Resolve();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, email)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24), // Longer expiry for E2E tests
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Generates an already-expired JWT token for session-refresh testing.
    /// </summary>
    public string GenerateExpiredJwtToken(string userId, string email, string[] roles)
    {
        var (issuer, audience, signingKey) = E2EJwtConfig.Resolve();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, email)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddHours(-2),
            expires: DateTime.UtcNow.AddHours(-1),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Gets JWT token for standard test user.
    /// </summary>
    public string GetStandardUserToken() => GenerateJwtToken(StandardUserId, StandardUserEmail, new[] { "User" });

    /// <summary>
    /// Gets JWT token for admin test user.
    /// </summary>
    public string GetAdminToken() => GenerateJwtToken(AdminUserId, AdminUserEmail, new[] { "Admin", "SuperAdmin" });

    /// <summary>
    /// Gets JWT token for pro test user.
    /// </summary>
    public string GetProUserToken() => GenerateJwtToken(ProUserId, ProUserEmail, new[] { "User", "Pro" });

    /// <summary>
    /// Gets JWT token for basic test user.
    /// </summary>
    public string GetBasicUserToken() => GenerateJwtToken(BasicUserId, BasicUserEmail, new[] { "User" });

    /// <summary>
    /// Creates an authenticated HTTP client for API calls during E2E tests.
    /// </summary>
    public HttpClient CreateAuthenticatedApiClient(string userId, string email, string[] roles)
    {
        var client = new HttpClient { BaseAddress = new Uri(BaseUrl) };
        var token = GenerateJwtToken(userId, email, roles);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Creates an authenticated HTTP client for the standard user.
    /// </summary>
    public HttpClient CreateStandardUserClient()
    {
        return CreateAuthenticatedApiClient(StandardUserId, StandardUserEmail, new[] { "User" });
    }

    /// <summary>
    /// Creates an authenticated HTTP client for the pro user.
    /// </summary>
    public HttpClient CreateProUserClient()
    {
        return CreateAuthenticatedApiClient(ProUserId, ProUserEmail, new[] { "User", "Pro" });
    }

    /// <summary>
    /// Creates an authenticated HTTP client for the admin user.
    /// </summary>
    public HttpClient CreateAdminUserClient()
    {
        return CreateAuthenticatedApiClient(AdminUserId, AdminUserEmail, new[] { "Admin", "SuperAdmin" });
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Gets a specific seeded user by email.
    /// </summary>
    public User? GetSeededUser(string email) => _seededUsers.FirstOrDefault(u => u.Email == email);

    /// <summary>
    /// Gets seeded boats by make.
    /// </summary>
    public IEnumerable<BoatListing> GetSeededBoatsByMake(string make) =>
        _seededBoats.Where(b => b.Make?.Equals(make, StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>
    /// Gets seeded boats in a price range.
    /// </summary>
    public IEnumerable<BoatListing> GetSeededBoatsInPriceRange(decimal minPrice, decimal maxPrice) =>
        _seededBoats.Where(b => b.Price >= minPrice && b.Price <= maxPrice);

    /// <summary>
    /// Gets seeded alert subscriptions for a user.
    /// </summary>
    public IEnumerable<AlertSubscription> GetSeededAlertsForUser(int userId) =>
        _seededAlerts.Where(a => a.UserId == userId);

    /// <summary>
    /// Gets seeded saved searches for a user.
    /// </summary>
    public IEnumerable<SavedSearch> GetSeededSearchesForUser(int userId) =>
        _seededSearches.Where(s => s.UserId == userId);

    /// <summary>
    /// Gets seeded favorites for a user.
    /// </summary>
    public IEnumerable<UserFavorite> GetSeededFavoritesForUser(int userId) =>
        _seededFavorites.Where(f => f.UserId == userId);

    /// <summary>
    /// Gets seeded scraper runs for a scraper configuration.
    /// </summary>
    public IEnumerable<ScraperRun> GetSeededRunsForScraper(int scraperConfigId) =>
        _seededScraperRuns.Where(r => r.ScraperConfigurationId == scraperConfigId);

    /// <summary>
    /// Gets seeded activity logs for a scraper run.
    /// </summary>
    public IEnumerable<ScraperActivityLog> GetSeededLogsForRun(int runId) =>
        _seededActivityLogs.Where(l => l.ScraperRunId == runId);

    /// <summary>
    /// Clears all rows from every entity type in the given DbContext using row-level RemoveRange.
    /// This avoids EnsureDeletedAsync/EnsureCreatedAsync which corrupt the InMemory provider's
    /// internal key tracking, causing "An item with the same key has already been added" errors
    /// when re-seeding entities with explicit IDs across test resets.
    /// </summary>
    private static async Task ClearAllEntitiesAsync(DbContext context)
    {
        context.ChangeTracker.Clear();

        foreach (var entityType in context.Model.GetEntityTypes())
        {
            // Skip owned types - they are managed by their owner entity
            if (entityType.IsOwned())
                continue;

            // Skip shared-type entity types (e.g. Dictionary<string, object> used for join tables)
            // These cannot be accessed via the generic Set<T>() method
            if (entityType.HasSharedClrType)
                continue;

            var clrType = entityType.ClrType;
            // Use the generic Set<T>() method via reflection to get the DbSet
            var setMethod = typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!
                .MakeGenericMethod(clrType);
            var dbSet = setMethod.Invoke(context, null);

            // DbSet<T> implements IEnumerable (non-generic), so cast and materialize
            if (dbSet is System.Collections.IEnumerable enumerable)
            {
                var entities = enumerable.Cast<object>().ToList();
                if (entities.Count > 0)
                {
                    context.RemoveRange(entities);
                }
            }
        }

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Entities may have already been removed by a concurrent reset.
            // Detach all tracked entries and continue - re-seeding will create fresh data.
            context.ChangeTracker.Clear();
        }
        context.ChangeTracker.Clear();
    }

    #endregion

    #region External Stack Mode (E2E_USE_EXTERNAL_STACK=1)

    /// <summary>
    /// JsonSerializerOptions configured for the test-fixtures wire
    /// contract.
    ///
    /// The backend (Program.cs) registers a plain
    /// <see cref="JsonStringEnumConverter"/> globally — no naming
    /// policy — so enum values land on the wire as PascalCase
    /// ("Default", "SearchTesting"). The receiver matches that with a
    /// converter that has no naming policy and accepts integer
    /// fallbacks for forward-compat. <c>PropertyNameCaseInsensitive</c>
    /// covers any future server-side rename without breaking the
    /// fixture.
    /// </summary>
    private static readonly JsonSerializerOptions s_fixturesJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: true) },
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// External-stack reset call. Hits
    /// <c>POST /api/admin/test-fixtures/reset?scenario={scenario}</c>
    /// on the running backend container, deserializes the snapshot,
    /// and returns it. Surface errors verbosely — a 403 here means
    /// the gate is down and the test infrastructure is misconfigured;
    /// silent failure would mask that as a flaky test.
    /// </summary>
    private async Task<E2ESeedSnapshot> ResetExternalAsync(E2ESeedScenario scenario)
    {
        var client = EnsureFixturesClient();
        var url = $"/api/admin/test-fixtures/reset?scenario={scenario}";
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        using var resp = await client.SendAsync(req);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"E2E external reset failed: HTTP {(int)resp.StatusCode} from {client.BaseAddress}{url}\n" +
                $"Response body: {body}\n" +
                "Common causes: " +
                "(1) backend container not running (./scripts/e2e-stack.sh up). " +
                "(2) ASPNETCORE_ENVIRONMENT not in {Testing, E2E} on backend. " +
                "(3) TestFixtures:Enabled missing/false in backend config. " +
                "(4) X-API-Key mismatch with PythonScraperService:ApiKey.");
        }

        var snapshot = await resp.Content.ReadFromJsonAsync<E2ESeedSnapshot>(s_fixturesJsonOptions);
        return snapshot ?? throw new InvalidOperationException(
            $"E2E external reset returned 200 but body did not deserialize to E2ESeedSnapshot.");
    }

    #endregion
}

/// <summary>
/// Predefined test data scenarios for E2E testing.
/// </summary>
public enum TestDataScenario
{
    /// <summary>
    /// Basic set: 10 boats, 3 users.
    /// </summary>
    BasicSet,

    /// <summary>
    /// Search testing: 50 boats with varied attributes.
    /// </summary>
    SearchTesting,

    /// <summary>
    /// Comparison testing: 5 similar boats.
    /// </summary>
    ComparisonTesting,

    /// <summary>
    /// Alert testing: Boats with price history.
    /// </summary>
    AlertTesting,

    /// <summary>
    /// Premium features: Pro user with smart alerts and many saved searches.
    /// </summary>
    PremiumFeatures
}

using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;
using SailNexus.Tests.E2E.Configuration;
using Xunit;

namespace SailNexus.Tests.E2E.Fixtures;

/// <summary>
/// Manages Playwright browser lifecycle for E2E tests.
/// Shared across all tests in a feature file via xUnit class fixture.
/// </summary>
public class PlaywrightFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private readonly E2EConfiguration _config;
    private readonly string _artifactsPath;
    private readonly SemaphoreSlim _browserLock = new(1, 1);
    public IBrowser Browser => _browser ?? throw new InvalidOperationException("Browser not initialized. Call InitializeAsync first.");
    public E2EConfiguration Config => _config;
    public string ArtifactsPath => _artifactsPath;

    /// <summary>
    /// Force the next <see cref="GetHealthyBrowserAsync"/> call to relaunch
    /// the browser process even if <see cref="IBrowser.IsConnected"/> still
    /// returns true. Called from <see cref="AfterScenario"/> when a scenario
    /// ends in TestError — IsConnected stays nominally true when Firefox's
    /// content process wedges silently, so we can't rely on it alone.
    /// Resetting on every TestError gives the next scenario a fresh process.
    /// </summary>
    public void MarkBrowserInvalid()
    {
        _browserInvalid = true;
    }
    private bool _browserInvalid;

    private static void ReapStalePlaywrightFirefoxes()
    {
        try
        {
            using var pkill = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "/usr/bin/pkill",
                    Arguments = "-9 -f ms-playwright/firefox-",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };
            pkill.Start();
            pkill.WaitForExit(2000);
        }
        catch
        {
            // pkill not available or failed — nothing to do; the new
            // browser launch will succeed unless we OOM, in which case
            // the operator already has a bigger problem.
        }
    }

    /// <summary>
    /// Returns a live <see cref="IBrowser"/> handle, recreating the underlying
    /// Firefox/Chromium process if the previous one died (Playwright's
    /// <c>Disconnected</c> path or a silent crash). Without this, a feature
    /// with N scenarios that drives the browser for many minutes can leak
    /// into a state where Firefox is dead but our handle still looks valid;
    /// the next NewContextAsync / Page.ReloadAsync then hangs forever
    /// waiting for a response that never comes, blowing the suite-wide
    /// watchdog. Cheap probe — <c>IsConnected</c> is a flag check.
    /// </summary>
    public async Task<IBrowser> GetHealthyBrowserAsync()
    {
        if (!_browserInvalid && _browser is { IsConnected: true }) return _browser;

        await _browserLock.WaitAsync();
        try
        {
            if (!_browserInvalid && _browser is { IsConnected: true }) return _browser;
            // Old browser is dead OR was forcibly invalidated. Drop the
            // reference and re-launch. Wrap CloseAsync in a wall-clock
            // cap because a wedged Firefox can make even Close hang.
            if (_browser is not null)
            {
                try
                {
                    await Task.WhenAny(_browser.CloseAsync(), Task.Delay(5000));
                }
                catch { /* already gone */ }
                _browser = null;
                // Belt-and-suspenders: a Playwright Browser.CloseAsync
                // that hangs past our 5s cap leaves the Firefox process
                // alive forever. Across many invalidations these zombies
                // pile up (3+ GB each) and eventually OOM-kill new
                // launches. Force-reap any ms-playwright firefox
                // processes by name. Safe because nothing else on the
                // host runs Playwright's bundled Firefox bin path.
                ReapStalePlaywrightFirefoxes();
            }
            await LaunchBrowserAsync();
            _browserInvalid = false;
            return _browser!;
        }
        finally
        {
            _browserLock.Release();
        }
    }

    /// <summary>
    /// The default frontend URL from config. Individual features may override this
    /// via the baseUrl parameter on CreateContextAsync.
    /// </summary>
    public string FrontendUrl => _config.FrontendUrl;

    public PlaywrightFixture()
    {
        _config = LoadConfiguration();
        _artifactsPath = GetArtifactsPath();
    }

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        await LaunchBrowserAsync();
    }

    private async Task LaunchBrowserAsync()
    {
        if (_playwright is null)
            throw new InvalidOperationException("Playwright not initialized");

        var launchOptions = new BrowserTypeLaunchOptions
        {
            Headless = GetHeadlessMode(),
            SlowMo = _config.SlowMo
        };

        // E2E_BROWSER env var wins over config so CI can pin firefox
        // without editing committed json. Falls back to config, then chromium.
        var browser = (Environment.GetEnvironmentVariable("E2E_BROWSER")
                       ?? _config.Browser
                       ?? "chromium").ToLowerInvariant();

        if (browser == "firefox")
        {
            // Firefox doesn't honor Playwright's context-level Permissions
            // array (that's Chromium-only). Clipboard access is gated by
            // about:config prefs, set via FirefoxUserPrefs at launch.
            // Without these, navigator.clipboard.writeText() throws and
            // the share-button → clipboard-copy fallback breaks.
            launchOptions.FirefoxUserPrefs = new Dictionary<string, object>
            {
                ["dom.events.asyncClipboard.read"] = true,
                ["dom.events.asyncClipboard.clipboardItem"] = true,
                ["dom.events.testing.asyncClipboard"] = true,
                ["permissions.default.desktop-notification"] = 1,
            };
        }

        _browser = browser switch
        {
            "firefox" => await _playwright.Firefox.LaunchAsync(launchOptions),
            "webkit" => await _playwright.Webkit.LaunchAsync(launchOptions),
            _ => await _playwright.Chromium.LaunchAsync(launchOptions)
        };
    }

    public async Task DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }

    /// <summary>
    /// Creates a new browser context with optional video recording and tracing
    /// </summary>
    public async Task<IBrowserContext> CreateContextAsync(string? testName = null, string? baseUrl = null)
    {
        // Acquire the healthy browser FIRST. The contextOptions builder
        // below reads Browser.BrowserType.Name to gate Chromium-only
        // permissions, and that property throws if _browser is null
        // (which happens transiently while GetHealthyBrowserAsync is
        // closing the previous instance and launching a new one).
        var browser = await GetHealthyBrowserAsync();

        var contextOptions = new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize
            {
                Width = _config.Viewport.Width,
                Height = _config.Viewport.Height
            },
            IgnoreHTTPSErrors = true,
            BaseURL = baseUrl ?? FrontendUrl,
            // No BypassCSP. The browser enforces the same Content-Security-Policy
            // a real user's browser would. The strict CSP header from
            // Infrastructure/SecurityHeadersMiddleware permits the SvelteKit
            // inline bootstrap via SHA-256 hashes (computed at backend startup
            // by IInlineScriptHashProvider), so the SPA boots correctly under
            // CSP enforcement. Any future inline-script regression both breaks
            // production and fails tests immediately.
            // The "clipboard-read"/"clipboard-write" permission names are
            // Chromium-specific. Firefox/WebKit reject them with "Unknown
            // permission" at NewContextAsync. Firefox clipboard is enabled
            // via FirefoxUserPrefs at browser launch instead (see
            // InitializeAsync). Ask the live browser rather than tracking
            // a separate config flag.
            Permissions = browser.BrowserType.Name == "chromium"
                ? new[] { "clipboard-read", "clipboard-write" }
                : null
        };

        // Enable video recording if configured
        if (_config.VideoRecording && !string.IsNullOrEmpty(testName))
        {
            var videosDir = Path.Combine(_artifactsPath, "videos");
            Directory.CreateDirectory(videosDir);
            contextOptions.RecordVideoDir = videosDir;
            contextOptions.RecordVideoSize = new RecordVideoSize
            {
                Width = _config.Viewport.Width,
                Height = _config.Viewport.Height
            };
        }

        // browser already acquired at top via GetHealthyBrowserAsync.
        var context = await browser.NewContextAsync(contextOptions);
        // Cap every Playwright action at 90s. Without this, a hung locator-wait
        // can stall a single scenario for 5+ minutes on Firefox. 90s leaves
        // headroom for real LLM-backed endpoints (Qwen3.5-9B CPU inference is
        // 3-10s per call; a dashboard may fire 6 in parallel) while still
        // failing fast on stuck UI waits.
        context.SetDefaultTimeout(90_000);
        context.SetDefaultNavigationTimeout(90_000);

        // Enable tracing if configured
        if (_config.TracingEnabled)
        {
            await context.Tracing.StartAsync(new TracingStartOptions
            {
                Screenshots = true,
                Snapshots = true,
                Sources = true
            });
        }

        return context;
    }

    /// <summary>
    /// Stops tracing. When <paramref name="testFailed"/> is false the trace is
    /// discarded (Playwright's `retain-on-failure` semantics) to keep
    /// Tests/bin/*/TestResults from growing unbounded — each successful trace
    /// was ~3.5 MB and the directory hit ~95 GB before we noticed.
    /// </summary>
    public async Task StopTracingAsync(IBrowserContext context, string testName, bool testFailed)
    {
        if (!_config.TracingEnabled) return;

        if (!testFailed)
        {
            // Stop without a path so Playwright drops the buffered events.
            await context.Tracing.StopAsync(new TracingStopOptions());
            return;
        }

        var tracesDir = Path.Combine(_artifactsPath, "traces");
        Directory.CreateDirectory(tracesDir);
        var tracePath = Path.Combine(tracesDir, $"{SanitizeFileName(testName)}.zip");

        await context.Tracing.StopAsync(new TracingStopOptions
        {
            Path = tracePath
        });
    }

    /// <summary>
    /// Captures a screenshot for the given page
    /// </summary>
    public async Task<string> CaptureScreenshotAsync(IPage page, string testName, string? suffix = null)
    {
        var screenshotsDir = Path.Combine(_artifactsPath, "screenshots");
        Directory.CreateDirectory(screenshotsDir);

        var fileName = string.IsNullOrEmpty(suffix)
            ? $"{SanitizeFileName(testName)}.png"
            : $"{SanitizeFileName(testName)}_{suffix}.png";

        var screenshotPath = Path.Combine(screenshotsDir, fileName);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = screenshotPath,
            FullPage = true
        });

        return screenshotPath;
    }

    private static E2EConfiguration LoadConfiguration()
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var isCI = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"));

        var configFileName = isCI ? "appsettings.e2e.ci.json" : "appsettings.e2e.json";

        var configPath = FindConfigurationFile(configFileName);

        if (configPath == null)
        {
            // Return default configuration if file not found
            return new E2EConfiguration();
        }

        var configuration = new ConfigurationBuilder()
            .AddJsonFile(configPath, optional: true)
            .AddEnvironmentVariables("E2E_")
            .Build();

        var config = new E2EConfiguration();
        configuration.GetSection(E2EConfiguration.SectionName).Bind(config);

        return config;
    }

    private static string? FindConfigurationFile(string fileName)
    {
        var currentDir = Directory.GetCurrentDirectory();
        var dir = new DirectoryInfo(currentDir);

        while (dir != null)
        {
            var configPath = Path.Combine(dir.FullName, "Tests", "E2E", "Configuration", fileName);
            if (File.Exists(configPath))
            {
                return configPath;
            }

            configPath = Path.Combine(dir.FullName, fileName);
            if (File.Exists(configPath))
            {
                return configPath;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private bool GetHeadlessMode()
    {
        // Allow override via environment variable
        var headlessEnv = Environment.GetEnvironmentVariable("E2E_HEADLESS");
        if (!string.IsNullOrEmpty(headlessEnv))
        {
            return headlessEnv.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        return _config.Headless;
    }

    private static string GetArtifactsPath()
    {
        var basePath = Environment.GetEnvironmentVariable("E2E_ARTIFACTS_PATH");

        if (string.IsNullOrEmpty(basePath))
        {
            var currentDir = Directory.GetCurrentDirectory();
            var dir = new DirectoryInfo(currentDir);

            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SailNexus.csproj")))
            {
                dir = dir.Parent;
            }

            basePath = dir != null
                ? Path.Combine(dir.FullName, "TestResults", "E2E")
                : Path.Combine(currentDir, "TestResults", "E2E");
        }

        var timestampedPath = Path.Combine(basePath, DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss"));
        Directory.CreateDirectory(timestampedPath);

        return timestampedPath;
    }

    private static string SanitizeFileName(string name)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());
        return sanitized.Length > 100 ? sanitized[..100] : sanitized;
    }
}

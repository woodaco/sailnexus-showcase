using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using SailNexus.Services.Notifications;
using SailNexus.Services.Scrapers;
using SailNexus.Services.Users;
using SailNexus.DTOs.Notifications;
using SailNexus.Tests.Integration.Mocks;
using System.IdentityModel.Tokens.Jwt;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

// Expose the internal ConfigureFactory(...) overload to the E2E test
// project so it can construct a fully-configured factory without exposing
// a second public constructor that would break xUnit IClassFixture
// resolution in the Unit project.
[assembly: InternalsVisibleTo("SailNexus.Tests.E2E")]

namespace SailNexus.Tests.Integration.Fixtures;

/// <summary>
/// Test-specific WebApplicationFactory that provides isolated testing environment.
/// This factory handles:
/// 1. Missing wwwroot/dist directory (common CI issue)
/// 2. In-memory database for isolation
/// 3. Mocked external services (Python, Local LLM, Redis)
/// 4. Test authentication bypass option
/// 5. Optional real Kestrel port binding for E2E tests
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    // Disable configuration file watching globally for all test factories.
    // Each factory instance re-enters Program.Main() which calls
    // WebApplication.CreateBuilder(args); by default that adds every
    // appsettings*.json source with reloadOnChange=true, and each source
    // allocates an inotify instance on Linux. Running enough integration
    // tests in a single process blows past /proc/sys/fs/inotify/max_user_instances
    // (usually 1024) and every subsequent test fails with "The configured
    // user limit (1024) on the number of inotify instances has been
    // reached." Turning reload off at the framework level fixes this
    // without touching production Program.cs.
    static TestWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");

        // Push the test configuration as process environment variables BEFORE
        // any factory builds. We used to do this through
        // builder.ConfigureAppConfiguration(...) inside ConfigureWebHost, but
        // WebApplicationBuilder runs the IHostBuilder-adapter callbacks
        // against a transient bootstrap ConfigurationManager that is
        // disposed before the real ConfigurationManager is built. The lambda
        // captured a now-disposed manager and every test class fixture's
        // first CreateClient() call blew up with
        // ObjectDisposedException: ConfigurationManager during
        // HostApplicationBuilder.Build → ApplyChanges → AddProvider.
        //
        // Setting env vars in a static ctor sidesteps the IHostBuilder
        // adapter entirely — WebApplication.CreateBuilder picks them up via
        // its built-in environment-variable provider when CreateBuilder()
        // first runs, and there is no per-factory builder mutation.
        // Process env precedence ensures these win over appsettings*.json
        // and lose to anything the test runner already exported (so
        // PythonScraperService__BaseUrl from the integration-test command
        // line still wins, which is what we want).
        ApplyTestEnvironmentDefaults();
    }

    private static void ApplyTestEnvironmentDefaults()
    {
        foreach (var kvp in StaticTestConfiguration())
        {
            if (kvp.Value is null) continue;
            // Don't clobber env vars the harness already set.
            var envKey = kvp.Key.Replace(":", "__");
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(envKey)))
            {
                Environment.SetEnvironmentVariable(envKey, kvp.Value);
            }
        }
    }

    // Process-wide guard against concurrent wwwroot/dist copies. When parallel
    // test collections each instantiate a factory they all race to copy the
    // same frontend/build tree into wwwroot/dist, which crashes with
    // "The process cannot access the file ... because it is being used by
    // another process." Only the first factory in the process copies; the
    // rest wait and re-use the result.
    private static readonly object _wwwrootCopyLock = new();
    private static bool _wwwrootCopied;

    private readonly string _databaseName;
    private readonly bool _useRealDatabase;
    private readonly bool _mockExternalServices;
    private readonly bool _useRealKestrelPort;
    private IHost? _kestrelHost;

    /// <summary>
    /// When using real Kestrel port mode, this contains the base URL (e.g. http://127.0.0.1:54321).
    /// Null when using default TestServer mode.
    /// </summary>
    public string? RealBaseUrl { get; private set; }

    /// <summary>
    /// Parameterless constructor required by xUnit IClassFixture. xUnit
    /// rejects a fixture type with more than one public ctor and does not
    /// bind default parameter values, so this is the only public ctor.
    /// Uses in-memory DB + mocked externals + TestServer mode defaults.
    /// </summary>
    public TestWebApplicationFactory()
    {
        _databaseName = $"TestDb_{Guid.NewGuid():N}";
        _useRealDatabase = false;
        _mockExternalServices = true;
        _useRealKestrelPort = false;
    }

    /// <summary>
    /// Internal ctor for tests that need non-default settings (currently
    /// only the E2E project, which constructs the factory manually rather
    /// than through IClassFixture). Visible via InternalsVisibleTo above.
    /// </summary>
    internal TestWebApplicationFactory(
        string? databaseName,
        bool useRealDatabase = false,
        bool mockExternalServices = true,
        bool useRealKestrelPort = false)
    {
        _databaseName = databaseName ?? $"TestDb_{Guid.NewGuid():N}";
        _useRealDatabase = useRealDatabase;
        _mockExternalServices = mockExternalServices;
        _useRealKestrelPort = useRealKestrelPort;
    }

    /// <summary>
    /// Access to the test service provider for resolving services in tests
    /// </summary>
    public IServiceProvider TestServices => Services;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Set test environment
        builder.UseEnvironment("Testing");

        // Get project root directory
        var projectDir = GetProjectDirectory();
        builder.UseContentRoot(projectDir);

        // Ensure wwwroot/dist exists to prevent StaticFileMiddleware errors
        EnsureWwwrootDistExists(projectDir);

        // Test configuration values are seeded as environment variables in
        // the static constructor (see ApplyTestEnvironmentDefaults). We
        // intentionally do NOT register a ConfigureAppConfiguration
        // callback here — under WebApplicationBuilder, IHostBuilder-style
        // app-config callbacks execute through the BootstrapHostBuilder's
        // ConfigurationManager which is disposed before the real
        // builder.Build() completes, so any AddInMemoryCollection /
        // Sources.Clear runs against a disposed manager and throws
        // ObjectDisposedException. Routing through the env-var provider,
        // which WebApplication.CreateBuilder always installs eagerly, has
        // identical precedence to AddInMemoryCollection-as-last-source
        // without ever touching the IHostBuilder adapter.

        builder.ConfigureTestServices(services =>
        {
            // Override IConfiguration with one that layers our test values on
            // top of whatever the host built (appsettings.Testing.json, the
            // .env file via SecretsConfiguration, and process env vars).
            // Doing this in ConfigureTestServices — instead of going through
            // builder.ConfigureAppConfiguration — avoids the
            // HostApplicationBuilder.HostBuilderAdapter.ApplyChanges code
            // path that disposes its ConfigurationManager after the
            // BootstrapHostBuilder phase and then re-invokes our callback
            // against the disposed instance, surfacing as
            // ObjectDisposedException during every fixture's first
            // CreateClient(). We also need this layer because the .env
            // file's PYTHON_SCRAPER_API_KEY / SigningSecret values are
            // pulled into PythonScraperService:* by
            // SecretsConfiguration.ApplyDerivedConfiguration, which would
            // otherwise win over process env vars and break every test
            // that signs a request with the canonical test API key.
            ReplaceConfigurationWithTestOverrides(services);

            // Remove real database contexts
            RemoveService<DbContextOptions<SailboatNexusContext>>(services);
            RemoveService<DbContextOptions<IdentityContext>>(services);

            if (_useRealDatabase)
            {
                ConfigureRealDatabase(services);
            }
            else
            {
                ConfigureInMemoryDatabase(services);
            }

            if (_mockExternalServices)
            {
                ConfigureMockedServices(services);
            }

            // Configure test authentication
            ConfigureTestAuthentication(services);

            // Configure test logging
            ConfigureTestLogging(services);

            // Disable hosted services that depend on external infrastructure
            DisableHostedServices(services);

            // Register the SignalRTestTriggerController assembly as an application part
            // so that the /api/test/trigger-* endpoints are discoverable by MVC routing.
            // This controller lives in the test assembly and provides endpoints for
            // SignalRTestHelper to trigger SignalR events during E2E tests.
            services.AddControllers()
                .AddApplicationPart(typeof(SailNexus.Tests.Integration.Helpers.SignalRTestTriggerController).Assembly);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // Always create the TestServer host that WAF needs for Services/CreateClient.
        // If _useRealKestrelPort is true, the real Kestrel host will be started separately
        // via StartKestrelHost() AFTER the parent factory is fully initialized.
        // This avoids a static state conflict in HostFactoryResolver that prevents the
        // nested factory's CreateHost from being called when initialized during the parent's
        // CreateHost (nested Program.Main() re-entry via WebApplicationFactory).
        return base.CreateHost(builder);
    }

    /// <summary>
    /// Starts a real Kestrel host on a TCP port for Playwright E2E tests.
    /// Uses a reverse proxy approach: creates a minimal Kestrel server that forwards
    /// all HTTP requests to the internal TestServer via its HttpMessageHandler.
    /// WebSocket connections are proxied using the TestServer's WebSocketClient for
    /// bidirectional relay, enabling SignalR hub connections from external clients.
    /// MUST be called AFTER the parent factory is fully initialized (i.e. after Services is accessed).
    /// </summary>
    public void StartKestrelHost()
    {
        if (!_useRealKestrelPort)
            throw new InvalidOperationException("Factory not configured for real Kestrel port");

        // Allocate a port
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        RealBaseUrl = $"http://127.0.0.1:{port}";
        Console.WriteLine($"[E2E-Kestrel] Starting reverse proxy on port {port}...");

        // Get the TestServer's message handler for in-process HTTP forwarding
        var testHandler = Server.CreateHandler();
        var testClient = new HttpClient(testHandler) { BaseAddress = new Uri("http://localhost") };

        // Get the TestServer's WebSocket client for in-process WebSocket forwarding
        var testWebSocketClient = Server.CreateWebSocketClient();

        // Build a minimal Kestrel host that proxies all requests to the TestServer
        _kestrelHost = Host.CreateDefaultBuilder()
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseUrls($"http://127.0.0.1:{port}");
                webBuilder.Configure(app =>
                {
                    // Enable WebSocket support on the Kestrel proxy so it can accept
                    // WebSocket upgrade requests from external SignalR clients
                    app.UseWebSockets(new WebSocketOptions
                    {
                        KeepAliveInterval = TimeSpan.FromSeconds(30)
                    });

                    app.Run(async context =>
                    {
                        if (context.WebSockets.IsWebSocketRequest)
                        {
                            await ProxyWebSocketToTestServer(context, testWebSocketClient);
                        }
                        else
                        {
                            await ProxyRequestToTestServer(context, testClient);
                        }
                    });
                });
            })
            .Build();

        _kestrelHost.Start();
        Console.WriteLine($"[E2E-Kestrel] Reverse proxy started at {RealBaseUrl} (WebSocket support enabled)");
    }

    /// <summary>
    /// Proxies a WebSocket connection from the external Kestrel server to the internal TestServer.
    /// Accepts the WebSocket on the Kestrel side, connects to the TestServer's WebSocket endpoint,
    /// and relays messages bidirectionally between them.
    /// </summary>
    private static async Task ProxyWebSocketToTestServer(HttpContext context, WebSocketClient testWebSocketClient)
    {
        // Build the TestServer WebSocket URI from the incoming request path and query string
        var wsUri = new UriBuilder("ws", "localhost")
        {
            Path = context.Request.Path,
            Query = context.Request.QueryString.ToString()
        }.Uri;

        WebSocket? serverSocket = null;
        WebSocket? clientSocket = null;

        try
        {
            // Connect to the TestServer's WebSocket endpoint
            serverSocket = await testWebSocketClient.ConnectAsync(wsUri, CancellationToken.None);

            // Accept the WebSocket from the external client (SignalR client)
            clientSocket = await context.WebSockets.AcceptWebSocketAsync();

            Console.WriteLine($"[E2E-WebSocket] Proxying WebSocket: {context.Request.Path}");

            // Relay messages bidirectionally until one side closes
            await RelayWebSocketMessages(clientSocket, serverSocket);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[E2E-WebSocket] WebSocket proxy error for {context.Request.Path}: {ex.Message}");

            // Try to close both sides gracefully
            try
            {
                if (clientSocket?.State == WebSocketState.Open)
                    await clientSocket.CloseAsync(WebSocketCloseStatus.InternalServerError, "Proxy error", CancellationToken.None);
            }
            catch { /* Ignore close errors */ }

            try
            {
                if (serverSocket?.State == WebSocketState.Open)
                    await serverSocket.CloseAsync(WebSocketCloseStatus.InternalServerError, "Proxy error", CancellationToken.None);
            }
            catch { /* Ignore close errors */ }
        }
        finally
        {
            clientSocket?.Dispose();
            serverSocket?.Dispose();
        }
    }

    /// <summary>
    /// Relays WebSocket messages bidirectionally between two WebSocket connections.
    /// Runs two tasks in parallel: one forwarding client-to-server messages, and one
    /// forwarding server-to-client messages. Stops when either side closes the connection.
    /// </summary>
    private static async Task RelayWebSocketMessages(WebSocket clientSocket, WebSocket serverSocket)
    {
        using var cts = new CancellationTokenSource();

        // Forward client -> server
        var clientToServer = Task.Run(async () =>
        {
            var buffer = new byte[4096];
            try
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    var result = await clientSocket.ReceiveAsync(
                        new ArraySegment<byte>(buffer), cts.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (serverSocket.State == WebSocketState.Open)
                        {
                            await serverSocket.CloseAsync(
                                result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                                result.CloseStatusDescription ?? "",
                                CancellationToken.None);
                        }
                        break;
                    }

                    if (serverSocket.State == WebSocketState.Open)
                    {
                        await serverSocket.SendAsync(
                            new ArraySegment<byte>(buffer, 0, result.Count),
                            result.MessageType,
                            result.EndOfMessage,
                            cts.Token);
                    }
                    else
                    {
                        break;
                    }
                }
            }
            catch (WebSocketException) { /* Connection closed */ }
            catch (OperationCanceledException) { /* Cancelled */ }
            finally
            {
                cts.Cancel();
            }
        });

        // Forward server -> client
        var serverToClient = Task.Run(async () =>
        {
            var buffer = new byte[4096];
            try
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    var result = await serverSocket.ReceiveAsync(
                        new ArraySegment<byte>(buffer), cts.Token);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (clientSocket.State == WebSocketState.Open)
                        {
                            await clientSocket.CloseAsync(
                                result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                                result.CloseStatusDescription ?? "",
                                CancellationToken.None);
                        }
                        break;
                    }

                    if (clientSocket.State == WebSocketState.Open)
                    {
                        await clientSocket.SendAsync(
                            new ArraySegment<byte>(buffer, 0, result.Count),
                            result.MessageType,
                            result.EndOfMessage,
                            cts.Token);
                    }
                    else
                    {
                        break;
                    }
                }
            }
            catch (WebSocketException) { /* Connection closed */ }
            catch (OperationCanceledException) { /* Cancelled */ }
            finally
            {
                cts.Cancel();
            }
        });

        // Wait for both directions to complete
        await Task.WhenAll(clientToServer, serverToClient);
    }

    private static async Task ProxyRequestToTestServer(HttpContext context, HttpClient testClient)
    {
        var request = new HttpRequestMessage
        {
            Method = new HttpMethod(context.Request.Method),
            RequestUri = new Uri($"http://localhost{context.Request.Path}{context.Request.QueryString}")
        };

        // Copy request headers
        foreach (var header in context.Request.Headers)
        {
            if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
            {
                request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
            }
        }

        // Copy request body for methods that have one
        if (context.Request.ContentLength > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding"))
        {
            var bodyStream = new MemoryStream();
            await context.Request.Body.CopyToAsync(bodyStream);
            bodyStream.Position = 0;
            request.Content = new StreamContent(bodyStream);

            // Copy content headers
            if (context.Request.ContentType != null)
                request.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(context.Request.ContentType);
            if (context.Request.ContentLength.HasValue)
                request.Content.Headers.ContentLength = context.Request.ContentLength;
        }

        using var response = await testClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

        // Copy response status
        context.Response.StatusCode = (int)response.StatusCode;

        // Copy response headers
        foreach (var header in response.Headers)
        {
            context.Response.Headers[header.Key] = header.Value.ToArray();
        }
        foreach (var header in response.Content.Headers)
        {
            context.Response.Headers[header.Key] = header.Value.ToArray();
        }
        // Remove transfer-encoding since we're writing the body directly
        context.Response.Headers.Remove("transfer-encoding");

        // Copy response body
        await response.Content.CopyToAsync(context.Response.Body);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kestrelHost?.StopAsync().GetAwaiter().GetResult();
            _kestrelHost?.Dispose();
        }
        base.Dispose(disposing);
    }

    private static string GetProjectDirectory()
    {
        var currentDir = Directory.GetCurrentDirectory();

        // Walk up to find the project root (where .csproj is)
        var dir = new DirectoryInfo(currentDir);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SailNexus.csproj")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? currentDir;
    }

    private static void EnsureWwwrootDistExists(string projectDir)
    {
        // Fast path: another factory in this process has already copied.
        if (_wwwrootCopied) return;

        lock (_wwwrootCopyLock)
        {
            if (_wwwrootCopied) return;

            var wwwrootDist = Path.Combine(projectDir, "wwwroot", "dist");

            // Try to use the real frontend build output if available
            var frontendBuildDir = Path.Combine(projectDir, "frontend", "build");
            if (Directory.Exists(frontendBuildDir) && File.Exists(Path.Combine(frontendBuildDir, "index.html")))
            {
                // Copy real frontend build to wwwroot/dist
                CopyDirectoryRecursive(frontendBuildDir, wwwrootDist);
                _wwwrootCopied = true;
                return;
            }

            // Fallback: create minimal wwwroot/dist for non-E2E tests that don't need the real frontend
            if (!Directory.Exists(wwwrootDist))
            {
                Directory.CreateDirectory(wwwrootDist);

                var indexPath = Path.Combine(wwwrootDist, "index.html");
                if (!File.Exists(indexPath))
                {
                    File.WriteAllText(indexPath, @"<!DOCTYPE html>
<html>
<head><title>SailNexus Test</title></head>
<body><h1>Test Environment</h1></body>
</html>");
                }
            }

            _wwwrootCopied = true;
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectoryRecursive(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }
    }

    private Dictionary<string, string?> GetTestConfiguration() => StaticTestConfiguration();

    private static Dictionary<string, string?> StaticTestConfiguration()
    {
        return new Dictionary<string, string?>
        {
            // Connection strings - will be overridden by in-memory or real DB config
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost,1433;Database=SailboatNexus_Test;User Id=sa;Password=YOURPASSWORD;TrustServerCertificate=true;",
            ["ConnectionStrings:IdentityConnection"] = "Server=localhost,1433;Database=SailboatNexusAuth_Test;User Id=sa;Password=YOURPASSWORD;TrustServerCertificate=true;",
            ["ConnectionStrings:RedisConnection"] = "localhost:6379,abortConnect=false",

            // JWT Configuration for tests
            ["Jwt:Key"] = "TestJwtSecretKeyThatIsAtLeast32CharactersLongForHmacSha256",
            ["Jwt:Issuer"] = "SailNexus.Test",
            ["Jwt:Audience"] = "SailNexus.Test.Users",
            ["Jwt:ExpiryMinutes"] = "60",

            // Python Scraper Service (mocked)
            ["PythonScraperService:BaseUrl"] = "http://localhost:8001",
            ["PythonScraperService:ApiKey"] = "test-api-key-for-integration-tests",
            ["PythonScraperService:SigningSecret"] = "test-signing-secret-for-integration-tests-that-is-long-enough",
            ["PythonScraperService:TimeoutSeconds"] = "30",

            // External services (mocked/disabled)
            ["SendGrid:ApiKey"] = "test-sendgrid-api-key",
            ["Twilio:AccountSid"] = "test-twilio-sid",
            ["Twilio:AuthToken"] = "test-twilio-token",

            // Llm Configuration (mocked)
            ["Llm:BaseUrl"] = LlmDefaults.LocalLlmUrl,
            ["Llm:Model"] = "test-model",
            ["LLMSettings:MaxTokens"] = "4096",
            ["LLMSettings:Temperature"] = "0.3",
            ["LLMSettings:Timeout"] = "30000",

            // Managed-LLM container identity for the integration stack, so a
            // test-host reconciler on the shared Docker daemon can never
            // adopt or prune the dev stack's ("sailnexus") llama-servers.
            ["ManagedLlm:ComposeProjectLabel"] = "sailnexus-test",

            // App Configuration
            ["AppBaseUrl"] = "http://localhost",
            ["App:BaseUrl"] = "http://localhost",
            ["DefaultAdmin:Email"] = "admin@test.com",
            ["DefaultAdmin:Password"] = "TestAdminPassword123!",

            // Azure Storage (mocked)
            ["AzureStorage:ConnectionString"] = "UseDevelopmentStorage=true",
            ["AzureStorage:ContainerName"] = "test-container",

            // Other API Keys
            ["Amadeus:ApiKey"] = "test-amadeus-key",
            ["Booking:ApiKey"] = "test-booking-key",
            ["ExchangeRate:ApiKey"] = "test-exchange-key",
            ["GoogleMaps:ApiKey"] = "test-gmaps-key",

            // Rate Limiting (disabled for tests)
            ["RateLimiting:EnableRateLimiting"] = "false",
            ["RateLimiting:GeneralLimit"] = "10000",
            ["RateLimiting:AuthenticatedLimit"] = "10000",
            // RequestValidationMiddleware uses MaxRequests/WindowSeconds from RateLimitingSettings
            ["RateLimiting:MaxRequests"] = "1000000",
            ["RateLimiting:WindowSeconds"] = "1",

            // API Security Middleware rate limiting + DDoS (disabled for tests)
            ["Security:ApiSecurity:EnableRateLimiting"] = "false",
            ["Security:ApiSecurity:EnableDdosProtection"] = "false",

            // Service Discovery (disabled)
            ["ServiceDiscovery:EnableConsul"] = "false",

            // Frontend URL
            ["FRONTEND_URL"] = "http://localhost:3456",
            ["BACKEND_BASE_URL"] = "http://localhost:5000"
        };
    }

    private void ConfigureInMemoryDatabase(IServiceCollection services)
    {
        services.AddDbContext<SailboatNexusContext>(options =>
        {
            options.UseInMemoryDatabase(_databaseName);
            // The in-memory provider ignores transactions and, by default, throws
            // rather than warns about it — every store that wraps consume+issue in a
            // transaction would fail here for a reason that has nothing to do with
            // what the test asserts. Same suppression the unit tests apply.
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning));
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        });

        services.AddDbContext<IdentityContext>(options =>
        {
            options.UseInMemoryDatabase($"{_databaseName}_Identity");
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning));
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        });
    }

    private void ConfigureRealDatabase(IServiceCollection services)
    {
        // MARS intentionally disabled here to match production/dev connection strings.
        // Tests that need nested enumeration should materialize with ToListAsync().
        services.AddDbContext<SailboatNexusContext>(options =>
        {
            options.UseSqlServer($"Server=localhost,1433;Database={_databaseName};User Id=sa;Password=YOURPASSWORD;TrustServerCertificate=true");
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        }, ServiceLifetime.Scoped);

        services.AddDbContext<IdentityContext>(options =>
        {
            options.UseSqlServer($"Server=localhost,1433;Database={_databaseName}_Identity;User Id=sa;Password=YOURPASSWORD;TrustServerCertificate=true");
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        }, ServiceLifetime.Scoped);
    }

    private void ConfigureMockedServices(IServiceCollection services)
    {
        // Remove and replace Python scraper services (T-0688 Wave D — six
        // narrow interfaces replaced the IPythonScraperService god). The
        // MockPythonScraperService implements all six; register as a single
        // singleton instance so tests that wire it via DI resolve the same
        // mock no matter which narrow interface they request.
        RemoveService<IPythonScraperHealthService>(services);
        RemoveService<IPythonScraperOpsService>(services);
        RemoveService<IPythonScraperWorkerService>(services);
        RemoveService<IPythonScraperWorkerAdminService>(services);
        RemoveService<IPythonScraperCrawl4AiSessionService>(services);
        RemoveService<IPythonScraperBoatScrapingService>(services);
        services.AddSingleton<MockPythonScraperService>();
        services.AddSingleton<IPythonScraperHealthService>(sp => sp.GetRequiredService<MockPythonScraperService>());
        services.AddSingleton<IPythonScraperOpsService>(sp => sp.GetRequiredService<MockPythonScraperService>());
        services.AddSingleton<IPythonScraperWorkerService>(sp => sp.GetRequiredService<MockPythonScraperService>());
        services.AddSingleton<IPythonScraperWorkerAdminService>(sp => sp.GetRequiredService<MockPythonScraperService>());
        services.AddSingleton<IPythonScraperCrawl4AiSessionService>(sp => sp.GetRequiredService<MockPythonScraperService>());
        services.AddSingleton<IPythonScraperBoatScrapingService>(sp => sp.GetRequiredService<MockPythonScraperService>());

        // Remove and replace notification services
        RemoveService<IEmailService>(services);
        services.AddSingleton<IEmailService, MockEmailService>();

        RemoveService<ISmsService>(services);
        services.AddSingleton<ISmsService, MockSmsService>();

        // Mock the carved-out ITransactionalEmailService (the narrow surviving
        // slice of the deleted NotificationService god object). User-facing
        // alerts flow through the AlertMatcher/Dispatcher pipeline, which is
        // exercised by dedicated integration tests rather than this mock.
        RemoveService<ITransactionalEmailService>(services);
        services.AddSingleton<ITransactionalEmailService, MockTransactionalEmailService>();

        // Mock cache service (replace Redis)
        RemoveService<ICacheService>(services);
        services.AddSingleton<ICacheService, MockCacheService>();

        // Mock database configuration provider to avoid unnecessary in-memory DB queries
        // and provide permissive defaults that won't throttle or restrict test operations
        RemoveService<IDatabaseConfigurationProvider>(services);
        var mockConfigProvider = new Moq.Mock<IDatabaseConfigurationProvider>();

        // SignalR configuration: permissive limits to avoid connection rejections and throttling in tests
        var testSignalRConfig = new SignalRConfiguration
        {
            MaxConnectionsPerUser = 100,
            MaxAdminConnections = 100,
            ConnectionActivityTimeoutMinutes = 60,
            ScraperHubMaxMessagesPerMinute = 100000,
            PriceUpdateThrottleSeconds = 0,
            ScraperStatusThrottleSeconds = 0,
            RecommendationCacheMinutes = 0,
            SignificantPriceChangeThreshold = 0m,
            PriceUpdateCircuitBreakerThreshold = 10000,
            PriceUpdateCircuitBreakerTimeoutMinutes = 1,
            MaxIdempotencyKeys = 100000,
            IdempotencyKeyTtlMinutes = 60,
            IdempotencyKeyCleanupMinutes = 60
        };
        mockConfigProvider.Setup(p => p.GetSignalRConfigurationAsync())
            .Returns(Task.FromResult(testSignalRConfig));

        // All other configuration methods return default instances (sensible defaults)
        mockConfigProvider.Setup(p => p.GetLlmConfigurationAsync())
            .Returns(Task.FromResult(new LlmConfiguration()));
        mockConfigProvider.Setup(p => p.GetServiceUrlConfigurationAsync())
            .Returns(Task.FromResult(new ServiceUrlConfiguration()));
        mockConfigProvider.Setup(p => p.GetScraperServiceConfigurationAsync())
            .Returns(Task.FromResult(new ScraperServiceConfiguration()));
        mockConfigProvider.Setup(p => p.GetImageProcessingConfigurationAsync())
            .Returns(Task.FromResult(ImageProcessingConfiguration.CreateDefault()));
        mockConfigProvider.Setup(p => p.GetQualityThresholdsConfigurationAsync())
            .Returns(Task.FromResult(new QualityThresholdsConfiguration()));
        mockConfigProvider.Setup(p => p.GetResilienceConfigurationAsync())
            .Returns(Task.FromResult(new SailNexus.Models.Configuration.ResilienceConfiguration()));
        mockConfigProvider.Setup(p => p.GetJobExecutionConfigurationAsync())
            .Returns(Task.FromResult(new JobExecutionConfiguration()));
        mockConfigProvider.Setup(p => p.GetMarketAnalysisConfigurationAsync())
            .Returns(Task.FromResult(new MarketAnalysisConfiguration()));
        mockConfigProvider.Setup(p => p.GetCacheConfigurationAsync())
            .Returns(Task.FromResult(new CacheConfiguration()));
        mockConfigProvider.Setup(p => p.GetAlertPollingConfigurationAsync())
            .Returns(Task.FromResult(new AlertPollingConfiguration()));
        mockConfigProvider.Setup(p => p.GetAuthenticationConfigurationAsync())
            .Returns(Task.FromResult(new AuthenticationConfiguration()));
        mockConfigProvider.Setup(p => p.GetExternalServiceConfigurationAsync())
            .Returns(Task.FromResult(new ExternalServiceConfiguration()));
        mockConfigProvider.Setup(p => p.GetScrapingBehaviorConfigurationAsync())
            .Returns(Task.FromResult(new ScrapingBehaviorConfiguration()));
        services.AddSingleton(mockConfigProvider.Object);

        // Remove Redis-based services (SignalR backplane, distributed cache)
        // to prevent connection errors when Redis isn't available in tests
        var redisDescriptors = services
            .Where(d => (d.ServiceType.FullName?.Contains("StackExchange") == true) ||
                        (d.ImplementationType?.FullName?.Contains("StackExchange") == true) ||
                        (d.ImplementationType?.FullName?.Contains("Redis") == true) ||
                        (d.ImplementationFactory?.Method.DeclaringType?.FullName?.Contains("Redis") == true))
            .ToList();
        foreach (var descriptor in redisDescriptors)
        {
            services.Remove(descriptor);
        }

        // Also remove any IDistributedCache registrations left over from Redis removal,
        // then register in-memory distributed cache as replacement
        var distributedCacheDescriptors = services
            .Where(d => d.ServiceType == typeof(Microsoft.Extensions.Caching.Distributed.IDistributedCache))
            .ToList();
        foreach (var descriptor in distributedCacheDescriptors)
        {
            services.Remove(descriptor);
        }
        services.AddDistributedMemoryCache();

        // Mock service discovery
        RemoveService<IServiceDiscoveryService>(services);
        services.AddSingleton<IServiceDiscoveryService, MockServiceDiscoveryService>();

        // Mock IConnectionMultiplexer so services like HeartbeatMonitorService
        // that take a direct IConnectionMultiplexer dependency don't crash during resolution
        RemoveService<StackExchange.Redis.IConnectionMultiplexer>(services);
        var mockRedis = new Moq.Mock<StackExchange.Redis.IConnectionMultiplexer>();
        services.AddSingleton(mockRedis.Object);

        // Mock rate limiting service (depends on IConnectionMultiplexer/Redis)
        RemoveService<IRateLimitingService>(services);
        var allowResult = Task.FromResult(new RateLimitResult { IsAllowed = true, Limit = 10000, Remaining = 9999 });
        var mockRateLimiter = new Moq.Mock<IRateLimitingService>();
        mockRateLimiter.Setup(r => r.CheckRateLimitAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<RateLimitRule>(), Moq.It.IsAny<CancellationToken>()))
            .Returns(allowResult);
        mockRateLimiter.Setup(r => r.CheckUserRateLimitAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<CancellationToken>()))
            .Returns(allowResult);
        mockRateLimiter.Setup(r => r.CheckIpRateLimitAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<CancellationToken>()))
            .Returns(allowResult);
        mockRateLimiter.Setup(r => r.CheckApiKeyRateLimitAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<string>(), Moq.It.IsAny<CancellationToken>()))
            .Returns(allowResult);
        mockRateLimiter.Setup(r => r.CheckGlobalRateLimitAsync(Moq.It.IsAny<string>(), Moq.It.IsAny<CancellationToken>()))
            .Returns(allowResult);
        services.AddSingleton(mockRateLimiter.Object);

        // Mock subscription services (depend on Stripe keys which aren't available in tests).
        // T-0688: the old ISubscriptionService god-interface was split into 5 narrow services;
        // we mock each interface independently. SubscriptionController takes all five plus
        // IPaymentService; admin/billing controllers each take a subset.
        RemoveService<ISubscriptionPlanService>(services);
        RemoveService<ISubscriptionLifecycleService>(services);
        RemoveService<ISubscriptionCheckoutService>(services);
        RemoveService<IBillingAndUsageService>(services);
        RemoveService<IStripeWebhookHandler>(services);
        RemoveService<ISubscriptionStripeContext>(services);

        var mockPlans = new Moq.Mock<ISubscriptionPlanService>();
        var mockLifecycle = new Moq.Mock<ISubscriptionLifecycleService>();
        var mockCheckout = new Moq.Mock<ISubscriptionCheckoutService>();
        var mockBillingUsage = new Moq.Mock<IBillingAndUsageService>();
        var mockWebhook = new Moq.Mock<IStripeWebhookHandler>();
        var mockStripeContext = new Moq.Mock<ISubscriptionStripeContext>();

        // Mutable subscription status for cancel flow testing
        var subscriptionStatus = "active";
        var cancelAtPeriodEnd = false;

        // Realistic plan data matching frontend defaultPlans and E2E test expectations.
        // IMPORTANT: These MUST match the defaultPlans in frontend/src/routes/pricing/+page.svelte
        // because E2E pricing tests assert on specific features, prices, and plan names.
        var testPlans = new List<SubscriptionPlanDto>
        {
            new SubscriptionPlanDto
            {
                Id = "free",
                Name = "Free",
                Description = "Get started with basic features",
                Price = 0,
                Currency = "USD",
                Interval = "month",
                Features = new List<string> { "Browse ALL listings", "5 saved favorites", "1 price alert", "Basic search filters", "Email support" },
                MaxFavorites = 5,
                MaxAlerts = 1,
                MaxSavedSearches = 1,
                IsPopular = false,
                TrialPeriodDays = 0,
                SetupFee = 0
            },
            new SubscriptionPlanDto
            {
                Id = "pro",
                Name = "Pro",
                Description = "For serious boat hunters",
                Price = 29,
                Currency = "USD",
                Interval = "month",
                Features = new List<string> { "AI-powered recommendations", "Market intelligence", "Price predictions", "SMS notifications", "Unlimited alerts", "Unlimited saved searches", "Advanced filters" },
                MaxFavorites = -1,
                MaxAlerts = -1,
                MaxSavedSearches = -1,
                IsPopular = true,
                CanUseAI = true,
                CanUseSMS = true,
                CanExportCSV = true,
                TrialPeriodDays = 14,
                SetupFee = 0
            },
            new SubscriptionPlanDto
            {
                Id = "enterprise",
                Name = "Enterprise",
                Description = "For dealers and professionals",
                Price = 99,
                Currency = "USD",
                Interval = "month",
                Features = new List<string> { "Everything in Pro", "API access", "Custom scrapers", "Bulk export", "Priority support", "Custom integrations", "Dedicated account manager" },
                MaxFavorites = -1,
                MaxAlerts = -1,
                MaxSavedSearches = -1,
                IsPopular = false,
                CanUseAI = true,
                CanUseSMS = true,
                CanExportCSV = true,
                CanExportExcelPdf = true,
                CanCreateScrapers = true,
                CanAccessAPI = true,
                TrialPeriodDays = 30,
                SetupFee = 0
            }
        };

        // Plans / GetPlanFeatures live on ISubscriptionPlanService now.
        mockPlans.Setup(s => s.GetAvailablePlansAsync())
            .Returns(Task.FromResult(testPlans));
        mockPlans.Setup(s => s.GetPlanFeatures(Moq.It.IsAny<string>()))
            .Returns((string planId) =>
                testPlans.FirstOrDefault(p => p.Id == planId)?.Features?.ToList()
                ?? new List<string>());

        // Lifecycle: return a Pro subscription for authenticated users (mutable status).
        mockLifecycle.Setup(s => s.GetUserSubscriptionAsync(Moq.It.IsAny<int>()))
            .Returns(() => Task.FromResult<SubscriptionDto?>(new SubscriptionDto
            {
                Id = "sub_test_123",
                PlanId = "pro",
                Status = subscriptionStatus,
                CurrentPeriodStart = DateTime.UtcNow.AddDays(-15),
                CurrentPeriodEnd = DateTime.UtcNow.AddDays(15),
                Amount = 29,
                Currency = "USD",
                IsActive = subscriptionStatus == "active",
                CancelAtPeriodEnd = cancelAtPeriodEnd
            }));

        // Subscribe returns success with subscription data — DTO wrapper lives on
        // IBillingAndUsageService.
        mockBillingUsage.Setup(s => s.SubscribeUserAsync(Moq.It.IsAny<int>(), Moq.It.IsAny<SubscribeRequestDto>()))
            .Returns((int userId, SubscribeRequestDto req) => Task.FromResult(new SubscriptionResultDto
            {
                Success = true,
                SubscriptionId = "sub_test_new",
                Subscription = new SubscriptionDto
                {
                    Id = "sub_test_new",
                    PlanId = req.PlanId,
                    Status = "active",
                    CurrentPeriodStart = DateTime.UtcNow,
                    CurrentPeriodEnd = DateTime.UtcNow.AddMonths(1),
                    Amount = req.PlanId == "enterprise" ? 99 : 29,
                    Currency = "USD",
                    IsActive = true,
                    CancelAtPeriodEnd = false
                }
            }));

        // Cancel updates mutable status to "cancelling".
        mockBillingUsage.Setup(s => s.CancelSubscriptionAsync(Moq.It.IsAny<int>(), Moq.It.IsAny<CancelSubscriptionRequestDto>()))
            .Returns((int userId, CancelSubscriptionRequestDto req) =>
            {
                subscriptionStatus = "cancelling";
                cancelAtPeriodEnd = true;
                return Task.FromResult(new CancellationResultDto
                {
                    Success = true,
                    CancellationDate = DateTime.UtcNow,
                    ServiceEndDate = DateTime.UtcNow.AddDays(15),
                    AccessUntilPeriodEnd = true,
                    CancellationReason = req.Reason ?? ""
                });
            });

        mockBillingUsage.Setup(s => s.GetBillingHistoryAsync(Moq.It.IsAny<int>()))
            .Returns(Task.FromResult(new List<BillingHistoryDto>()));
        mockBillingUsage.Setup(s => s.GetBillingHistoryAsync(Moq.It.IsAny<int>(), Moq.It.IsAny<int>(), Moq.It.IsAny<int>()))
            .Returns(Task.FromResult(new List<BillingHistoryDto>()));
        mockBillingUsage.Setup(s => s.GetUsageStatisticsAsync(Moq.It.IsAny<int>()))
            .Returns(Task.FromResult(new UsageStatisticsDto()));
        mockBillingUsage.Setup(s => s.GetUpcomingBillingAsync(Moq.It.IsAny<int>()))
            .Returns(Task.FromResult(new UpcomingBillingDto()));

        // Stripe context is mostly inert in tests — return the empty-defaults shape
        // (not configured) so any service that does happen to receive it short-circuits
        // to the free-tier fallback paths instead of throwing.
        mockStripeContext.SetupGet(s => s.IsStripeConfigured).Returns(false);
        mockStripeContext.SetupGet(s => s.StripeWebhookSecret).Returns(string.Empty);
        mockStripeContext.SetupGet(s => s.CacheTimeout).Returns(TimeSpan.FromMinutes(15));

        services.AddSingleton(mockPlans.Object);
        services.AddSingleton(mockLifecycle.Object);
        services.AddSingleton(mockCheckout.Object);
        services.AddSingleton(mockBillingUsage.Object);
        services.AddSingleton(mockWebhook.Object);
        services.AddSingleton(mockStripeContext.Object);
    }

    private void ConfigureTestAuthentication(IServiceCollection services)
    {
        // Remove existing JWT bearer configuration and add test authentication
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = "TestScheme";
            options.DefaultChallengeScheme = "TestScheme";
        })
        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", options => { });
    }

    private void ConfigureTestLogging(IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
            builder.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
            builder.AddFilter("SailNexus", LogLevel.Information);
        });
    }

    private void DisableHostedServices(IServiceCollection services)
    {
        // Remove ALL application-level hosted services to prevent them from running in tests.
        // Background services that access databases, external APIs, or network resources will
        // crash the test host if left running (in .NET 6+, unhandled BackgroundService exceptions
        // stop the host by default via BackgroundServiceExceptionBehavior.StopHost).
        var hostedServices = services
            .Where(s => s.ServiceType == typeof(IHostedService))
            .ToList();

        foreach (var service in hostedServices)
        {
            var typeName = service.ImplementationType?.FullName ??
                           service.ImplementationFactory?.Method.DeclaringType?.FullName ?? "";

            // Remove all SailNexus application services and Hangfire services.
            // Keep framework services (GenericWebHostService = Kestrel server).
            if (typeName.Contains("SailNexus") || typeName.Contains("Hangfire"))
            {
                services.Remove(service);
            }
        }

        // Also remove ALL Hangfire infrastructure services (storage, filters, etc.)
        // to prevent SQL Server connection attempts during service resolution.
        var hangfireDescriptors = services
            .Where(d => (d.ServiceType.FullName?.Contains("Hangfire") == true) ||
                        (d.ImplementationType?.FullName?.Contains("Hangfire") == true) ||
                        (d.ImplementationFactory?.Method.DeclaringType?.FullName?.Contains("Hangfire") == true))
            .ToList();

        foreach (var descriptor in hangfireDescriptors)
        {
            services.Remove(descriptor);
        }

        // Re-register minimal mocks for Hangfire services that are DI-injected by other services
        services.AddSingleton<Hangfire.IBackgroundJobClient>(sp =>
            new Moq.Mock<Hangfire.IBackgroundJobClient>().Object);
        services.AddSingleton<Hangfire.IRecurringJobManager>(sp =>
            new Moq.Mock<Hangfire.IRecurringJobManager>().Object);
    }

    private void ReplaceConfigurationWithTestOverrides(IServiceCollection services)
    {
        // Pull whatever IConfiguration the host builder produced so we keep
        // its providers (appsettings.json + appsettings.Testing.json + env
        // vars + .env-derived secrets), then layer our test dictionary on
        // top so its values win for keys we set. This is the equivalent of
        // calling AddInMemoryCollection as the last source — but performed
        // through DI on a fully-built ConfigurationManager rather than
        // through the broken IHostBuilder adapter callback.
        var existingDescriptor = services
            .FirstOrDefault(d => d.ServiceType == typeof(IConfiguration));
        var existing = existingDescriptor?.ImplementationInstance as IConfiguration
            ?? services.BuildServiceProvider().GetService<IConfiguration>();

        var overlay = new ConfigurationBuilder();
        if (existing is not null)
        {
            overlay.AddConfiguration(existing);
        }
        overlay.AddInMemoryCollection(GetTestConfiguration());
        var merged = overlay.Build();

        RemoveService<IConfiguration>(services);
        services.AddSingleton<IConfiguration>(merged);
    }

    private static void RemoveService<T>(IServiceCollection services)
    {
        var descriptors = services.Where(d => d.ServiceType == typeof(T)).ToList();
        foreach (var descriptor in descriptors)
        {
            services.Remove(descriptor);
        }
    }

    /// <summary>
    /// Creates a client with authentication headers for the specified user
    /// </summary>
    public HttpClient CreateAuthenticatedClient(string userId = "test-user-id", string email = "test@test.com", string[] roles = null!)
    {
        var client = CreateClient();
        var token = GenerateTestJwtToken(userId, email, roles ?? new[] { "User" });
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        // CsrfProtectionMiddleware double-submit: state-changing requests must carry
        // the XSRF-TOKEN cookie and echo it in X-XSRF-TOKEN, exactly as the SPA does.
        // The middleware re-issues an existing cookie with the same value, so the
        // pair stays consistent for the life of the client.
        var csrf = CsrfDoubleSubmit.GenerateToken();
        client.DefaultRequestHeaders.Add("Cookie", $"XSRF-TOKEN={csrf}");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf);
        return client;
    }

    /// <summary>
    /// Creates a client with admin authentication
    /// </summary>
    public HttpClient CreateAdminClient()
    {
        return CreateAuthenticatedClient("admin-user-id", "admin@test.com", new[] { "Admin", "SuperAdmin" });
    }

    private string GenerateTestJwtToken(string userId, string email, string[] roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("TestJwtSecretKeyThatIsAtLeast32CharactersLongForHmacSha256"));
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
            issuer: "SailNexus.Test",
            audience: "SailNexus.Test.Users",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Seeds the database with test data
    /// </summary>
    public async Task SeedTestDataAsync()
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

        await context.Database.EnsureCreatedAsync();
        await identityContext.Database.EnsureCreatedAsync();

        // The two principals CreateAuthenticatedClient/CreateAdminClient mint by
        // default. UserService.GetOrCreateUserAsync resolves a bearer subject
        // through the Identity store, so a controller that touches the user
        // 500s on a principal that only exists in the JWT.
        await EnsureIdentityUserAsync("test-user-id", "test@test.com");
        await EnsureIdentityUserAsync("admin-user-id", "admin@test.com");
    }

    /// <summary>
    /// Idempotently seeds an Identity user for a bearer subject a test signs as.
    /// Tests that authenticate as a custom userId call this from InitializeAsync.
    /// </summary>
    public async Task EnsureIdentityUserAsync(string userId, string? email = null)
    {
        using var scope = Services.CreateScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var users = identityContext.Set<SailNexus.Models.Auth.ApplicationUser>();
        if (await users.AnyAsync(u => u.Id == userId)) return;

        email ??= $"{userId}@test.local";
        users.Add(new SailNexus.Models.Auth.ApplicationUser
        {
            Id = userId,
            UserName = email,
            Email = email,
            NormalizedUserName = email.ToUpperInvariant(),
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true,
        });
        await identityContext.SaveChangesAsync();
    }
}

/// <summary>
/// Test authentication handler that validates JWT tokens from both the Authorization header
/// and the access_token query parameter (used by SignalR WebSocket connections).
/// </summary>
public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = null;

        // Check for Authorization header first
        if (Request.Headers.ContainsKey("Authorization"))
        {
            var authHeader = Request.Headers["Authorization"].ToString();
            if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = authHeader.Substring("Bearer ".Length).Trim();
            }
        }

        // If no Authorization header, check for access_token query parameter.
        // SignalR WebSocket connections cannot send custom headers after the initial
        // HTTP upgrade handshake, so the JWT token is passed as a query parameter.
        // The SignalR client library (HubConnectionBuilder.WithUrl) sets this automatically
        // via the AccessTokenProvider option.
        if (string.IsNullOrEmpty(token))
        {
            var accessToken = Request.Query["access_token"].FirstOrDefault();
            if (!string.IsNullOrEmpty(accessToken))
            {
                token = accessToken;
            }
        }

        if (string.IsNullOrEmpty(token))
        {
            // Cooperate with controllers that authenticate Python-scraper
            // callbacks via X-API-Key (PolicyNames.ApiKeyScheme). The
            // controllers typically have a class-level [Authorize] with no
            // explicit scheme — under TestScheme-as-default that filter
            // would normally reject the request because no JWT is present,
            // even though the method-level [Authorize(AuthenticationSchemes
            // = ApiKeyScheme)] would otherwise let the request through. By
            // honoring the X-API-Key header here we produce an
            // authenticated principal with the same roles the production
            // ApiKeyAuthenticationHandler emits, so both filters see an
            // authenticated user and the request reaches the action.
            var providedApiKey = Request.Headers["X-API-Key"].FirstOrDefault();
            if (!string.IsNullOrEmpty(providedApiKey))
            {
                var expectedApiKey = Context.RequestServices
                    .GetRequiredService<IConfiguration>()["PythonScraperService:ApiKey"];
                if (!string.IsNullOrEmpty(expectedApiKey) &&
                    string.Equals(providedApiKey, expectedApiKey, StringComparison.Ordinal))
                {
                    var apiClaims = new[]
                    {
                        new Claim(ClaimTypes.Name, "PythonScraperService"),
                        new Claim(ClaimTypes.Role, "Service"),
                        new Claim(ClaimTypes.Role, "Admin"),
                        new Claim(ClaimTypes.Role, "SuperAdmin"),
                        new Claim("auth_method", "api_key")
                    };
                    var apiIdentity = new ClaimsIdentity(apiClaims, Scheme.Name);
                    var apiPrincipal = new ClaimsPrincipal(apiIdentity);
                    var apiTicket = new AuthenticationTicket(apiPrincipal, Scheme.Name);
                    return Task.FromResult(AuthenticateResult.Success(apiTicket));
                }
            }
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("TestJwtSecretKeyThatIsAtLeast32CharactersLongForHmacSha256"));

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "SailNexus.Test",
                ValidAudience = "SailNexus.Test.Users",
                IssuerSigningKey = key,
                ClockSkew = TimeSpan.FromMinutes(5)
            };

            var principal = handler.ValidateToken(token, validationParameters, out _);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
        catch (Exception)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid token"));
        }
    }
}

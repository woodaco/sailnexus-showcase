using System.Security.Cryptography;
using FluentValidation;
using Hangfire;
using Hangfire.Storage;
using SailNexus.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Prometheus;
using SailNexus.Data;
using SailNexus.Extensions;
using SailNexus.Infrastructure;
using SailNexus.Middleware;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Services;
using SailNexus.Services.Configuration;
using Serilog;
using StackExchange.Redis;
using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using SailNexus.Services.Users;

var builder = WebApplication.CreateBuilder(args);

// Serilog is configured from appsettings.json; wiring it here is required for
// {@LogEntry} destructuring to work across every ILogger call site.
builder.Host.UseSerilog((ctx, services, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithEnvironmentName());

// Kestrel bootstrap limits. The bake-in defaults match the values used
// historically (100 MiB body, 5 min request-headers timeout, 10 min keep-
// alive); each is overridable via a documented env var. Numeric/bool env
// vars go through EnvVarStrict so a malformed value (typo, stray quote,
// blank string) logs a clear warning and falls back to the documented
// default instead of silently becoming zero (the old int.TryParse silent-
// fallback bug class).
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    // SAILNEXUS_KESTREL_MAX_BODY_BYTES — max request body in bytes (default 100 MiB).
    serverOptions.Limits.MaxRequestBodySize =
        EnvVarStrict.GetLong("SAILNEXUS_KESTREL_MAX_BODY_BYTES", 104857600L);
    // SAILNEXUS_KESTREL_MAX_REQUEST_LINE_BYTES — max request-line in bytes (default 8 KiB).
    serverOptions.Limits.MaxRequestLineSize =
        EnvVarStrict.GetInt("SAILNEXUS_KESTREL_MAX_REQUEST_LINE_BYTES", 8192);
    // SAILNEXUS_KESTREL_MAX_HEADERS_BYTES — total request headers size (default 32 KiB).
    serverOptions.Limits.MaxRequestHeadersTotalSize =
        EnvVarStrict.GetInt("SAILNEXUS_KESTREL_MAX_HEADERS_BYTES", 32768);
    // Long timeouts accommodate fire-and-forget scraper callbacks.
    // SAILNEXUS_KESTREL_REQUEST_HEADERS_TIMEOUT_SECONDS — default 5 min (300 s).
    serverOptions.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(
        EnvVarStrict.GetInt("SAILNEXUS_KESTREL_REQUEST_HEADERS_TIMEOUT_SECONDS", 300));
    // SAILNEXUS_KESTREL_KEEPALIVE_TIMEOUT_SECONDS — default 10 min (600 s).
    serverOptions.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(
        EnvVarStrict.GetInt("SAILNEXUS_KESTREL_KEEPALIVE_TIMEOUT_SECONDS", 600));
});

// One misbehaving background service (health monitor, reconciler, scraper
// heartbeat, etc.) should not take down the whole host. The .NET default of
// StopHost means any unhandled exception in ExecuteAsync kills the process
// and leaves 7106 in TIME_WAIT, blocking the next `dotnet run` for 30–60s.
// Log the failure and keep the rest of the app running instead.
builder.Services.Configure<HostOptions>(options =>
{
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});

// Without ForwardedHeaders, UseHttpsRedirection loops behind Cloudflare Tunnel / nginx.
// In production the cloudflared sidecar lives on a Docker bridge (172.16.0.0/12), so
// the default trusted-proxy list (127.0.0.1 only) causes X-Forwarded-For to be dropped
// and every request appears to come from the sidecar's IP — breaking per-IP rate limits,
// audit logging, and geo anomaly detection. Trust the standard private RFC1918 ranges
// that Docker allocates from.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
    {
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    }
    else
    {
        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("10.0.0.0"), 8));
        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("172.16.0.0"), 12));
        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("192.168.0.0"), 16));
        options.ForwardLimit = 2;
    }
});

SecretsConfiguration.ConfigureSecrets(builder);

builder.Services.AddSingleton<Program.IMigrationReadySignal, Program.MigrationReadySignal>();
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddValidatorsFromAssemblyContaining<SailNexus.Validators.Python.SemanticAnalysisWriteRequestValidator>();
builder.Services.AddHttpClient();
builder.Services.AddSecurityServices(builder.Configuration);
builder.Services.AddCsrfProtectionServices(builder.Configuration, builder.Environment);

// E2E test-fixtures seeder + controller. No-op in Production /
// Development; FATAL if Production tries to enable. See
// E2ETestFixturesExtensions.AddE2ETestFixtures for the gate logic.
builder.Services.AddE2ETestFixtures(builder.Configuration, builder.Environment);

// RFC 7807 ProblemDetails: consistent error shape on every 4xx/5xx with traceId.
builder.Services.AddProblemDetails(opts =>
{
    opts.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
        ctx.ProblemDetails.Instance ??= ctx.HttpContext.Request.Path;
    };
});
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.WriteIndented = true;
        options.JsonSerializerOptions.MaxDepth = 32;
        options.JsonSerializerOptions.DefaultBufferSize = 16 * 1024;
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        // SQL Server loses DateTimeKind.Utc; force UTC "Z" suffix on every DateTime.
        options.JsonSerializerOptions.Converters.Add(new SailNexus.Infrastructure.UtcDateTimeConverter());
        options.JsonSerializerOptions.Converters.Add(new SailNexus.Infrastructure.NullableUtcDateTimeConverter());
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy(PolicyNames.SvelteFrontend, policy =>
    {
        var allowedOrigins = new List<string>();

        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        {
            var frontendUrl = builder.Configuration[ConfigurationKeys.FrontendUrl] ?? "http://localhost:3456";
            var backendUrl = builder.Configuration[ConfigurationKeys.BackendBaseUrl] ?? "https://localhost:7106";

            allowedOrigins.AddRange(new[]
            {
                "http://localhost:5173",
                "http://localhost:4173",
                "http://localhost:3000",
                "http://localhost:3001",
                "http://localhost:3002",
                frontendUrl,
                backendUrl
            });
        }

        var productionOrigins = builder.Configuration.GetSection(ConfigurationKeys.CorsAllowedOrigins).Get<string[]>();
        if (productionOrigins != null)
        {
            allowedOrigins.AddRange(productionOrigins);
        }

        // Always allow App:BaseUrl so same-origin deployments work.
        var appBaseUrl = builder.Configuration[ConfigurationKeys.AppBaseUrl];
        if (!string.IsNullOrEmpty(appBaseUrl) && !allowedOrigins.Contains(appBaseUrl))
        {
            allowedOrigins.Add(appBaseUrl);
        }

        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        {
            // Flexible origin check for Docker networks and dynamic Vite ports.
            policy.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrEmpty(origin)) return false;

                try
                {
                    var uri = new Uri(origin);
                    var host = uri.Host;

                    return host == "localhost" ||
                           host == "127.0.0.1" ||
                           host.StartsWith("172.") ||
                           host.StartsWith("192.168.") ||
                           host.StartsWith("10.") ||
                           allowedOrigins.Contains(origin);
                }
                catch
                {
                    return false;
                }
            });
        }
        else
        {
            policy.WithOrigins(allowedOrigins.ToArray());
        }

        policy.WithMethods("GET", "POST", "PUT", "DELETE", "PATCH", "OPTIONS")
              .AllowAnyHeader()
              .AllowCredentials()
              .SetPreflightMaxAge(TimeSpan.FromMinutes(5));
    });
});

if (!builder.Environment.IsEnvironment("Testing"))
{
    // Register an IDbContextFactory<SailboatNexusContext> so parallel workloads
    // (e.g. AnalyticsController.GetAnalyticsSummary fanning out with Task.WhenAll)
    // can each create their own context. Pair it with a scoped direct-inject
    // registration so existing constructor-injected consumers keep working.
    builder.Services.AddSingleton<SailNexus.Services.Users.SubscriptionUsageInvalidationInterceptor>();
    builder.Services.AddPooledDbContextFactory<SailboatNexusContext>((sp, options) =>
    {
        options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"), sqlOptions =>
        {
            sqlOptions.CommandTimeout(30);
            sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
        });

        // Drops per-user usage counts from the subscription cache whenever a
        // save touches favorites / alerts / saved searches.
        options.AddInterceptors(sp.GetRequiredService<SailNexus.Services.Users.SubscriptionUsageInvalidationInterceptor>());

        options.EnableSensitiveDataLogging(builder.Environment.IsDevelopment());
        options.EnableDetailedErrors(builder.Environment.IsDevelopment());
        options.EnableServiceProviderCaching();
    });
    builder.Services.AddScoped<SailboatNexusContext>(sp =>
        sp.GetRequiredService<IDbContextFactory<SailboatNexusContext>>().CreateDbContext());

    builder.Services.AddPooledDbContextFactory<IdentityContext>(options =>
    {
        options.UseSqlServer(builder.Configuration.GetConnectionString("IdentityConnection"), sqlOptions =>
        {
            sqlOptions.CommandTimeout(15);
            sqlOptions.EnableRetryOnFailure(maxRetryCount: 2, maxRetryDelay: TimeSpan.FromSeconds(3), errorNumbersToAdd: null);
        });

        options.EnableSensitiveDataLogging(builder.Environment.IsDevelopment());
        options.EnableDetailedErrors(builder.Environment.IsDevelopment());
        options.EnableServiceProviderCaching();
    });
    builder.Services.AddScoped<IdentityContext>(sp =>
        sp.GetRequiredService<IDbContextFactory<IdentityContext>>().CreateDbContext());
}

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(30);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<IdentityContext>()
.AddDefaultTokenProviders();

// HSTS: 365 days, includeSubdomains, preload-eligible. Only emitted in non-Development
// (UseHsts is gated below) but configured unconditionally so the values are deterministic.
builder.Services.AddHsts(options =>
{
    options.Preload = true;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(365);
});

// Site-wide cookie policy defaults applied by UseCookiePolicy. Individual cookies
// (Identity application cookie, JWT auth_token cookie set in AuthController, anti-forgery
// cookie configured in SecurityServiceCollectionExtensions) align with these values.
// SameSite=Lax (not Strict): the OAuth redirect from Google/Apple back to /signin-google
// or /signin-apple is a top-level cross-site GET that Strict drops, breaking login.
// SameAsRequest in Development AND in any test environment (E2E stack runs
// on http://localhost:7108 — Always would block every state-changing request
// because the antiforgery middleware rejects HTTP under SecurePolicy=Always
// with "AntiforgeryOptions.Cookie.SecurePolicy = Always, but the current
// request is not an SSL request"). Production stays Always.
var cookieSecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsAnyTestEnvironment()
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;

builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.MinimumSameSitePolicy = SameSiteMode.Lax;
    options.HttpOnly = HttpOnlyPolicy.Always;
    options.Secure = cookieSecurePolicy;
});

// ASP.NET Identity application cookie (used by external OAuth challenge/callback flow).
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});

// External (OAuth correlation/nonce) cookies. These are short-lived and must allow the
// cross-site redirect back from the IdP — Lax is the tightest setting that still works.
builder.Services.ConfigureExternalCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddProductionSecurityPolicies(builder.Configuration);
}

var jwtKey = builder.Configuration[ConfigurationKeys.JwtKey] ?? throw new InvalidOperationException("JWT Key not configured");
var jwtIssuer = builder.Configuration[ConfigurationKeys.JwtIssuer] ?? "SailNexus";
var jwtAudience = builder.Configuration[ConfigurationKeys.JwtAudience] ?? "SailNexusUsers";

var authBuilder = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
});
authBuilder
.AddScheme<ApiKeyAuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(PolicyNames.ApiKeyScheme, options => { })
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
    };

    // Requests that cannot carry an Authorization header (SignalR hub
    // connections, the full-page OAuth link challenge) hand their JWT over
    // another way; JwtRequestTokenResolver scopes each fallback to its path.
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var token = SailNexus.Infrastructure.JwtRequestTokenResolver.Resolve(context.Request);
            if (token is not null)
            {
                context.Token = token;
            }

            return Task.CompletedTask;
        },
        // W2-3 / S18: server-side access-token revocation. Two checks (the
        // token's session id, the per-user cutoff), both run on every
        // authenticated request. Cheap (Redis EXISTS / GET
        // on indexed keys) and fail-closed if Redis is unreachable.
        OnTokenValidated = async context =>
        {
            // S14 / FIND-081: an MFA-pending token is proof of the first
            // factor only. It is signed like a session token, so refuse it
            // here or it would open every [Authorize] endpoint before MFA.
            if (SailNexus.Services.Users.JwtTokenService.IsMfaPendingPrincipal(context.Principal))
            {
                context.Fail("MFA-pending token is not a session; complete MFA first.");
                return;
            }

            var sid = SailNexus.Services.Users.SessionClaims.GetSessionId(context.Principal);
            var sub = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                      ?? context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            var iatRaw = context.Principal?.FindFirst(JwtRegisteredClaimNames.Iat)?.Value;

            var store = context.HttpContext.RequestServices.GetRequiredService<IJwtRevocationStore>();

            // S18: logout and session revoke end one session (its refresh
            // family) by id; every access token it minted carries that sid.
            if (sid is { } sessionId && await store.IsSessionRevokedAsync(sessionId, context.HttpContext.RequestAborted))
            {
                context.Fail("Access token's session has been revoked.");
                return;
            }

            if (!string.IsNullOrEmpty(sub) && long.TryParse(iatRaw, out var iatUnix))
            {
                var cutoff = await store.GetUserRevocationCutoffAsync(sub, context.HttpContext.RequestAborted);
                if (cutoff is not null)
                {
                    var cutoffUnix = new DateTimeOffset(cutoff.Value, TimeSpan.Zero).ToUnixTimeSeconds();
                    if (iatUnix <= cutoffUnix)
                    {
                        context.Fail("Access token was issued before this session's revocation cutoff.");
                        return;
                    }
                }
            }

            // S20 / FIND-080: the account behind the token must still be allowed a
            // session (ApplicationUser IsActive / IsDeleted). Cached 60 s per user and
            // dropped by every disable / lock / delete / restore in this process.
            if (!string.IsNullOrEmpty(sub))
            {
                var accountAccess = context.HttpContext.RequestServices.GetRequiredService<SailNexus.Services.Users.IAccountAccessPolicy>();
                var access = await accountAccess.CanSignInAsync(
                    sub, SailNexus.Services.Users.AccountAccessPurpose.ContinueSession, context.HttpContext.RequestAborted);
                if (access != SailNexus.Services.Users.AccountAccess.Allowed)
                {
                    context.Fail("The account is no longer active.");
                    return;
                }
            }
        },
        OnAuthenticationFailed = context =>
        {
            var logger = context.HttpContext.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("JwtBearer");
            logger?.LogWarning(context.Exception, "JWT auth failed for {Path}: {Message}", context.HttpContext.Request.Path, context.Exception.Message);
            return Task.CompletedTask;
        }
    };
});

// Conditionally register Google + Apple OAuth schemes based on DB-driven credentials.
// Safe to run with no config: schemes are simply omitted, and the /api/auth/oauth/providers
// endpoint reports an empty list so the UI hides the OAuth buttons.
using (var bootstrapLoggerFactory = LoggerFactory.Create(lb => lb.AddConsole()))
{
    authBuilder.AddDatabaseBackedOAuthProviders(builder.Services, bootstrapLoggerFactory);
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PolicyNames.AdminAccess, policy =>
        policy.RequireRole(RoleNames.Admin, RoleNames.SuperAdmin));

    options.AddPolicy(PolicyNames.SuperAdminAccess, policy =>
        policy.RequireRole(RoleNames.SuperAdmin));

    options.AddPolicy(PolicyNames.ModeratorAccess, policy =>
        policy.RequireRole(RoleNames.Admin, RoleNames.SuperAdmin, RoleNames.Moderator));

    options.AddPolicy(PolicyNames.ScraperManagement, policy =>
        policy.RequireRole(RoleNames.Admin, RoleNames.SuperAdmin));

    options.AddPolicy(PolicyNames.UserDataAccess, policy =>
        policy.RequireAuthenticatedUser());

    options.AddPolicy(PolicyNames.ApiAccess, policy =>
        policy.RequireAuthenticatedUser());

    options.AddPolicy(PolicyNames.ApiKeyPolicy, policy =>
        policy.RequireAssertion(context =>
        {
            var httpContext = context.Resource as HttpContext;
            if (httpContext == null) return false;

            var apiKey = httpContext.Request.Headers["X-API-Key"].FirstOrDefault();
            var configApiKey = httpContext.RequestServices
                .GetRequiredService<IConfiguration>()["PythonScraperService:ApiKey"];

            if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(configApiKey))
                return false;

            // Hash before comparing — equal-length inputs prevent key-length leakage.
            return CryptographicOperations.FixedTimeEquals(
                SailNexus.Infrastructure.CryptoUtility.ComputeSha256Bytes(apiKey),
                SailNexus.Infrastructure.CryptoUtility.ComputeSha256Bytes(configApiKey));
        }));

    options.AddPolicy(PolicyNames.AdminPolicy, policy => policy.RequireRole(RoleNames.Admin, RoleNames.SuperAdmin));
    options.AddPolicy(PolicyNames.ScraperPolicy, policy => policy.RequireAuthenticatedUser());
    options.AddPolicy(PolicyNames.UserPolicy, policy => policy.RequireAuthenticatedUser());
});

// Add Hangfire for background jobs (skip in Testing - no SQL Server storage available)
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHangfire(configuration => configuration
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseTypeResolver(SailNexus.Infrastructure.Hangfire.HangfireJobTypeRegistry.Resolve)
        // T-0411: HTTP request paths use a 30s SqlServer CommandTimeout on the
        // pooled SailboatNexusContext factory. That timeout is far too tight
        // for batch background jobs (Atlas indexing, deal-quality monitor,
        // market-trend aggregation, demand snapshots) and was triggering
        // AutomaticRetryAttribute retry storms (3 × 30s SQL pressure per
        // failure). The filter raises the per-job DbContext CommandTimeout
        // to JobExecutionConfiguration.DatabaseCommandTimeoutSeconds (default
        // 300s) for the lifetime of the job's DI scope only — HTTP requests
        // keep the conservative 30s default.
        .UseFilter(new SailNexus.Infrastructure.Hangfire.JobDbContextTimeoutFilter())
        .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection"), new Hangfire.SqlServer.SqlServerStorageOptions
        {
            PrepareSchemaIfNecessary = true,
            SchemaName = "HangFire",
            CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
            QueuePollInterval = TimeSpan.FromSeconds(15),
            SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
        }));

    // Single Hangfire server processing every queue used in the codebase.
    // Queue ORDER sets priority — Hangfire's worker pulls the next job from
    // the first queue in this array that has work available, so user-facing
    // and time-sensitive queues come first and slow batch queues come last.
    // Without this, a slow enrichment job head-of-line-blocks alert emails.
    //
    // Scraper/enrichment concurrency is still gated by IScraperConcurrencyGate
    // (SemaphoreSlim in PythonScraperService), not by Hangfire worker count.
    //
    // If a [Queue("...")] attribute references a name not in this list, the
    // job will be enqueued but never dispatched. Keep this synced with
    // grep -rn '\[Queue(' Jobs/ Services/.
    builder.Services.AddHangfireServer(options =>
    {
        options.ServerName = "main-server";
        options.Queues = new[] {
            // Tier 1 — user-facing, latency-sensitive
            "alerts",
            "notifications",
            "default",
            // Tier 2 — interactive scheduling / scraping commands
            "scheduling",
            "geocoding",
            "images",
            // Tier 3 — recurring analytics & recommendations
            "recommendations",
            "analysis",
            "analytics",
            "semantic",
            "aianalysis",
            "learning",
            "monitoring",
            // Tier 4 — slow batch & housekeeping
            "enrichment",
            "maintenance",
            "low-priority",
        };
        options.WorkerCount = Environment.ProcessorCount;
    });
}

var signalRBuilder = builder.Services.AddSignalR(options =>
{
    options.HandshakeTimeout = TimeSpan.FromSeconds(15);
    options.KeepAliveInterval = TimeSpan.FromSeconds(10);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
    options.MaximumReceiveMessageSize = 128 * 1024;
    options.StreamBufferCapacity = 10;
    options.MaximumParallelInvocationsPerClient = 5;
})
.AddJsonProtocol(options =>
{
    options.PayloadSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.PayloadSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.PayloadSerializerOptions.PropertyNameCaseInsensitive = true;
    // Enum-as-string for SignalR payloads — frontend handlers expect
    // "Condition", "Market", etc. for AnalysisComponent rather than 0/1/2/3.
    options.PayloadSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter());
});

if (!builder.Environment.IsEnvironment("Testing"))
{
    signalRBuilder.AddStackExchangeRedis(options =>
    {
        var redisConnectionString = builder.Configuration.GetConnectionString("RedisConnection") ?? "localhost:6379";
        var redisPassword = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
        if (!string.IsNullOrEmpty(redisPassword) && !redisConnectionString.Contains("password=", StringComparison.OrdinalIgnoreCase))
        {
            redisConnectionString = $"{redisConnectionString},password={redisPassword}";
        }
        options.Configuration = ConfigurationOptions.Parse(redisConnectionString);

        options.Configuration.ChannelPrefix = RedisChannel.Literal("SailNexus");
        options.Configuration.DefaultDatabase = 0;
        options.Configuration.AbortOnConnectFail = false;
        options.Configuration.ConnectRetry = 5;
        options.Configuration.ConnectTimeout = 10000;
        options.Configuration.SyncTimeout = 10000;
        options.Configuration.ReconnectRetryPolicy = new ExponentialRetry(1000, 10000);
    });
}

if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        var redisConnectionString = builder.Configuration.GetConnectionString("RedisConnection") ?? "localhost:6379";
        var redisPassword = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
        if (!string.IsNullOrEmpty(redisPassword) && !redisConnectionString.Contains("password=", StringComparison.OrdinalIgnoreCase))
        {
            redisConnectionString = $"{redisConnectionString},password={redisPassword}";
        }
        options.Configuration = redisConnectionString;
        options.InstanceName = "SailNexus:";
    });

    builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    {
        var connectionString = builder.Configuration.GetConnectionString("RedisConnection") ?? "localhost:6379";
        var redisPassword = Environment.GetEnvironmentVariable("REDIS_PASSWORD");
        if (!string.IsNullOrEmpty(redisPassword) && !connectionString.Contains("password=", StringComparison.OrdinalIgnoreCase))
        {
            connectionString = $"{connectionString},password={redisPassword}";
        }
        var options = ConfigurationOptions.Parse(connectionString);

        options.AbortOnConnectFail = false;
        options.ConnectRetry = 3;
        options.ConnectTimeout = 5000;
        options.SyncTimeout = 3000;
        options.AsyncTimeout = 3000;
        options.KeepAlive = 60;
        options.DefaultDatabase = 0;
        options.AllowAdmin = true;
        options.ReconnectRetryPolicy = new ExponentialRetry(5000);

        return ConnectionMultiplexer.Connect(options);
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddLogging();
builder.Services.AddMemoryCache();

builder.Services.Configure<FormOptions>(options =>
{
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartBodyLengthLimit = int.MaxValue;
    options.MultipartHeadersLengthLimit = int.MaxValue;
});

builder.Services.AddRequestDecompression();

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/json",
        "application/javascript",
        "text/json",
        "text/css",
        "text/html",
        "text/plain"
    });
});

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.Configure<RateLimitingSettings>(builder.Configuration.GetSection(ConfigurationKeys.RateLimiting));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "SailNexus API",
        Version = "v1",
        Description = "API for managing sailboat listings, scrapers, and semantic intelligence",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "SailNexus Team",
            Email = "support@sailboatdealfinder.com"
        }
    });

    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Name = "X-API-Key",
        Description = "API Key for service authentication"
    });

    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT Authorization header using the Bearer scheme"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ScraperDataSeeder>();
builder.Services.AddScoped<BoatSeeder>();
builder.Services.AddScoped<BoatFeatureListMigrator>();
builder.Services.AddScoped<SailNexus.Services.Migrations.MigrationSafetyValidator>();

// Analytics observability: metrics-aware cache wrapper, per-action metrics filter,
// and health check with DailyMetrics/MarketTrends/QualityCoverage/PriceModel probes.
builder.Services.AddScoped<SailNexus.Services.Analytics.IAnalyticsCache, SailNexus.Services.Analytics.AnalyticsCache>();
builder.Services.AddScoped<SailNexus.Filters.AnalyticsMetricsFilter>();
builder.Services.AddHealthChecks()
    .AddCheck<SailNexus.Services.Health.AnalyticsHealthCheck>("analytics")
    .AddCheck<SailNexus.Services.Health.SubsystemHealthCheck>("subsystems");

var serviceDiscoveryOptions = builder.Configuration.GetSection("ServiceDiscovery").Get<ServiceDiscoveryOptions>();

// DEVELOPMENT: Auto-start Python scraper and frontend on F5 (smart detection)
// IMPORTANT: This is fire-and-forget - backend starts immediately without waiting for external services
if (builder.Environment.IsDevelopment())
{
    var logger = LoggerFactory.Create(config => config.AddConsole()).CreateLogger("Startup");
    logger.LogInformation("🔍 Checking external services status...");

    // Run startup script in background - don't block the backend from starting
    _ = Task.Run(async () =>
    {
        try
        {
            bool needsStartup = false;
            var missingServices = new List<string>();

            // ALWAYS restart Python scraper to pick up code changes (volume mounted)
            logger.LogInformation("  🔄 Restarting Python scraper to pick up code changes");
            missingServices.Add("Python scraper");
            needsStartup = true;

            // Check frontend (port 3456) — HTTP health check, not just TCP port probe.
            // A TCP connect succeeds even on a dying process that still holds the socket.
            // An HTTP GET confirms Vite is actually serving pages.
            try
            {
                using var frontendHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                var frontendResponse = await frontendHttp.GetAsync("http://localhost:3456");
                if (frontendResponse.IsSuccessStatusCode)
                {
                    logger.LogInformation("  ✅ Frontend already running (port 3456)");
                }
                else
                {
                    logger.LogInformation("  ⚠️ Frontend on port 3456 returned {StatusCode} — will restart", (int)frontendResponse.StatusCode);
                    missingServices.Add("Frontend");
                    needsStartup = true;
                }
            }
            catch
            {
                logger.LogInformation("  ❌ Frontend not running");
                missingServices.Add("Frontend");
                needsStartup = true;
            }

            // If anything is missing, run startup script
            if (needsStartup)
            {
                logger.LogInformation("🚀 Starting missing services in background: {Services}", string.Join(", ", missingServices));

                var startupScriptPath = Path.Combine(builder.Environment.ContentRootPath, "start-dev.sh");
                if (File.Exists(startupScriptPath))
                {
                    var startInfo = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "bash",
                        Arguments = $"\"{startupScriptPath}\" --f5 --no-backend",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        WorkingDirectory = builder.Environment.ContentRootPath
                    };

                    using var process = System.Diagnostics.Process.Start(startInfo);
                    if (process != null)
                    {
                        // Wait up to 60 seconds in background for script to complete
                        // If it takes longer, log a warning but don't kill it
                        var completed = await Task.Run(() => process.WaitForExit(60000));
                        if (completed)
                        {
                            var outputText = await process.StandardOutput.ReadToEndAsync();
                            if (process.ExitCode == 0)
                            {
                                logger.LogInformation("✅ External services started successfully");
                            }
                            else
                            {
                                logger.LogWarning("⚠️ Startup script exited with code {ExitCode}", process.ExitCode);
                            }
                        }
                        else
                        {
                            logger.LogInformation("ℹ️ Startup script still running in background - backend is starting anyway");
                        }
                    }
                }
                else
                {
                    logger.LogWarning("⚠️ start-dev.sh not found, skipping auto-startup");
                }
            }
            else
            {
                logger.LogInformation("✅ All external services already running - ready for hot-reload!");
            }
        }
        catch (Exception ex)
        {
            // Log but don't crash - external services are optional for backend startup
            logger.LogWarning(ex, "⚠️ Error in background service startup - continuing anyway");
        }
    });

    // Give background task a brief moment to start, but don't wait for it
    await Task.Delay(100);
    logger.LogInformation("✅ Backend starting (external services starting in background)");
}

var app = builder.Build();

// Testing environment skips startup init — E2E tests seed their own data.
if (!app.Environment.IsEnvironment("Testing"))
{

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        SecretsConfiguration.ValidateRequiredSecrets(app.Configuration, logger);
        SecretsConfiguration.LogSecretsStatus(app.Configuration, logger);
        logger.LogInformation("Using standard ASP.NET configuration for secrets management");
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "Critical configuration error. Application cannot start.");
        Environment.Exit(1);
    }

    // FieldEncryption is initialized earlier (inside AddSecurityServices →
    // right after AddDataProtection) so the EF converter is ready before
    // OnModelCreating runs for the first time. Do NOT initialize here —
    // that ordering was wrong and caused silent plaintext writes.

    // Apply EF migrations before seeding so local F5 always starts on a current schema.
    //
    // Retry loop: SQL Server's first-run master DB upgrade can take 5-10 minutes
    // on a fresh volume. Migrations that race the upgrade time out at 30s on the
    // initial CREATE DATABASE and used to be silently swallowed, leaving the app
    // running against an empty schema until an operator noticed. Retry with
    // exponential backoff on transient errors (timeout, connection refused,
    // login failed because login DB still locked) and fail the process if we
    // exhaust attempts so compose restarts us against a healthier SQL.
    var migrationAttempt = 0;
    const int migrationMaxAttempts = 12;          // ≈ 12 minutes worst case
    var migrationDelay = TimeSpan.FromSeconds(5);
    while (true)
    {
        migrationAttempt++;
        try
        {
            var appDbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var identityDbContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

            // CREATE DATABASE on first boot can take >30s if SQL Server is still
            // running its master DB upgrade — bump per-command timeout so we don't
            // time out and have to rely on the outer retry loop alone.
            appDbContext.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
            identityDbContext.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));

            // Guard: refuse to auto-apply destructive operations (DropColumn/DropTable/Rename*)
            // unless Migrations:AllowDataLoss=true. Bypassed in Testing env / PYTHON_TEST_MODE.
            var migrationSafety = scope.ServiceProvider
                .GetRequiredService<SailNexus.Services.Migrations.MigrationSafetyValidator>();
            await migrationSafety.ValidateAsync(appDbContext);
            await migrationSafety.ValidateAsync(identityDbContext);

            await appDbContext.Database.MigrateAsync();
            await identityDbContext.Database.MigrateAsync();

            logger.LogInformation("✅ Database migrations applied successfully");

            // Signal that migrations are complete so hosted services can safely query the DB
            var migrationSignal = app.Services.GetRequiredService<Program.IMigrationReadySignal>();
            if (migrationSignal is Program.MigrationReadySignal signal)
            {
                signal.SignalReady();
            }

            // Idempotent backfill of Equipment/Electronics/Safety rows into JSON-array-of-strings form.
            try
            {
                var featureListMigrator = scope.ServiceProvider.GetRequiredService<BoatFeatureListMigrator>();
                await featureListMigrator.RunAsync();
            }
            catch (Exception featureMigrationEx)
            {
                logger.LogError(featureMigrationEx,
                    "BoatFeatureListMigrator failed; stored Equipment/Electronics/Safety rows may remain in legacy form.");
            }
        }
        catch (SailNexus.Services.Migrations.DataLossMigrationException dataLossEx)
        {
            // Destructive migration guard tripped. Refuse to start so an operator
            // explicitly opts in via Migrations:AllowDataLoss=true after taking a backup.
            logger.LogCritical(dataLossEx, "Refusing to start: pending migrations contain destructive operations.");
            Environment.Exit(1);
            throw; // unreachable, satisfies flow analysis
        }
        catch (Exception ex) when (
            ex is Microsoft.Data.SqlClient.SqlException ||
            ex is TimeoutException ||
            ex is InvalidOperationException ||
            ex.InnerException is Microsoft.Data.SqlClient.SqlException ||
            ex.InnerException is TimeoutException)
        {
            // Transient SQL error — typical first-boot scenarios: SQL Server still
            // running master DB upgrade, login fails because target DB doesn't
            // exist yet, command timeout on CREATE DATABASE, or connection refused.
            if (migrationAttempt >= migrationMaxAttempts)
            {
                logger.LogCritical(ex,
                    "Database migrations failed after {Attempts} attempts. Exiting so the orchestrator can restart against a healthy SQL Server.",
                    migrationAttempt);
                Environment.Exit(1);
                throw; // unreachable
            }
            logger.LogWarning(ex,
                "Database migration attempt {Attempt}/{Max} failed (transient). Retrying in {Delay}s.",
                migrationAttempt, migrationMaxAttempts, migrationDelay.TotalSeconds);
            await Task.Delay(migrationDelay);
            // Exponential backoff capped at 30s.
            migrationDelay = TimeSpan.FromSeconds(Math.Min(30, migrationDelay.TotalSeconds * 1.5));
            continue;
        }
        catch (Exception ex)
        {
            // Non-transient failure (model error, bad migration code, etc.) —
            // failing forward against an empty schema would corrupt data, so
            // exit and let the orchestrator surface the failure.
            logger.LogCritical(ex,
                "Database migrations failed with a non-retryable error. Exiting.");
            Environment.Exit(1);
            throw; // unreachable
        }
        break; // success — exit the retry loop
    }

    var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    try
    {
        // Configuration must seed first — Python service reads these rows on startup.
        await DbSeeder.SeedConfigurationAsync(context, configuration, logger);
        logger.LogInformation("Configuration seeded successfully (LLM + Service URLs + Proxy Providers)");

        await DbSeeder.SeedScraperTemplatesAsync(context);
        await DbSeeder.SeedLlmTemplatesAsync(context);
        logger.LogInformation("Built-in scraper templates seeded successfully");

        // Idempotent extraction-template seed (prompts, field schemas, enum mappings,
        // cleaning rules, site profiles) — DB-driven replacement for the deleted Python
        // hardcoded extraction modules.
        await DbSeeder.SeedExtractionTemplatesAsync(context, logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while seeding main database data.");
    }

    try
    {
        await SeedDefaultAdminUser(scope.ServiceProvider, logger);
        logger.LogInformation("Identity database seeded successfully");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while seeding Identity database data.");
    }

    // LLM auto-config runs post-Kestrel. Probing embedding dimensions on startup
    // used to block the app for 5+ minutes; backgrounding it lets Python connect
    // while discovery proceeds.
    var appLogger = app.Logger;
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5));

            using var backgroundScope = app.Services.CreateScope();
            var bgLogger = backgroundScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            var serverRegistration = backgroundScope.ServiceProvider.GetRequiredService<ILlmServerRegistrationService>();
            var autoConfigurator = backgroundScope.ServiceProvider.GetRequiredService<ILlmModelAutoConfigurator>();

            bgLogger.LogInformation("Background LLM auto-config starting...");
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var registrationResult = await serverRegistration.TestServersAndRegisterModelsAsync();
                bgLogger.LogInformation(
                    "LLM server testing complete in {ElapsedMs}ms — {Reachable}/{Total} servers reachable, {Models} models discovered",
                    sw.ElapsedMilliseconds, registrationResult.ReachableServers,
                    registrationResult.TotalServers, registrationResult.TotalModelsDiscovered);

                var autoConfigResult = await autoConfigurator.AutoConfigureAsync();
                bgLogger.LogInformation(
                    "LLM auto-config complete in {ElapsedMs}ms — Text: {Text}, Embedding: {Embedding} (dim={Dim}), Vision: {Vision}",
                    sw.ElapsedMilliseconds,
                    autoConfigResult.SelectedTextModel ?? "(none)",
                    autoConfigResult.SelectedEmbeddingModel ?? "(none)",
                    autoConfigResult.EmbeddingDimension,
                    autoConfigResult.SelectedVisionModel ?? "(none)");

                foreach (var warning in autoConfigResult.Warnings)
                {
                    bgLogger.LogWarning("LLM auto-config warning: {Warning}", warning);
                }
            }
            catch (Exception ex)
            {
                bgLogger.LogError(ex, "Error during background LLM auto-config (non-fatal, app continues)");
            }
        }
        catch (Exception ex)
        {
            appLogger.LogError(ex, "Error in LLM auto-config background task: {Message}", ex.Message);
        }
    });

    // Boat seeding runs post-Kestrel. BoatSeeder's 3x5s Python retry cycle used
    // to block Kestrel from binding, which surfaced as "NetworkError" in the SPA.
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2));

            using var seedScope = app.Services.CreateScope();
            var seedLogger = seedScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            var boatSeeder = seedScope.ServiceProvider.GetRequiredService<BoatSeeder>();

            await boatSeeder.SeedBoatsAsync();
            seedLogger.LogInformation("Initial boat data seeded successfully (background)");
        }
        catch (Exception ex)
        {
            appLogger.LogError(ex, "Error during background boat seeding (non-fatal, app continues)");
        }
    });

    // Pre-warm subscription plans — cold hit is ~1.7s due to Stripe roundtrips.
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            using var warmScope = app.Services.CreateScope();
            var warmLogger = warmScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            var subscriptionPlans = warmScope.ServiceProvider.GetRequiredService<SailNexus.Services.Users.ISubscriptionPlanService>();

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var plans = await subscriptionPlans.GetAvailablePlansAsync();
            warmLogger.LogInformation(
                "Subscription plans cache warmed — {Count} plans loaded in {ElapsedMs}ms",
                plans.Count, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            appLogger.LogWarning(ex, "Subscription plans cache warm failed (non-fatal, app continues)");
        }
    });

    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

    var sendGridKey = config["SendGrid:ApiKey"];
    var twilioSid = config["Twilio:AccountSid"];
    var twilioToken = config["Twilio:AuthToken"];

    logger.LogInformation("External services status:");
    logger.LogInformation("  SendGrid: {Status}", string.IsNullOrEmpty(sendGridKey) ? "❌ Not configured" : "✅ Configured");
    logger.LogInformation("  Twilio: {Status}", string.IsNullOrEmpty(twilioSid) || string.IsNullOrEmpty(twilioToken) ? "❌ Not configured" : "✅ Configured");

    var serviceDiscovery = scope.ServiceProvider.GetService<IServiceDiscoveryService>();
    if (serviceDiscovery != null && serviceDiscoveryOptions?.EnableConsul == true)
    {
        var registration = new ServiceRegistration
        {
            ServiceName = serviceDiscoveryOptions.ServiceName,
            ServiceId = serviceDiscoveryOptions.ServiceId,
            Host = Environment.GetEnvironmentVariable("SERVICE_HOST") ?? "localhost",
            Port = serviceDiscoveryOptions.ServicePort,
            Scheme = "https",
            HealthCheckPath = serviceDiscoveryOptions.HealthCheckPath,
            Tags = serviceDiscoveryOptions.Tags
        };

        try
        {
            await serviceDiscovery.RegisterServiceAsync(registration);
            logger.LogInformation("✅ Registered service with discovery: {ServiceName}", registration.ServiceName);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "⚠️ Failed to register with service discovery, will continue without it");
        }
    }

    logger.LogInformation("🚀 SailNexus startup validation complete");
}

}

// ForwardedHeaders MUST be first. Behind Cloudflare Tunnel / nginx requests arrive
// as HTTP; this middleware reads X-Forwarded-Proto/For/Host so UseHttpsRedirection
// sees the original HTTPS scheme and doesn't loop.
app.UseForwardedHeaders();

// Single canonical exception handler (ApiResponse<T> shape, rich classification).
// Runs in every environment; in Dev it includes stack traces in the response detail.
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "SailNexus API v1");
        c.RoutePrefix = "swagger";
        c.DocumentTitle = "SailNexus API Documentation";
        c.DefaultModelsExpandDepth(-1);
        c.DefaultModelRendering(Swashbuckle.AspNetCore.SwaggerUI.ModelRendering.Model);
        c.DisplayRequestDuration();
        c.EnableTryItOutByDefault();
    });
}
else
{
    app.UseHsts();

    // Skip UseHttpsRedirection behind a reverse proxy — the app listens HTTP-only
    // and ForwardedHeaders has already set the correct scheme. Without this check,
    // ASP.NET logs "Failed to determine the https port for redirect" every request.
    var behindReverseProxy = string.Equals(
        app.Configuration[ConfigurationKeys.ReverseProxyEnabled], "true", StringComparison.OrdinalIgnoreCase)
        || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLOUDFLARE_TUNNEL_TOKEN"));
    if (!behindReverseProxy)
    {
        app.UseHttpsRedirection();
    }
}

app.UseCors("SvelteFrontend");

app.UseWebSockets(new Microsoft.AspNetCore.Builder.WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(30)
});

app.UseRequestDecompression();
app.UseResponseCompression();

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ApiVersionHeaderMiddleware>();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<RequestTimingMiddleware>();

// Enforce HttpOnly + Secure + SameSite defaults on every cookie set downstream.
// Must run before auth/antiforgery so policy applies to their Set-Cookie headers.
app.UseCookiePolicy();

app.UseRouting();

// Prometheus HTTP request metrics (per-endpoint counters + histograms).
app.UseHttpMetrics();

// Request validation runs on /api routes only — it would break SignalR framing on hub paths.
app.UseWhen(context =>
    context.Request.Path.StartsWithSegments("/api") &&
    !context.Request.Path.StartsWithSegments("/scraperHub") &&
    !context.Request.Path.StartsWithSegments("/notificationHub") &&
    !context.Request.Path.StartsWithSegments("/priceUpdateHub") &&
    !context.Request.Path.StartsWithSegments("/recommendationHub"),
    appBuilder => appBuilder.UseMiddleware<RequestValidationMiddleware>());

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var reqPath = ctx.Context.Request.Path.Value ?? string.Empty;
        if (reqPath.Contains("/_app/immutable/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=300";
        }
    }
});

// Svelte build output. index.html is no-cache so deploys land immediately;
// Vite's content-hashed assets under /_app/immutable/ get immutable long-cache;
// other non-hashed assets get a short 5-minute cache.
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "dist")),
    RequestPath = "",
    OnPrepareResponse = ctx =>
    {
        var path = ctx.File.Name;
        var reqPath = ctx.Context.Request.Path.Value ?? string.Empty;
        if (string.Equals(path, "index.html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
            ctx.Context.Response.Headers.Pragma = "no-cache";
        }
        else if (reqPath.Contains("/_app/immutable/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=300";
        }
    }
});

app.UseAuthentication();
app.UseAuthenticationErrorHandling();
app.UseAuthorization();

// CSRF protection runs after auth. Endpoints using Bearer/API-key auth are excluded.
app.UseCsrfProtection(options =>
{
    options.ExcludedPaths = new List<string>
    {
        "/api/auth",
        "/api/python-callback",
        "/api/health",
        "/health",
        "/hangfire",
        "/scraperHub",
        "/notificationHub",
        "/priceUpdateHub",
        "/recommendationHub",
        "/schedulingHub",
        "/semanticIntelligenceHub"
    };

    // S02 (FIND-110): Stripe's webhook delivery is server-to-server. It carries
    // no browser cookie, so double-submit CSRF has nothing to protect and Stripe
    // can never send the XSRF pair. The endpoint authenticates every delivery
    // with the Stripe-Signature HMAC instead: SubscriptionController rejects a
    // missing signature (401) or a bad one (400) before any work. Exact method
    // and path only, never a prefix, so no other subscription route is exempted.
    options.ExactExemptions = new List<CsrfExactExemption>
    {
        new("POST", "/api/subscription/webhook"),
    };
});

app.UseMiddleware<RateLimitingMiddleware>();

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new HangfireAuthorizationFilter() }
    });
}

app.UseDefaultFiles(new DefaultFilesOptions
{
    // `/` resolves to the prerendered marketing homepage emitted by
    // adapter-static. The SPA fallback for client-routed paths
    // (`/app/**`, `/admin/**`, etc.) is served separately via
    // `MapFallbackToFile("app.html")` further down — see T-0470 for why
    // the fallback name was split off from `index.html`.
    DefaultFileNames = { "index.html" },
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "dist"))
});

app.MapGet("/health", async (IServiceDiscoveryService serviceDiscovery, Program.IMigrationReadySignal migrationSignal) =>
{
    // Hard gate: refuse to claim "healthy" until EF migrations have applied.
    // Returning 503 here makes the container healthcheck fail, which keeps
    // compose-`depends_on: service_healthy` consumers (scraper, tunnel) waiting
    // until the schema actually exists. Without this gate, a SQL-Server-still-
    // initializing race lets backend stay up against an empty schema and the
    // bootstrap endpoint 500s on missing tables — see Program.cs migration
    // retry block for the matching producer side.
    if (!migrationSignal.IsReady)
    {
        return Results.Json(new
        {
            status = "starting",
            reason = "ef_migrations_not_yet_applied",
            timestamp = DateTime.UtcNow.ToString("O"),
            version = "1.0.0",
            environment = app.Environment.EnvironmentName,
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        var serviceHealth = await serviceDiscovery.GetAllServiceHealthAsync();
        var overallHealthy = serviceHealth.Values.All(s => s.IsHealthy);

        return Results.Ok(new
        {
            status = overallHealthy ? "healthy" : "degraded",
            timestamp = DateTime.UtcNow.ToString("O"),
            services = serviceHealth,
            version = "1.0.0",
            environment = app.Environment.EnvironmentName
        });
    }
    catch (Exception ex)
    {
        return Results.Ok(new
        {
            status = "unhealthy",
            timestamp = DateTime.UtcNow.ToString("O"),
            error = ex.Message,
            version = "1.0.0",
            environment = app.Environment.EnvironmentName
        });
    }
});

app.MapControllers();

// Prometheus /metrics scrape endpoint.
app.MapMetrics();

// Analytics-scoped liveness probe (covers DailyMetrics, MarketTrends, QualityCoverage, PriceModel).
app.MapHealthChecks("/health/analytics", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = reg => reg.Name == "analytics"
});

app.MapHub<SailNexus.Hubs.ScraperHub>("/scraperHub");
app.MapHub<SailNexus.Hubs.NotificationHub>("/notificationHub");
app.MapHub<SailNexus.Hubs.PriceUpdateHub>("/priceUpdateHub");
app.MapHub<SailNexus.Hubs.RecommendationHub>("/recommendationHub");
app.MapHub<SailNexus.Hubs.SchedulingHub>("/schedulingHub");
app.MapHub<SailNexus.Hubs.SemanticIntelligenceHub>("/semanticIntelligenceHub");
app.MapHub<SailNexus.Hubs.LlmActivityHub>(SailNexus.Constants.SignalRMethods.HubPaths.LlmActivity);

// SPA fallback must be last.
//
// Serves `app.html` (the SvelteKit adapter-static client-rendered shell)
// for any URL that didn't match a controller, hub, or prerendered HTML
// file. Critically, this is `app.html` — NOT `index.html` — because
// `index.html` is now the prerendered marketing homepage for `/`
// (closes T-0470). Routes under `/app/**` and `/admin/**` are not
// prerendered; the SvelteKit client router takes over once this shell
// loads. See `frontend/svelte.config.js` for the matching
// `fallback: 'app.html'` adapter option.
// Only client routes fall back to the shell. An unknown /api/* path must
// stay a 404: serving the SPA HTML with a 200 there masked bogus feature
// routes as "working" endpoints and confused every HTTP client that
// tried to parse the body as JSON. This is a sibling fallback (same
// int.MaxValue order) whose more specific pattern wins for /api/**; the
// shell fallback keeps the stock `{*path:nonfile}` pattern so requests
// for real files (/_app/**, /favicon.png, …) still reach UseStaticFiles
// instead of being captured by an endpoint.
app.MapFallback("/api/{**rest}", () => Results.StatusCode(StatusCodes.Status404NotFound));
app.MapFallbackToFile("app.html", new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "dist"))
});

// All scheduled jobs (system + scraper) are configured through the admin UI.
// ScheduledJobPollerJob below runs every minute and dispatches jobs whose
// DB-configured schedules are due.

if (!app.Environment.IsEnvironment("Testing"))
{

RecurringJob.AddOrUpdate<SailNexus.Jobs.ScheduledJobPollerJob>(
    "scheduled-job-poller",
    job => job.ExecuteAsync(CancellationToken.None),
    Cron.Minutely,
    new RecurringJobOptions());

// Adaptive-learning dismissal cleanup (daily, 03:00 UTC) — keeps the
// AdaptiveLearningInsightDismissals table from growing forever.
RecurringJob.AddOrUpdate<SailNexus.Jobs.AdaptiveLearningDismissalCleanupJob>(
    SailNexus.Jobs.AdaptiveLearningDismissalCleanupJob.JobId,
    job => job.ExecuteAsync(CancellationToken.None),
    "0 3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Adaptive-learning recommendation outcome measurement (every 30 min) —
// resolves AdaptiveLearningRecommendationOutcomes whose measurement
// window has closed so the Recommendations tab can show effectiveness.
RecurringJob.AddOrUpdate<SailNexus.Jobs.AdaptiveLearningOutcomeMeasurementJob>(
    SailNexus.Jobs.AdaptiveLearningOutcomeMeasurementJob.JobId,
    job => job.ExecuteAsync(CancellationToken.None),
    "*/30 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Adaptive-learning spec-coverage analyzer (daily) — finds per-(host, spec)
// extraction-recall gaps and proposes domain-wide PROMPT_HINT rules that feed
// the extraction prompt, raising spec coverage for guest spec-search.
SailNexus.Jobs.SpecCoverageRecurringJobScheduler.Register();

RecurringJob.AddOrUpdate<SailNexus.Jobs.LogIntegrityVerificationJob>(
    "log-integrity-quick-check",
    job => job.PerformQuickVerificationAsync(),
    Cron.Hourly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.LogIntegrityVerificationJob>(
    "log-integrity-full-check",
    job => job.PerformFullVerificationAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.DailyMetricsBackgroundJob>(
    "daily-metrics-aggregation",
    job => job.ComputeDailyMetricsAsync(),
    "0 2 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.PriceModelRetrainJob>(
    "price-model-retrain",
    job => job.RunAsync(CancellationToken.None),
    "30 3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// W1-5: close the "active-forever" gap on lapsed paid plans. Hourly at :20
// (offset from ProSubscriptionDeactivationJob at :15 so they don't pile up).
RecurringJob.AddOrUpdate<SailNexus.Jobs.SubscriptionLapseReconcileJob>(
    "subscription-lapse-reconcile",
    job => job.ExecuteAsync(CancellationToken.None),
    "20 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.SemanticAnalysisTriggerJob>(
    "semantic-global-market-analysis",
    job => job.TriggerGlobalMarketAnalysisAsync(),
    "0 6,18 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.SemanticAnalysisTriggerJob>(
    "semantic-recommendation-refresh",
    job => job.TriggerRecommendationRefreshAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Nightly safety net for listings the live-hook indexer missed — finds active
// BoatListings that are unindexed, stale, or indexed under an older embedding
// model and re-enqueues them into Qdrant.
RecurringJob.AddOrUpdate<SailNexus.Jobs.SemanticIndexReconcileJob>(
    "semantic-index-reconcile",
    job => job.RunAsync(),
    "0 3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// 04:00 UTC — re-cluster the active catalog so /admin/clusters and
// /app/market-map reflect the current market shape. Self-skips if any
// clustering analysis was created in the last 24h.
RecurringJob.AddOrUpdate<SailNexus.Jobs.AutoReclusterJob>(
    "cluster-auto-recluster",
    job => job.RunAsync(),
    "0 4 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Every 6h — write an auditable ClusterMaintenanceRun row that re-enqueues
// stale / never-indexed boats. Complements semantic-index-reconcile by
// driving the admin Health page's "Last reconcile" badge + runs table.
RecurringJob.AddOrUpdate<SailNexus.Jobs.ClusterDriftReconcileJob>(
    "cluster-drift-reconcile",
    job => job.RunAsync(),
    "0 */6 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Monday 05:00 UTC — weekly segment-digest fan-out to followers of
// market segments. Per-subscription throttling enforced by the job
// (>= 7d since LastDigestSentAt) so a re-run within the week is a
// no-op rather than a double-send.
RecurringJob.AddOrUpdate<SailNexus.Jobs.SegmentDigestJob>(
    "segment-digest",
    job => job.RunAsync(),
    "0 5 * * 1",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.SemanticFeedbackSyncJob>(
    "semantic-feedback-sync",
    job => job.RunAsync(),
    Cron.Hourly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.RecommendationBroadcastJob>(
    "broadcast-market-trends",
    job => job.BroadcastMarketTrendsAsync(),
    "0 */4 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.RecommendationBroadcastJob>(
    "recalculate-broadcast-scores",
    job => job.RecalculateAndBroadcastScoresAsync(),
    "0 */2 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.RecommendationBroadcastJob>(
    "broadcast-seasonal-insights",
    job => job.BroadcastSeasonalInsightsAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.FeedbackLearningJob>(
    "process-feedback-learning",
    job => job.ProcessPendingFeedbackAsync(),
    Cron.Hourly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.FeedbackLearningJob>(
    "update-effectiveness-scores",
    job => job.UpdateEffectivenessScoresAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.FeedbackLearningJob>(
    "analyze-feedback-patterns",
    job => job.AnalyzeFeedbackPatternsAsync(),
    Cron.Weekly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.FeedbackLearningJob>(
    "cleanup-feedback-data",
    job => job.CleanupOldFeedbackDataAsync(),
    Cron.Monthly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.CollaborativeFilteringJob>(
    "rebuild-cf-matrices",
    job => job.RebuildMatricesAsync(),
    Cron.Hourly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.CollaborativeFilteringJob>(
    "full-cf-rebuild",
    job => job.FullRebuildAsync(),
    Cron.Weekly,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.CollaborativeFilteringJob>(
    "monitor-cf-health",
    job => job.MonitorCfHealthAsync(),
    "0 */6 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.PerUserRecommendationRefreshJob>(
    "refresh-user-recommendations",
    job => job.RefreshForActiveUsersAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.PerUserRecommendationRefreshJob>(
    "process-new-listings-matching",
    job => job.ProcessNewListingsForUsersAsync(),
    "0 */4 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.PerUserRecommendationRefreshJob>(
    "refresh-trending-recommendations",
    job => job.GenerateTrendingRecommendationsAsync(),
    "0 */6 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.DealQualityMonitorJob>(
    "monitor-deal-quality",
    job => job.MonitorPriceChangesAsync(),
    "0 */2 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.DealQualityMonitorJob>(
    "identify-hot-deals",
    job => job.IdentifyHotDealsAsync(),
    "0 */4 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.DealQualityMonitorJob>(
    "update-all-deal-scores",
    job => job.UpdateAllDealScoresAsync(CancellationToken.None),
    "0 3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.DealQualityMonitorJob>(
    "monitor-stale-listings",
    job => job.MonitorStaleListingsAsync(),
    Cron.Daily,
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.StaleEnrichmentJobRecoveryJob>(
    "stale-enrichment-job-recovery",
    job => job.ExecuteAsync(CancellationToken.None),
    "*/5 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.ListingAnalysisSweepJob>(
    "refresh-ai-analyses",
    job => job.SweepStaleAnalysesAsync(CancellationToken.None),
    "0 3 * * *",
    new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc, MisfireHandling = MisfireHandlingMode.Ignorable });

// Adaptive learning optimizer — cron is read from
// AdaptiveLearningConfiguration.OptimizationFrequency. The frequency is
// re-applied when an admin saves config changes (see
// SemanticIntelligenceManager.UpdateAdaptiveLearningConfigurationAsync).
using (var bootScope = app.Services.CreateScope())
{
    try
    {
        var bootContext = bootScope.ServiceProvider.GetRequiredService<SailNexus.Data.SailboatNexusContext>();
        var bootConfig = await bootContext.AdaptiveLearningConfigurations
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();
        var recurring = bootScope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
        SailNexus.Jobs.AdaptiveLearningRecurringJobScheduler.Register(
            recurring, bootConfig?.OptimizationFrequency);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex,
            "Failed to register AdaptiveLearningOptimizerJob recurring schedule at startup. Defaulting to weekly.");
        var recurring = bootScope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
        SailNexus.Jobs.AdaptiveLearningRecurringJobScheduler.Register(recurring, "weekly");
    }
}

RecurringJob.AddOrUpdate<SailNexus.Jobs.UnprocessedImageSweepJob>(
    "sweep-unprocessed-images",
    job => job.SweepUnprocessedImagesAsync(),
    "*/30 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.UnanalyzedBoatImageSweepJob>(
    "sweep-unanalyzed-boat-images",
    job => job.SweepUnanalyzedBoatImagesAsync(),
    "0 */2 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// W6-10: mirror of the BoatImage sweep, scoped to ListingImage rows.
RecurringJob.AddOrUpdate<SailNexus.Jobs.UnanalyzedListingImageSweepJob>(
    "sweep-unanalyzed-listing-images",
    job => job.SweepUnanalyzedListingImagesAsync(),
    "0 */2 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

RecurringJob.AddOrUpdate<SailNexus.Jobs.WatchedBoatRescrapeJob>(
    "watched-boat-rescrape",
    job => job.ExecuteAsync(CancellationToken.None),
    "*/15 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Catalog domain event TTL cleanup (30-day retention). No-op when CatalogDomainEventsEnabled is off.
RecurringJob.AddOrUpdate<SailNexus.Jobs.CatalogDomainEventTtlCleanupJob>(
    "catalog-domain-event-ttl-cleanup",
    job => job.ExecuteAsync(CancellationToken.None),
    "0 3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Seller activity pattern detector. No-op when CatalogDomainEventsEnabled is off.
RecurringJob.AddOrUpdate<SailNexus.Jobs.SellerActivityDetectorJob>(
    "seller-activity-detector",
    job => job.ExecuteAsync(CancellationToken.None),
    "0 */6 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Rolling market-trend aggregation. Partitions active listings by
// (make, model, lengthBucket, region) and upserts Rolling30d / Rolling90d
// MarketTrend rows under the same MarketSegmentKey as the live calculator.
RecurringJob.AddOrUpdate<SailNexus.Jobs.MarketTrendAggregationJob>(
    "market-trend-aggregation",
    job => job.ExecuteAsync(CancellationToken.None),
    "0 */3 * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Rebuilds per-listing engagement counters so the request-time market-context
// pipeline reads pre-aggregated values.
RecurringJob.AddOrUpdate<SailNexus.Jobs.ListingDemandSnapshotJob>(
    "listing-demand-snapshot",
    job => job.ExecuteAsync(CancellationToken.None),
    "0 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Drains open DigestBatch rows whose FlushAt has elapsed (hourly/daily/weekly
// digests + quiet-hours-hold pseudo-digests) through each channel adapter's
// SendDigestAsync. No-op when AlertSystemEnabled is off.
RecurringJob.AddOrUpdate<SailNexus.Jobs.DigestFlushJob>(
    "digest-flush",
    job => job.ExecuteAsync(CancellationToken.None),
    "*/5 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Clears the "seed-pending" badge on SimilarBoatWatch subscriptions whose
// underlying cluster has been computed since the subscription was created.
// Hourly on the alerts queue. No-op when AlertSystemEnabled is off.
RecurringJob.AddOrUpdate<SailNexus.Jobs.SimilarBoatSeedResolverJob>(
    "similar-boat-seed-resolver",
    job => job.ExecuteAsync(CancellationToken.None),
    "5 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Hourly proactive deactivation of Pro-gated alert subscriptions for users
// whose paid plan has lapsed. The per-matcher inline deactivation handles
// this lazily; this job closes the lazy-vs-active gap. No-op when
// AlertSystemEnabled is off.
RecurringJob.AddOrUpdate<SailNexus.Jobs.ProSubscriptionDeactivationJob>(
    "pro-subscription-deactivation",
    job => job.ExecuteAsync(CancellationToken.None),
    "15 * * * *",
    new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });

// Observability: one minute after boot, scan Hangfire's recurring-job
// registry for entries with a stale LastExecution. Two tiers:
//
//   - Age > 26h but < 168h (7 days): log at INF. Routine after a weekend
//     off, a deploy that left the host down overnight, or any other
//     legitimate downtime. Was the largest single source of cold-boot
//     WRN floods.
//   - Age > 168h (7 days): log at WRN. Genuinely-stuck cron warrants
//     operator attention — at 7d we're past every "I was on vacation"
//     excuse and into "this cron string is wrong" territory.
//
// Fire-and-forget; never allowed to crash the app.
{
    var staleCheckLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("StaleRecurringJobCheck");
    _ = Task.Run(async () =>
    {
        await Task.Delay(TimeSpan.FromSeconds(60));
        try
        {
            const string msgTemplate =
                "Recurring job {JobId} (cron {Cron}) last ran {AgeHours:F1}h ago. " +
                "Boot may have skipped misfires — verify cron still correct.";
            using var connection = Hangfire.JobStorage.Current.GetConnection();
            foreach (var job in connection.GetRecurringJobs())
            {
                if (!job.LastExecution.HasValue) continue;
                var age = DateTime.UtcNow - job.LastExecution.Value;
                if (age > TimeSpan.FromHours(168))
                {
                    staleCheckLogger.LogWarning(msgTemplate, job.Id, job.Cron, age.TotalHours);
                }
                else if (age > TimeSpan.FromHours(26))
                {
                    staleCheckLogger.LogInformation(msgTemplate, job.Id, job.Cron, age.TotalHours);
                }
            }
        }
        catch (Exception ex)
        {
            staleCheckLogger.LogWarning(ex, "Stale recurring-job observability check failed");
        }
    });
}

// Purge stale Hangfire jobs whose types have been renamed/removed. MUST run
// before SystemJobSeeder re-seeds so resolver doesn't spam every 15s with
// ReflectionTypeLoadException on unknown types.
using (var purgeScope = app.Services.CreateScope())
{
    try
    {
        var purgeLogger = purgeScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        // Wire the logger into the type registry — resolver misses become an
        // actionable "unknown type X" log rather than a bare ArgumentNullException
        // bubbling out of Hangfire internals.
        SailNexus.Infrastructure.Hangfire.HangfireJobTypeRegistry.SetLogger(purgeLogger);
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        await SailNexus.Infrastructure.Hangfire.StaleJobPurger.PurgeAsync(connectionString, purgeLogger);
    }
    catch (Exception ex)
    {
        var logger = purgeScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "StaleJobPurger failed at startup — continuing");
    }
}

using (var seedScope = app.Services.CreateScope())
{
    try
    {
        var systemJobSeeder = seedScope.ServiceProvider.GetRequiredService<SailNexus.Infrastructure.SystemJobSeeder>();
        await systemJobSeeder.SeedSystemJobsAsync();
        await systemJobSeeder.RollForwardOverdueScheduledJobsAsync();
    }
    catch (Exception ex)
    {
        var logger = seedScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error seeding system jobs - jobs may need to be created manually");
    }
}

// W11-7: For every enabled LlmProvider row, verify the API key resolves from
// configuration (user-secrets / env / appsettings overlay). Missing keys log
// a structured warning but never crash startup — admins fix via the admin UI.
using (var llmValidationScope = app.Services.CreateScope())
{
    try
    {
        var providerLogger = llmValidationScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        var providerContext = llmValidationScope.ServiceProvider.GetRequiredService<SailNexus.Data.SailboatNexusContext>();
        var providerConfig = llmValidationScope.ServiceProvider.GetRequiredService<IConfiguration>();

        var enabledProviders = await providerContext.LlmProviders
            .Where(p => p.IsEnabled)
            .ToListAsync();

        foreach (var provider in enabledProviders)
        {
            // Local providers don't use API keys (URLs/auth live in LlmServer).
            if (provider.ProviderType == SailNexus.Models.Configuration.LlmProviderType.Local)
            {
                continue;
            }

            var configKey = SailNexus.Controllers.Configuration.LlmProviderMapping
                .GetApiKeyConfigKey(provider);

            if (string.IsNullOrEmpty(configKey))
            {
                providerLogger.LogWarning(
                    "LLM provider {ProviderName} (id={ProviderId}, type={ProviderType}) is enabled but has no ApiKeyConfigKey resolver — fix via /admin/llm or set ApiKeyConfigKey in the provider row.",
                    provider.Name, provider.Id, provider.ProviderType);
                continue;
            }

            var apiKey = providerConfig[configKey];
            if (string.IsNullOrEmpty(apiKey))
            {
                providerLogger.LogWarning(
                    "LLM provider {ProviderName} (id={ProviderId}, type={ProviderType}) is enabled but ApiKeyConfigKey '{ConfigKey}' did not resolve to a value (checked user-secrets, env, appsettings). Provider will fail at first call — fix via /admin/llm or `dotnet user-secrets set {ConfigKey} <value>`.",
                    provider.Name, provider.Id, provider.ProviderType, configKey, configKey);
            }
            else
            {
                providerLogger.LogInformation(
                    "LLM provider {ProviderName} (id={ProviderId}, type={ProviderType}) API key resolved from '{ConfigKey}'",
                    provider.Name, provider.Id, provider.ProviderType, configKey);
            }
        }
    }
    catch (Exception ex)
    {
        var logger = llmValidationScope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex,
            "LlmProvider startup validation failed — continuing. Admins should verify provider keys via /admin/llm.");
    }
}

}

if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        try
        {
            await scope.ServiceProvider.SeedScraperDataAsync();
        }
        catch (Exception ex)
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            logger.LogError(ex, "An error occurred while seeding scraper data");
        }
    }
}

if (app.Environment.IsDevelopment())
{
    var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
    var logger = app.Services.GetRequiredService<ILogger<Program>>();

    lifetime.ApplicationStopping.Register(() =>
    {
        logger.LogInformation("🛑 Application shutting down - cleaning up external services...");

        try
        {
            var isLinux = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                System.Runtime.InteropServices.OSPlatform.Linux);
            var isMac = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                System.Runtime.InteropServices.OSPlatform.OSX);

            if (isLinux || isMac)
            {
                var lsofInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "lsof",
                    Arguments = "-ti :3456",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                using var lsofProcess = System.Diagnostics.Process.Start(lsofInfo);
                if (lsofProcess != null)
                {
                    var output = lsofProcess.StandardOutput.ReadToEnd().Trim();
                    lsofProcess.WaitForExit();

                    if (!string.IsNullOrEmpty(output))
                    {
                        // Leave the frontend dev server running across backend restarts.
                        logger.LogInformation("  🔍 Found process(es) on port 3456: {PIDs}", output);
                    }
                    else
                    {
                        logger.LogInformation("  ℹ️ No process found on port 3456");
                    }
                }
            }
            else
            {
                var netstatInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c netstat -ano | findstr :3456",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };

                using var netstatProcess = System.Diagnostics.Process.Start(netstatInfo);
                if (netstatProcess != null)
                {
                    var output = netstatProcess.StandardOutput.ReadToEnd();
                    netstatProcess.WaitForExit();

                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var line in lines)
                    {
                        if (line.Contains("LISTENING"))
                        {
                            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length > 0 && int.TryParse(parts[^1], out int pid))
                            {
                                logger.LogInformation("  🎯 Found PID {PID} listening on port 3456", pid);

                                var killInfo = new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = "taskkill",
                                    Arguments = $"/PID {pid} /T /F",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    RedirectStandardError = true,
                                    CreateNoWindow = true
                                };

                                using var killProcess = System.Diagnostics.Process.Start(killInfo);
                                if (killProcess != null)
                                {
                                    killProcess.WaitForExit(3000);
                                    logger.LogInformation("  ✅ Killed frontend dev server (PID: {PID})", pid);
                                }
                            }
                        }
                    }
                }
            }

            logger.LogInformation("✅ Cleanup complete - Docker containers left running");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "⚠️ Error during cleanup");
        }
    });
}

app.Run();

static async Task SeedDefaultAdminUser(IServiceProvider serviceProvider, Microsoft.Extensions.Logging.ILogger logger)
{
    try
    {
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        string[] roles = { RoleNames.SuperAdmin, RoleNames.Admin, RoleNames.Moderator, RoleNames.User };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation($"Created role: {role}");
            }
        }

        var configuration = serviceProvider.GetRequiredService<IConfiguration>();

        var adminEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL")
            ?? configuration["DefaultAdmin:Email"]
            ?? configuration["ADMIN_EMAIL"];
        var adminPassword = Environment.GetEnvironmentVariable("ADMIN_PASSWORD")
            ?? configuration["DefaultAdmin:Password"]
            ?? configuration["ADMIN_PASSWORD"];

        if (string.IsNullOrEmpty(adminEmail) || string.IsNullOrEmpty(adminPassword))
        {
            logger.LogWarning("Admin seeding skipped: ADMIN_EMAIL and ADMIN_PASSWORD environment variables are required");
            return;
        }

        var adminUser = await userManager.FindByEmailAsync(adminEmail);

        if (adminUser != null)
        {
            logger.LogInformation("🔍 Found existing admin user - ID: {UserId}, Email: {Email}", adminUser.Id, adminUser.Email);
        }

        // Older rows used email-as-Id; migrate those to a real GUID.
        if (adminUser != null && adminUser.Id == adminUser.Email)
        {
            logger.LogInformation("🔧 Found existing admin user with email as ID, recreating with proper GUID...");
            await userManager.DeleteAsync(adminUser);

            var context = serviceProvider.GetRequiredService<SailboatNexusContext>();
            var existingMainUser = await context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == adminUser.Email);
            if (existingMainUser != null)
            {
                context.Users.Remove(existingMainUser);
                await context.SaveChangesAsync();
                logger.LogInformation("🗑️ Removed corresponding user from main database");
            }

            adminUser = null;
        }

        if (adminUser == null)
        {
            adminUser = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
            };
            var result = await userManager.CreateAsync(adminUser, adminPassword);

            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, RoleNames.SuperAdmin);

                var context = serviceProvider.GetRequiredService<SailboatNexusContext>();
                var existingUser = await context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == adminUser.Id);
                if (existingUser == null)
                {
                    var user = new User
                    {
                        AspNetUserId = adminUser.Id,
                        Email = adminEmail,
                        FirstName = "Admin",
                        LastName = "User",
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow,
                        LastSyncedDate = DateTime.UtcNow
                    };
                    context.Users.Add(user);
                    await context.SaveChangesAsync();
                    logger.LogInformation($"✅ User record created in main database for: {adminEmail}");
                }

                logger.LogInformation($"✅ Admin user created: {adminEmail}");
            }
            else
            {
                logger.LogError("Failed to create default admin user: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
        else if (!await userManager.IsInRoleAsync(adminUser, RoleNames.SuperAdmin))
        {
            await userManager.AddToRoleAsync(adminUser, RoleNames.SuperAdmin);
            logger.LogInformation("Added SuperAdmin role to existing admin user");
        }

        var qaEmail = Environment.GetEnvironmentVariable("AUTONOMY_QA_USER_EMAIL");
        var qaPassword = Environment.GetEnvironmentVariable("AUTONOMY_QA_USER_PASSWORD");

        if (!string.IsNullOrEmpty(qaEmail) && !string.IsNullOrEmpty(qaPassword))
        {
            var qaUser = await userManager.FindByEmailAsync(qaEmail);

            if (qaUser != null)
            {
                logger.LogInformation("🔍 Found existing QA user - ID: {UserId}, Email: {Email}", qaUser.Id, qaUser.Email);
            }

            if (qaUser == null)
            {
                qaUser = new ApplicationUser
                {
                    Id = Guid.NewGuid().ToString(),
                    UserName = qaEmail,
                    Email = qaEmail,
                    EmailConfirmed = true,
                };
                var result = await userManager.CreateAsync(qaUser, qaPassword);

                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(qaUser, RoleNames.Admin);

                    var context = serviceProvider.GetRequiredService<SailboatNexusContext>();
                    var existingUser = await context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == qaUser.Id);
                    if (existingUser == null)
                    {
                        var user = new User
                        {
                            AspNetUserId = qaUser.Id,
                            Email = qaEmail,
                            FirstName = "QA",
                            LastName = "User",
                            IsActive = true,
                            CreatedDate = DateTime.UtcNow,
                            LastSyncedDate = DateTime.UtcNow
                        };
                        context.Users.Add(user);
                        await context.SaveChangesAsync();
                        logger.LogInformation($"✅ User record created in main database for: {qaEmail}");
                    }

                    logger.LogInformation($"✅ QA user created: {qaEmail}");
                }
                else
                {
                    logger.LogError("Failed to create QA user: {Errors}",
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
            else if (!await userManager.IsInRoleAsync(qaUser, RoleNames.Admin))
            {
                await userManager.AddToRoleAsync(qaUser, RoleNames.Admin);
                logger.LogInformation("Added Admin role to existing QA user");
            }
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error seeding default admin user");
    }
}

public partial class Program
{
    // Signal for gating LLM health monitor and auto-start services on migration completion
    public interface IMigrationReadySignal
    {
        Task WaitAsync(CancellationToken ct = default);

        /// <summary>
        /// Synchronous probe — returns true once <see cref="MigrationReadySignal.SignalReady"/>
        /// has been called (i.e. EF migrations applied successfully). Used by the
        /// container healthcheck to refuse the "healthy" state until the schema is
        /// in place; otherwise compose treats an empty-schema backend as ready and
        /// dependent services start hitting tables that don't exist yet.
        /// </summary>
        bool IsReady { get; }
    }

    public sealed class MigrationReadySignal : IMigrationReadySignal
    {
        private readonly TaskCompletionSource<bool> _tcs = new();

        public void SignalReady() => _tcs.TrySetResult(true);

        public Task WaitAsync(CancellationToken ct = default) => _tcs.Task.WaitAsync(ct);

        public bool IsReady => _tcs.Task.IsCompletedSuccessfully;
    }
}
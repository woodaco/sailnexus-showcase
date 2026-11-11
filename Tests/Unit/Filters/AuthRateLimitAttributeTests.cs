using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using System.Net;
using Xunit;

namespace SailNexus.Tests.Unit.Filters;

/// <summary>
/// Contract + mutation tests for <see cref="AuthRateLimitAttribute"/> and its six
/// pre-configured subclasses — the credential-stuffing / MFA-brute-force /
/// token-grinding gate in front of the entire auth surface.
///
/// Pinned here: both skip gates (test environment, config kill-switch), both
/// fail-open paths (no limiter registered, limiter throws), the CF-Connecting-IP
/// preference that keeps every public request from collapsing into one shared IP
/// bucket, the email-scoped key, the exact 429 envelope + headers, and the exact
/// <see cref="RateLimitRule"/> each subclass builds.
/// </summary>
public class AuthRateLimitAttributeTests
{
    private const string BlockedMessage = "Too many requests. Please try again later.";

    // ------------------------------------------------------------------ fakes

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "SailNexus.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    /// <summary>
    /// Response feature that actually retains OnStarting callbacks — the default
    /// <c>DefaultHttpContext</c> feature discards them, so the deferred
    /// X-RateLimit-* header write would never be observable.
    /// </summary>
    private sealed class CapturingResponseFeature : IHttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = new();

        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted { get; private set; }

        public void OnStarting(Func<object, Task> callback, object state) => _onStarting.Add((callback, state));
        public void OnCompleted(Func<object, Task> callback, object state) { }

        public async Task FireOnStartingAsync()
        {
            HasStarted = true;
            foreach (var (callback, state) in _onStarting)
            {
                await callback(state);
            }
        }
    }

    /// <summary>Counting next-delegate: records how many times the action ran.</summary>
    private sealed class NextSpy
    {
        public int Invocations { get; private set; }

        public ActionExecutionDelegate Delegate(ActionExecutingContext ctx) => () =>
        {
            Invocations++;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), ctx.Controller));
        };
    }

    private sealed class Harness
    {
        public required ActionExecutingContext Context { get; init; }
        public required NextSpy Next { get; init; }
        public required CapturingResponseFeature Response { get; init; }
        public required Mock<IRateLimitingService> Limiter { get; init; }
        public ActionExecutionDelegate NextDelegate => Next.Delegate(Context);
    }

    // ---------------------------------------------------------------- builders

    private static RateLimitResult Allowed(int remaining = 4) => new()
    {
        IsAllowed = true,
        Limit = 5,
        Remaining = remaining,
        ResetTime = DateTime.UtcNow.AddMinutes(15),
    };

    private static RateLimitResult Blocked(DateTime? resetTime = null) => new()
    {
        IsAllowed = false,
        Limit = 5,
        Remaining = 0,
        ResetTime = resetTime ?? DateTime.UtcNow.AddMinutes(15),
    };

    private static Harness BuildHarness(
        string environmentName = "Production",
        Dictionary<string, string?>? configuration = null,
        bool registerLimiter = true,
        string? remoteIp = "9.9.9.9",
        string? cfConnectingIp = null,
        IDictionary<string, object?>? actionArguments = null)
    {
        var limiter = new Mock<IRateLimitingService>(MockBehavior.Strict);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment { EnvironmentName = environmentName });
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(configuration ?? new Dictionary<string, string?>())
            .Build());
        if (registerLimiter)
        {
            services.AddSingleton(limiter.Object);
        }

        var responseFeature = new CapturingResponseFeature();
        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature());
        features.Set<IHttpResponseFeature>(responseFeature);

        var httpContext = new DefaultHttpContext(features)
        {
            RequestServices = services.BuildServiceProvider(),
        };
        httpContext.Request.Path = "/api/auth/login";
        if (remoteIp != null)
        {
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        }
        if (cfConnectingIp != null)
        {
            httpContext.Request.Headers["CF-Connecting-IP"] = cfConnectingIp;
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            actionArguments ?? new Dictionary<string, object?>(),
            controller: new object());

        return new Harness
        {
            Context = context,
            Next = new NextSpy(),
            Response = responseFeature,
            Limiter = limiter,
        };
    }

    private static void SetupCheck(Harness h, RateLimitResult result)
    {
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private static object? Prop(object body, string name)
    {
        var property = body.GetType().GetProperty(name);
        return property?.GetValue(body);
    }

    private static bool HasProp(object body, string name) => body.GetType().GetProperty(name) != null;

    private static object AssertTooManyRequests(ActionExecutingContext context)
    {
        var objectResult = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, objectResult.StatusCode);
        Assert.Equal(429, objectResult.StatusCode);
        Assert.NotNull(objectResult.Value);
        return objectResult.Value!;
    }

    // ------------------------------------------------------- environment gate

    [Theory]
    [InlineData("Testing")]
    [InlineData("E2E")]
    public async Task OnActionExecutionAsync_TestEnvironment_SkipsTheLimiterEntirely(string environmentName)
    {
        var h = BuildHarness(environmentName: environmentName);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
        h.Limiter.Verify(
            x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task OnActionExecutionAsync_NonTestEnvironment_ConsultsTheLimiterExactlyOnce(string environmentName)
    {
        var h = BuildHarness(environmentName: environmentName);
        SetupCheck(h, Allowed());

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        h.Limiter.Verify(
            x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ------------------------------------------------------------ config gate

    [Theory]
    [InlineData("FALSE")]
    [InlineData("false")]
    [InlineData("False")]
    public async Task OnActionExecutionAsync_KillSwitchOff_SkipsTheLimiterCaseInsensitively(string value)
    {
        var h = BuildHarness(configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:EnableRateLimiting"] = value,
        });

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
        h.Limiter.Verify(
            x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("")]
    [InlineData("no")]
    public async Task OnActionExecutionAsync_KillSwitchAnythingButFalse_StillConsultsTheLimiter(string value)
    {
        var h = BuildHarness(configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:EnableRateLimiting"] = value,
        });
        SetupCheck(h, Allowed());

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        h.Limiter.Verify(
            x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnActionExecutionAsync_KillSwitchAbsent_DefaultsToEnforcing()
    {
        var h = BuildHarness();
        SetupCheck(h, Blocked());

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(0, h.Next.Invocations);
        AssertTooManyRequests(h.Context);
    }

    // -------------------------------------------------------------- fail-open

    [Fact]
    public async Task OnActionExecutionAsync_NoLimiterRegistered_FailsOpen()
    {
        var h = BuildHarness(registerLimiter: false);

        await new RegisterRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
        Assert.Equal(200, h.Context.HttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_LimiterThrows_FailsOpenAndDoesNotSetAResult()
    {
        var h = BuildHarness();
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("redis down"));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
        Assert.Equal(200, h.Context.HttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_RecordRequestThrows_StillFailsOpen()
    {
        var h = BuildHarness();
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("redis timeout"));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
    }

    // ----------------------------------------------------------- blocked path

    [Fact]
    public async Task OnActionExecutionAsync_Blocked_ShortCircuitsWithTheExact429Envelope()
    {
        var h = BuildHarness();
        SetupCheck(h, Blocked(DateTime.UtcNow.AddMinutes(15)));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        var body = AssertTooManyRequests(h.Context);
        Assert.Equal(false, Prop(body, "success"));
        Assert.Equal(BlockedMessage, Prop(body, "message"));
        Assert.Equal("RATE_LIMIT_EXCEEDED", Prop(body, "errorCode"));
        Assert.Equal("login", Prop(body, "policy"));
        Assert.Equal(0, h.Next.Invocations);
        h.Limiter.Verify(
            x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task OnActionExecutionAsync_Blocked_WritesTheExactRateLimitHeaders()
    {
        var resetTime = DateTime.UtcNow.AddMinutes(15);
        var h = BuildHarness();
        SetupCheck(h, Blocked(resetTime));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        var headers = h.Context.HttpContext.Response.Headers;
        Assert.Equal(429, h.Context.HttpContext.Response.StatusCode);
        Assert.Equal("5", headers["X-RateLimit-Limit"]);
        Assert.Equal("0", headers["X-RateLimit-Remaining"]);
        Assert.Equal("login", headers["X-RateLimit-Policy"]);
        Assert.Equal(
            new DateTimeOffset(resetTime).ToUnixTimeSeconds().ToString(),
            headers["X-RateLimit-Reset"]);
        Assert.True(headers.ContainsKey("Retry-After"));
    }

    [Fact]
    public async Task OnActionExecutionAsync_BlockedWithPastResetTime_OmitsRetryAfterAndFallsBackToTheWindow()
    {
        var h = BuildHarness();
        SetupCheck(h, Blocked(DateTime.UtcNow.AddMinutes(-1)));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.False(h.Context.HttpContext.Response.Headers.ContainsKey("Retry-After"));
        var body = AssertTooManyRequests(h.Context);
        // 15-minute login window expressed in seconds.
        Assert.Equal(900, Prop(body, "retryAfterSeconds"));
    }

    [Fact]
    public async Task OnActionExecutionAsync_BlockedWithFutureResetTime_ReportsRemainingSecondsInBodyAndHeader()
    {
        var h = BuildHarness();
        SetupCheck(h, Blocked(DateTime.UtcNow.AddSeconds(120)));

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        var body = AssertTooManyRequests(h.Context);
        var retryAfterSeconds = Assert.IsType<int>(Prop(body, "retryAfterSeconds"));
        // Truncating cast of a ~120s span; never the 900s window fallback.
        Assert.InRange(retryAfterSeconds, 115, 120);
        Assert.Equal(
            retryAfterSeconds.ToString(),
            h.Context.HttpContext.Response.Headers["Retry-After"]);
    }

    // ------------------------------------------------------------- key format

    [Fact]
    public async Task OnActionExecutionAsync_IpOnlyPolicy_BuildsIpScopedKey()
    {
        var h = BuildHarness(remoteIp: "9.9.9.9");
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:login:ip:9.9.9.9", key);
    }

    [Fact]
    public async Task OnActionExecutionAsync_CloudflareHeaderPresent_WinsOverRemoteIpAndIsTrimmed()
    {
        var h = BuildHarness(remoteIp: "127.0.0.1", cfConnectingIp: "  203.0.113.7  ");
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:login:ip:203.0.113.7", key);
    }

    [Fact]
    public async Task OnActionExecutionAsync_WhitespaceOnlyCloudflareHeader_FallsBackToRemoteIp()
    {
        var h = BuildHarness(remoteIp: "10.0.0.4", cfConnectingIp: "   ");
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:login:ip:10.0.0.4", key);
    }

    [Fact]
    public async Task OnActionExecutionAsync_NoIpAtAll_UsesTheUnknownBucket()
    {
        var h = BuildHarness(remoteIp: null);
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:login:ip:unknown", key);
    }

    private sealed class EmailRequest
    {
        public string? Email { get; set; }
    }

    private sealed class NoEmailRequest
    {
        public string? Address { get; set; }
    }

    [Fact]
    public async Task OnActionExecutionAsync_EmailKeyPolicy_AppendsLowercasedTrimmedEmail()
    {
        var h = BuildHarness(actionArguments: new Dictionary<string, object?>
        {
            ["request"] = new EmailRequest { Email = "  User@Example.COM " },
        });
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new PasswordResetRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:password_reset:ip:9.9.9.9:email:user@example.com", key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task OnActionExecutionAsync_EmailKeyPolicyWithBlankEmail_FallsBackToTheIpOnlyKey(string? email)
    {
        var h = BuildHarness(actionArguments: new Dictionary<string, object?>
        {
            ["request"] = new EmailRequest { Email = email },
        });
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new PasswordResetRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:password_reset:ip:9.9.9.9", key);
    }

    [Fact]
    public async Task OnActionExecutionAsync_EmailKeyPolicyWithoutAnEmailProperty_FallsBackToTheIpOnlyKey()
    {
        var h = BuildHarness(actionArguments: new Dictionary<string, object?>
        {
            ["null"] = null,
            ["request"] = new NoEmailRequest { Address = "nope@example.com" },
        });
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new EmailVerificationRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:email_verification:ip:9.9.9.9", key);
    }

    [Fact]
    public async Task OnActionExecutionAsync_IpOnlyPolicy_IgnoresAnEmailArgument()
    {
        var h = BuildHarness(actionArguments: new Dictionary<string, object?>
        {
            ["request"] = new EmailRequest { Email = "user@example.com" },
        });
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:login:ip:9.9.9.9", key);
    }

    // ------------------------------------------------------- rule per subclass

    public static TheoryData<AuthRateLimitAttribute, string, int, int> SubclassRules() => new()
    {
        { new LoginRateLimitAttribute(), "login", 5, 15 },
        { new RegisterRateLimitAttribute(), "register", 3, 60 },
        { new PasswordResetRateLimitAttribute(), "password_reset", 3, 60 },
        { new MfaRateLimitAttribute(), "mfa_verification", 5, 15 },
        { new RefreshTokenRateLimitAttribute(), "refresh_token", 10, 1 },
        { new EmailVerificationRateLimitAttribute(), "email_verification", 3, 60 },
    };

    [Theory]
    [MemberData(nameof(SubclassRules))]
    public async Task OnActionExecutionAsync_EachSubclass_BuildsItsExactRule(
        AuthRateLimitAttribute attribute, string policy, int limit, int windowMinutes)
    {
        var h = BuildHarness();
        RateLimitRule? rule = null;
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, r, _) => { key = k; rule = r; })
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await attribute.OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.NotNull(rule);
        Assert.Equal(policy, rule!.Name);
        Assert.Equal(limit, rule.Limit);
        Assert.Equal(TimeSpan.FromMinutes(windowMinutes), rule.Window);
        Assert.Equal(RateLimitType.SlidingWindow, rule.Type);
        Assert.Equal(RateLimitScope.IpAddress, rule.Scope);
        Assert.Equal(RateLimitAction.Block, rule.Action);
        Assert.Equal(100, rule.Priority);
        Assert.Equal($"auth:{policy}:ip:9.9.9.9", key);
    }

    [Theory]
    [MemberData(nameof(SubclassRules))]
    public async Task OnActionExecutionAsync_EachSubclass_ReportsItsOwnPolicyAndLimitWhenBlocked(
        AuthRateLimitAttribute attribute, string policy, int limit, int windowMinutes)
    {
        var h = BuildHarness();
        SetupCheck(h, Blocked(DateTime.UtcNow.AddMinutes(-1)));

        await attribute.OnActionExecutionAsync(h.Context, h.NextDelegate);

        var body = AssertTooManyRequests(h.Context);
        Assert.Equal(policy, Prop(body, "policy"));
        Assert.Equal(windowMinutes * 60, Prop(body, "retryAfterSeconds"));
        Assert.Equal(limit.ToString(), h.Context.HttpContext.Response.Headers["X-RateLimit-Limit"]);
        Assert.Equal(policy, h.Context.HttpContext.Response.Headers["X-RateLimit-Policy"]);
    }

    // ----------------------------------------------------------- allowed path

    [Fact]
    public async Task OnActionExecutionAsync_Allowed_RecordsTheRequestWithTheSameKeyAndRule()
    {
        var h = BuildHarness();
        string? checkKey = null;
        RateLimitRule? checkRule = null;
        string? recordKey = null;
        RateLimitRule? recordRule = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, r, _) => { checkKey = k; checkRule = r; })
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, r, _) => { recordKey = k; recordRule = r; })
            .Returns(Task.CompletedTask);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
        Assert.Equal("auth:login:ip:9.9.9.9", recordKey);
        Assert.Equal(checkKey, recordKey);
        Assert.Same(checkRule, recordRule);
        h.Limiter.Verify(
            x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(4, "3")]
    [InlineData(1, "0")]
    [InlineData(0, "0")] // clamped by Math.Max — never "-1"
    public async Task OnActionExecutionAsync_Allowed_DeferredHeadersDecrementRemainingWithoutGoingNegative(
        int remaining, string expectedRemainingHeader)
    {
        var result = Allowed(remaining);
        var h = BuildHarness();
        SetupCheck(h, result);

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        // Headers are written from an OnStarting callback, so nothing is set yet.
        Assert.False(h.Context.HttpContext.Response.Headers.ContainsKey("X-RateLimit-Limit"));

        await h.Response.FireOnStartingAsync();

        var headers = h.Context.HttpContext.Response.Headers;
        Assert.Equal("5", headers["X-RateLimit-Limit"]);
        Assert.Equal(expectedRemainingHeader, headers["X-RateLimit-Remaining"]);
        Assert.Equal("login", headers["X-RateLimit-Policy"]);
        Assert.Equal(
            new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString(),
            headers["X-RateLimit-Reset"]);
    }

    [Fact]
    public async Task OnActionExecutionAsync_Allowed_DeferredHeadersDoNotOverwriteHeadersTheActionAlreadySet()
    {
        var h = BuildHarness();
        SetupCheck(h, Allowed(4));
        h.Context.HttpContext.Response.Headers["X-RateLimit-Limit"] = "999";
        h.Context.HttpContext.Response.Headers["X-RateLimit-Remaining"] = "888";

        await new LoginRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);
        await h.Response.FireOnStartingAsync();

        Assert.Equal("999", h.Context.HttpContext.Response.Headers["X-RateLimit-Limit"]);
        Assert.Equal("888", h.Context.HttpContext.Response.Headers["X-RateLimit-Remaining"]);
    }

    // ------------------------------------------- RefreshToken config override

    [Fact]
    public async Task RefreshToken_ConfiguredLimitAndWindow_OverrideTheDefaults()
    {
        var h = BuildHarness(configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:RefreshToken:PermitLimit"] = "50",
            ["RateLimiting:RefreshToken:WindowMinutes"] = "7",
        });
        RateLimitRule? rule = null;
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, r, _) => { key = k; rule = r; })
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.NotNull(rule);
        Assert.Equal("refresh_token", rule!.Name);
        Assert.Equal(50, rule.Limit);
        Assert.Equal(TimeSpan.FromMinutes(7), rule.Window);
        Assert.Equal(RateLimitScope.IpAddress, rule.Scope);
        Assert.Equal("auth:refresh_token:ip:9.9.9.9", key);
        Assert.Equal(1, h.Next.Invocations);
    }

    [Theory]
    [InlineData("50", null, 1)]
    [InlineData("50", "0", 1)]
    [InlineData("50", "abc", 1)]
    [InlineData("50", "3", 3)]
    public async Task RefreshToken_InvalidWindow_FallsBackToOneMinute(
        string permitLimit, string? windowMinutes, int expectedWindowMinutes)
    {
        var config = new Dictionary<string, string?>
        {
            ["RateLimiting:RefreshToken:PermitLimit"] = permitLimit,
        };
        if (windowMinutes != null)
        {
            config["RateLimiting:RefreshToken:WindowMinutes"] = windowMinutes;
        }

        var h = BuildHarness(configuration: config);
        RateLimitRule? rule = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((_, r, _) => rule = r)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.NotNull(rule);
        Assert.Equal(50, rule!.Limit);
        Assert.Equal(TimeSpan.FromMinutes(expectedWindowMinutes), rule.Window);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task RefreshToken_InvalidPermitLimit_FallsBackToTheBaseRule(string permitLimit)
    {
        var h = BuildHarness(configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:RefreshToken:PermitLimit"] = permitLimit,
            ["RateLimiting:RefreshToken:WindowMinutes"] = "7",
        });
        RateLimitRule? rule = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((_, r, _) => rule = r)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.NotNull(rule);
        Assert.Equal(10, rule!.Limit);
        Assert.Equal(TimeSpan.FromMinutes(1), rule.Window);
    }

    [Fact]
    public async Task RefreshToken_OverrideBlocked_ReturnsA429WithoutARetryAfterSecondsField()
    {
        var h = BuildHarness(configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:RefreshToken:PermitLimit"] = "50",
        });
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Blocked());

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        var body = AssertTooManyRequests(h.Context);
        Assert.Equal(false, Prop(body, "success"));
        Assert.Equal(BlockedMessage, Prop(body, "message"));
        Assert.Equal("RATE_LIMIT_EXCEEDED", Prop(body, "errorCode"));
        Assert.Equal("refresh_token", Prop(body, "policy"));
        // The override path deliberately emits no retryAfterSeconds and no headers.
        Assert.False(HasProp(body, "retryAfterSeconds"));
        Assert.False(h.Context.HttpContext.Response.Headers.ContainsKey("X-RateLimit-Limit"));
        Assert.Equal(0, h.Next.Invocations);
    }

    [Fact]
    public async Task RefreshToken_OverrideWithNoLimiterRegistered_FailsOpen()
    {
        var h = BuildHarness(registerLimiter: false, configuration: new Dictionary<string, string?>
        {
            ["RateLimiting:RefreshToken:PermitLimit"] = "50",
        });

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal(1, h.Next.Invocations);
        Assert.Null(h.Context.Result);
    }

    [Fact]
    public async Task RefreshToken_OverrideUsesRemoteIpOnly_IgnoringCloudflareHeader()
    {
        // NOTE: pins current behaviour — ApplyOverride reads Connection.RemoteIpAddress
        // directly instead of GetClientIpAddress, so CF-Connecting-IP does NOT apply here.
        var h = BuildHarness(
            remoteIp: "127.0.0.1",
            cfConnectingIp: "203.0.113.7",
            configuration: new Dictionary<string, string?>
            {
                ["RateLimiting:RefreshToken:PermitLimit"] = "50",
            });
        string? key = null;
        h.Limiter
            .Setup(x => x.CheckRateLimitAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Callback<string, RateLimitRule, CancellationToken>((k, _, _) => key = k)
            .ReturnsAsync(Allowed());
        h.Limiter
            .Setup(x => x.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await new RefreshTokenRateLimitAttribute().OnActionExecutionAsync(h.Context, h.NextDelegate);

        Assert.Equal("auth:refresh_token:ip:127.0.0.1", key);
    }
}

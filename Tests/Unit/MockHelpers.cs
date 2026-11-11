using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Hubs;
using SailNexus.Models.Auth;
using System.Linq.Expressions;
using System.Security.Claims;

namespace SailNexus.Tests.Unit;

/// <summary>
/// Helper methods for creating common mocks used across unit tests
/// </summary>
public static class MockHelpers
{
    #region Logger Mocks

    public static Mock<ILogger<T>> CreateLogger<T>()
    {
        return new Mock<ILogger<T>>();
    }

    public static void VerifyLogCalled<T>(Mock<ILogger<T>> logger, LogLevel level, string messageContains)
    {
        logger.Verify(
            x => x.Log(
                level,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains(messageContains)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    public static void VerifyLogErrorCalled<T>(Mock<ILogger<T>> logger, string messageContains)
    {
        VerifyLogCalled(logger, LogLevel.Error, messageContains);
    }

    public static void VerifyLogWarningCalled<T>(Mock<ILogger<T>> logger, string messageContains)
    {
        VerifyLogCalled(logger, LogLevel.Warning, messageContains);
    }

    #endregion

    #region Identity Mocks

    /// <summary>
    /// Creates a mock UserManager for ApplicationUser
    /// </summary>
    /// <summary>
    /// S20: the real <see cref="SailNexus.Services.Users.AccountAccessPolicy"/> (the one
    /// account-state truth) over a fresh in-memory IdentityContext unless one is given,
    /// with mocked session/JWT revocation unless given.
    /// </summary>
    public static SailNexus.Services.Users.AccountAccessPolicy CreateAccountAccessPolicy(
        SailNexus.Data.IdentityContext? identityContext = null,
        SailNexus.Services.Users.IAuthSessionTrackingService? sessionTracking = null,
        SailNexus.Services.Users.IJwtRevocationStore? jwtRevocationStore = null,
        Microsoft.Extensions.Caching.Memory.IMemoryCache? cache = null)
    {
        identityContext ??= new SailNexus.Data.IdentityContext(
            new DbContextOptionsBuilder<SailNexus.Data.IdentityContext>()
                .UseInMemoryDatabase($"AccountAccess_{Guid.NewGuid()}")
                .Options);
        return new SailNexus.Services.Users.AccountAccessPolicy(
            identityContext,
            cache ?? new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            sessionTracking ?? new Mock<SailNexus.Services.Users.IAuthSessionTrackingService>().Object,
            jwtRevocationStore ?? new Mock<SailNexus.Services.Users.IJwtRevocationStore>().Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<SailNexus.Services.Users.AccountAccessPolicy>.Instance);
    }

    public static Mock<UserManager<ApplicationUser>> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var mockUserManager = new Mock<UserManager<ApplicationUser>>(
            store.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<IPasswordHasher<ApplicationUser>>().Object,
            new IUserValidator<ApplicationUser>[0],
            new IPasswordValidator<ApplicationUser>[0],
            new Mock<ILookupNormalizer>().Object,
            new Mock<IdentityErrorDescriber>().Object,
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<UserManager<ApplicationUser>>>().Object);

        return mockUserManager;
    }

    /// <summary>
    /// Creates a mock SignInManager for ApplicationUser
    /// </summary>
    public static Mock<SignInManager<ApplicationUser>> CreateMockSignInManager(UserManager<ApplicationUser> userManager)
    {
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>();
        var options = new Mock<IOptions<IdentityOptions>>();
        var logger = new Mock<ILogger<SignInManager<ApplicationUser>>>();
        var schemes = new Mock<IAuthenticationSchemeProvider>();
        var confirmation = new Mock<IUserConfirmation<ApplicationUser>>();

        var mockSignInManager = new Mock<SignInManager<ApplicationUser>>(
            userManager,
            contextAccessor.Object,
            claimsFactory.Object,
            options.Object,
            logger.Object,
            schemes.Object,
            confirmation.Object);

        return mockSignInManager;
    }

    #endregion

    #region HttpContext Mocks

    public static ControllerContext CreateControllerContext(int userId = 1, string email = "test@example.com")
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, "User")
        };

        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext
        {
            User = principal
        };

        return new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    public static ControllerContext CreateAdminControllerContext(int userId = 1, string email = "admin@example.com")
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, "Admin")
        };

        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext
        {
            User = principal
        };

        return new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    public static ControllerContext CreateUnauthenticatedControllerContext()
    {
        var httpContext = new DefaultHttpContext();
        return new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    #endregion

    #region SignalR Mocks

    public static Mock<IHubContext<T>> CreateHubContext<T>() where T : Hub
    {
        var mockClients = new Mock<IHubClients>();
        var mockClientProxy = new Mock<IClientProxy>();

        mockClients.Setup(c => c.All).Returns(mockClientProxy.Object);
        mockClients.Setup(c => c.Group(It.IsAny<string>())).Returns(mockClientProxy.Object);
        mockClients.Setup(c => c.User(It.IsAny<string>())).Returns(mockClientProxy.Object);

        var mockHubContext = new Mock<IHubContext<T>>();
        mockHubContext.Setup(c => c.Clients).Returns(mockClients.Object);

        return mockHubContext;
    }

    public static Mock<IHubContext<ScraperHub>> CreateScraperHubContext()
    {
        return CreateHubContext<ScraperHub>();
    }

    public static Mock<IHubContext<NotificationHub>> CreateNotificationHubContext()
    {
        return CreateHubContext<NotificationHub>();
    }

    #endregion

    #region HttpClient Mocks

    public static Mock<IHttpClientFactory> CreateHttpClientFactory(HttpResponseMessage response)
    {
        var mockHandler = new MockHttpMessageHandler(response);
        var httpClient = new HttpClient(mockHandler);

        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        return mockFactory;
    }

    public static Mock<IHttpClientFactory> CreateHttpClientFactoryWithException(Exception exception)
    {
        var mockHandler = new MockHttpMessageHandler(exception);
        var httpClient = new HttpClient(mockHandler);

        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        return mockFactory;
    }

    #endregion

    #region Generic Mock Helpers

    public static void SetupAsyncMethod<T, TResult>(Mock<T> mock, Func<T, Task<TResult>> method, TResult result) where T : class
    {
        mock.Setup(m => method(m)).ReturnsAsync(result);
    }

    public static void SetupAsyncVoidMethod<T>(Mock<T> mock, Expression<Func<T, Task>> method) where T : class
    {
        mock.Setup(method).Returns(Task.CompletedTask);
    }

    #endregion

    #region DbContext Mocks

    /// <summary>
    /// Creates a mock DbSet for testing with EF Core
    /// </summary>
    public static Mock<DbSet<T>> CreateMockDbSet<T>(IQueryable<T> data) where T : class
    {
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(new TestAsyncQueryProvider<T>(data.Provider));
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(data.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(data.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(data.GetEnumerator());

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(new TestAsyncEnumerator<T>(data.GetEnumerator()));

        return mockSet;
    }

    #endregion
}

/// <summary>
/// Async query provider for testing EF Core async queries
/// </summary>
internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal TestAsyncQueryProvider(IQueryProvider inner)
    {
        _inner = inner;
    }

    public IQueryable CreateQuery(Expression expression)
    {
        return new TestAsyncEnumerable<TEntity>(expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new TestAsyncEnumerable<TElement>(expression);
    }

    public object? Execute(Expression expression)
    {
        return _inner.Execute(expression);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        return _inner.Execute<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var executeMethod = typeof(IQueryProvider).GetMethod(nameof(IQueryProvider.Execute), 1, new[] { typeof(Expression) });
        if (executeMethod == null)
            throw new InvalidOperationException("Execute method not found");

        var genericExecuteMethod = executeMethod.MakeGenericMethod(resultType);
        var result = genericExecuteMethod.Invoke(_inner, new object[] { expression });

        return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, new[] { result })!;
    }
}

/// <summary>
/// Async enumerable for testing EF Core async queries
/// </summary>
internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    public TestAsyncEnumerable(Expression expression) : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
}

/// <summary>
/// Async enumerator for testing EF Core async queries
/// </summary>
internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    public TestAsyncEnumerator(IEnumerator<T> inner)
    {
        _inner = inner;
    }

    public T Current => _inner.Current;

    public ValueTask<bool> MoveNextAsync() => new ValueTask<bool>(_inner.MoveNext());

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return new ValueTask();
    }
}

/// <summary>
/// Mock HTTP message handler for testing HTTP client calls
/// </summary>
public class MockHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage? _response;
    private readonly Exception? _exception;
    private readonly Func<HttpResponseMessage>? _responseFactory;
    private readonly Func<Task<HttpResponseMessage>>? _asyncResponseFactory;

    public MockHttpMessageHandler(HttpResponseMessage response)
    {
        _response = response;
    }

    public MockHttpMessageHandler(Exception exception)
    {
        _exception = exception;
    }

    public MockHttpMessageHandler(Func<HttpResponseMessage> responseFactory)
    {
        _responseFactory = responseFactory;
    }

    public MockHttpMessageHandler(Func<Task<HttpResponseMessage>> asyncResponseFactory)
    {
        _asyncResponseFactory = asyncResponseFactory;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_exception != null)
        {
            throw _exception;
        }

        if (_asyncResponseFactory != null)
        {
            return await _asyncResponseFactory();
        }

        if (_responseFactory != null)
        {
            return _responseFactory();
        }

        return _response!;
    }
}

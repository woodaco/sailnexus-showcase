using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using Xunit;

namespace SailNexus.Tests.Unit;

/// <summary>
/// Base class for all unit tests providing common setup and utilities
/// </summary>
public abstract class TestBase : IDisposable
{
    protected readonly SailboatNexusContext DbContext;
    protected readonly IdentityContext IdentityContext;
    private bool _disposed;

    protected TestBase()
    {
        var sailNexusOptions = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"SailNexusTest_{Guid.NewGuid()}")
            .Options;

        var identityOptions = new DbContextOptionsBuilder<IdentityContext>()
            .UseInMemoryDatabase($"IdentityTest_{Guid.NewGuid()}")
            .Options;

        DbContext = new SailboatNexusContext(sailNexusOptions);
        IdentityContext = new IdentityContext(identityOptions);

        // Ensure databases are created
        DbContext.Database.EnsureCreated();
        IdentityContext.Database.EnsureCreated();
    }

    /// <summary>
    /// Creates a mock logger for the specified type
    /// </summary>
    protected Mock<ILogger<T>> CreateMockLogger<T>()
    {
        return new Mock<ILogger<T>>();
    }

    /// <summary>
    /// Creates a mock logger factory
    /// </summary>
    protected Mock<ILoggerFactory> CreateMockLoggerFactory()
    {
        var mockFactory = new Mock<ILoggerFactory>();
        mockFactory
            .Setup(f => f.CreateLogger(It.IsAny<string>()))
            .Returns(new Mock<ILogger>().Object);
        return mockFactory;
    }

    /// <summary>
    /// Verifies that an action throws a specific exception
    /// </summary>
    protected async Task AssertThrowsAsync<TException>(Func<Task> action) where TException : Exception
    {
        await Assert.ThrowsAsync<TException>(action);
    }

    /// <summary>
    /// Verifies that an action throws an ArgumentNullException for a specific parameter
    /// </summary>
    protected async Task AssertThrowsArgumentNullAsync(Func<Task> action, string paramName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(action);
        Assert.Equal(paramName, exception.ParamName);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                DbContext?.Dispose();
                IdentityContext?.Dispose();
            }
            _disposed = true;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Base class for async test collections to manage shared context
/// </summary>
[CollectionDefinition("Sequential", DisableParallelization = true)]
public class SequentialTestCollection { }

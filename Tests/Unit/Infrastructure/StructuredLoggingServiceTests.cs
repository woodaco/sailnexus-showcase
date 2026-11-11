using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Infrastructure;
using SailNexus.Monitoring;
using System.Collections;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// Regression tests for StructuredLoggingService.
///
/// Guards against the "{@LogEntry} renders as SailNexus.Infrastructure.StructuredLogEntry"
/// bug that occurs when no structured-logging provider (Serilog) is wired up. The test
/// asserts that LogEntry is passed to ILogger as an actual object (not a ToString() string),
/// so whichever provider is configured can destructure it.
/// </summary>
public class StructuredLoggingServiceTests
{
    private readonly CapturingLogger<StructuredLoggingService> _capturingLogger = new();
    private readonly StructuredLoggingService _service;

    public StructuredLoggingServiceTests()
    {
        var metrics = new Mock<IMetricsService>();
        var httpContext = new Mock<IHttpContextAccessor>();
        httpContext.Setup(h => h.HttpContext).Returns((HttpContext?)null);

        _service = new StructuredLoggingService(_capturingLogger, metrics.Object, httpContext.Object);
    }

    [Fact]
    public void LogBusinessOperation_PassesLogEntryAsObject_NotToStringFallback()
    {
        _service.LogBusinessOperation(
            operation: "TestOp",
            component: "TestComponent",
            level: LogLevel.Information,
            message: "Test message");

        var entry = Assert.Single(_capturingLogger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);

        var logEntryValue = GetStateValue(entry.State, "@LogEntry");
        Assert.NotNull(logEntryValue);
        Assert.IsType<StructuredLogEntry>(logEntryValue);

        var typed = (StructuredLogEntry)logEntryValue!;
        Assert.Equal("TestComponent", typed.Component);
        Assert.Equal("TestOp", typed.Operation);
    }


    [Fact]
    public void LogApiRequest_PassesLogEntryAsObject_NotToStringFallback()
    {
        _service.LogApiRequest("GET", "/api/test", 200, 42.0);

        var entry = Assert.Single(_capturingLogger.Entries);
        var logEntryValue = GetStateValue(entry.State, "@LogEntry");
        Assert.IsType<StructuredLogEntry>(logEntryValue);
    }

    [Fact]
    public void LogSecurityEvent_PassesLogEntryAsObject_NotToStringFallback()
    {
        _service.LogSecurityEvent(
            eventType: "TestEvent",
            userId: "user-1",
            ipAddress: "127.0.0.1",
            userAgent: "test-agent",
            success: true);

        var entry = Assert.Single(_capturingLogger.Entries);
        var logEntryValue = GetStateValue(entry.State, "@LogEntry");
        Assert.IsType<StructuredLogEntry>(logEntryValue);
    }

    [Fact]
    public void LogExternalServiceCall_PassesLogEntryAsObject_NotToStringFallback()
    {
        _service.LogExternalServiceCall(
            serviceName: "Stripe",
            operation: "ListProducts",
            durationMs: 123.4,
            success: true);

        var entry = Assert.Single(_capturingLogger.Entries);
        var logEntryValue = GetStateValue(entry.State, "@LogEntry");
        Assert.IsType<StructuredLogEntry>(logEntryValue);
    }

    /// <summary>
    /// ILogger passes state as FormattedLogValues implementing
    /// IReadOnlyList&lt;KeyValuePair&lt;string, object&gt;&gt;. Scan for the named placeholder
    /// and return its raw value. Note: object (not object?) due to generic variance.
    /// </summary>
    private static object? GetStateValue(object? state, string key)
    {
        if (state is IEnumerable<KeyValuePair<string, object>> kvps)
        {
            foreach (var kvp in kvps)
            {
                if (kvp.Key == key) return kvp.Value;
            }
        }
        return null;
    }

    /// <summary>
    /// Minimal ILogger that captures every log call with the raw state object so we can
    /// inspect placeholder values before any provider formats them.
    /// </summary>
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new LogEntry(logLevel, state!, exception, formatter(state, exception)));
        }

        public record LogEntry(LogLevel Level, object State, Exception? Exception, string FormattedMessage);
    }
}

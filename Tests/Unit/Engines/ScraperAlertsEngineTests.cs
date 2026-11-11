using SailNexus.DTOs.Notifications;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for ScraperAlertsEngine - evaluates alert conditions for scraper monitoring.
/// ScraperAlertsEngine is pure business logic with NO dependencies - instantiated directly.
/// </summary>
public class ScraperAlertsEngineTests : TestBase
{
    private readonly ScraperAlertsEngine _sut;

    public ScraperAlertsEngineTests()
    {
        _sut = new ScraperAlertsEngine();
    }

    #region EvaluateFailureRateCondition Tests

    [Fact]
    public void EvaluateFailureRateCondition_ZeroRuns_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 0, failedRuns: 0);

        Assert.False(result.IsTriggered, "Failure-rate alert must not trigger when there are zero runs to evaluate (no signal)");
        Assert.Contains("No runs available", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_FailureRateBelowThreshold_NotTriggered()
    {
        // Arrange - 20% failure rate, threshold at 50%
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 8, failedRuns: 2);

        Assert.False(result.IsTriggered, "20% failure rate must not trigger when threshold is 50% (rate is below threshold)");
        Assert.Contains("20.0%", result.Message);
        Assert.Contains("50", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_FailureRateAboveThreshold_Triggered()
    {
        // Arrange - 80% failure rate, threshold at 50%
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 2, failedRuns: 8);

        Assert.True(result.IsTriggered, "80% failure rate must trigger when threshold is 50% (rate exceeds threshold)");
        Assert.Contains("80.0%", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_FailureRateExactlyAtThreshold_NotTriggered()
    {
        // Arrange - 50% failure rate exactly at threshold (uses > not >=)
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 5, failedRuns: 5);

        // Assert - 50% is NOT > 50, so should not be triggered (boundary is strict-greater-than, not >=)
        Assert.False(result.IsTriggered, "Failure rate exactly equal to threshold (50%==50) must not trigger; comparison is strict >, not >=");
        Assert.Contains("50.0%", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_AllSuccessfulRuns_NotTriggered()
    {
        // Arrange - 0% failure rate
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 10);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 10, failedRuns: 0);

        Assert.False(result.IsTriggered, "0% failure rate (all successful) must never trigger a failure-rate alert regardless of threshold");
        Assert.Contains("0.0%", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_AllFailedRuns_Triggered()
    {
        // Arrange - 100% failure rate
        var alert = CreateAlert(id: 1, name: "High Failure Rate", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 0, failedRuns: 10);

        Assert.True(result.IsTriggered, "100% failure rate (all failed) must trigger the failure-rate alert above any non-100 threshold");
        Assert.Contains("100.0%", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_ResultMatchesAlertIdAndName()
    {
        var alert = CreateAlert(id: 42, name: "My Custom Alert", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 5, failedRuns: 5);

        Assert.Equal(42, result.AlertId);
        Assert.Equal("My Custom Alert", result.AlertName);
    }

    [Fact]
    public void EvaluateFailureRateCondition_SingleFailedRun_100PercentRate()
    {
        // Arrange - 1 failed run out of 1 total = 100%
        var alert = CreateAlert(id: 1, name: "Failure Alert", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 0, failedRuns: 1);

        Assert.True(result.IsTriggered, "Single failed run = 100% failure rate, which must trigger when threshold is 50%");
        Assert.Contains("100.0%", result.Message);
    }

    [Fact]
    public void EvaluateFailureRateCondition_SingleSuccessfulRun_0PercentRate()
    {
        // Arrange - 0 failed runs out of 1 total = 0%
        var alert = CreateAlert(id: 1, name: "Failure Alert", thresholdValue: 50);

        var result = _sut.EvaluateFailureRateCondition(alert, successfulRuns: 1, failedRuns: 0);

        Assert.False(result.IsTriggered, "Single successful run = 0% failure rate, which must not trigger any non-zero threshold");
        Assert.Contains("0.0%", result.Message);
    }

    #endregion

    #region EvaluateNoDataFoundCondition Tests

    [Fact]
    public void EvaluateNoDataFoundCondition_EmptyRunsList_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>();

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.False(result.IsTriggered, "No-data alert must not trigger when the recent-runs list is empty (no runs to evaluate)");
        Assert.Contains("No runs available", result.Message);
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_AllRunsHaveZeroItemsFound_Triggered()
    {
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 0),
            CreateRun(id: 2, itemsFound: 0),
            CreateRun(id: 3, itemsFound: 0)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.True(result.IsTriggered, "No-data alert must trigger when every recent run produced 0 items");
        Assert.Contains("3", result.Message);
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_SomeRunsHaveData_NotTriggered()
    {
        // Arrange - One run has data, others don't
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 0),
            CreateRun(id: 2, itemsFound: 5),
            CreateRun(id: 3, itemsFound: 0)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.False(result.IsTriggered, "No-data alert must not trigger when at least one recent run produced items (run 2 has 5 items)");
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_AllRunsHaveData_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 10),
            CreateRun(id: 2, itemsFound: 25),
            CreateRun(id: 3, itemsFound: 3)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.False(result.IsTriggered, "No-data alert must not trigger when every recent run found items");
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_SingleRunWithNoData_Triggered()
    {
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 0)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.True(result.IsTriggered, "No-data alert must trigger when the only recent run produced 0 items");
        Assert.Contains("1", result.Message);
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_ResultMatchesAlertIdAndName()
    {
        var alert = CreateAlert(id: 99, name: "Data Monitor", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 10)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.Equal(99, result.AlertId);
        Assert.Equal("Data Monitor", result.AlertName);
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_SingleRunWithData_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 1)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.False(result.IsTriggered, "Single run with even 1 item must not trigger no-data alert (any data is enough)");
    }

    [Fact]
    public void EvaluateNoDataFoundCondition_MessageContainsRunCount()
    {
        // Arrange - Verify the message includes the count of runs evaluated
        var alert = CreateAlert(id: 1, name: "No Data Alert", thresholdValue: 0);
        var recentRuns = new List<ScraperRun>
        {
            CreateRun(id: 1, itemsFound: 5),
            CreateRun(id: 2, itemsFound: 10),
            CreateRun(id: 3, itemsFound: 3),
            CreateRun(id: 4, itemsFound: 7),
            CreateRun(id: 5, itemsFound: 2)
        };

        var result = _sut.EvaluateNoDataFoundCondition(alert, recentRuns);

        Assert.Contains("5", result.Message); // "No data found in last 5 runs"
        Assert.False(result.IsTriggered, "Five runs all with data must not trigger the no-data alert");
    }

    #endregion

    #region EvaluateRuntimeExceededCondition Tests

    [Fact]
    public void EvaluateRuntimeExceededCondition_NullLastRun_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun: null);

        Assert.False(result.IsTriggered, "Runtime alert must not trigger when there is no last run to evaluate");
        Assert.Contains("No run data available", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_NullDuration_NotTriggered()
    {
        // Arrange - Run without EndTime means Duration is null
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = new ScraperRun
        {
            Id = 1,
            ScraperConfigurationId = 1,
            StartTime = DateTime.UtcNow.AddMinutes(-10),
            EndTime = null // Duration will be null
        };

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.False(result.IsTriggered, "Runtime alert must not trigger when EndTime is null (Duration unknown — run still in flight)");
        Assert.Contains("No run data available", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_RuntimeBelowThreshold_NotTriggered()
    {
        // Arrange - 10 minutes runtime, threshold at 30 minutes
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 10);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.False(result.IsTriggered, "10-min runtime must not trigger when threshold is 30 min (below threshold)");
        Assert.Contains("10.0", result.Message);
        Assert.Contains("30", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_RuntimeAboveThreshold_Triggered()
    {
        // Arrange - 45 minutes runtime, threshold at 30 minutes
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 45);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.True(result.IsTriggered, "45-min runtime must trigger when threshold is 30 min (above threshold)");
        Assert.Contains("45.0", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_RuntimeExactlyAtThreshold_NotTriggered()
    {
        // Arrange - 30 minutes runtime exactly at threshold (uses > not >=)
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 30);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        // Assert - 30 is NOT > 30, so should not be triggered (boundary is strict-greater-than, not >=)
        Assert.False(result.IsTriggered, "Runtime exactly equal to threshold (30==30) must not trigger; comparison is strict >, not >=");
        Assert.Contains("30.0", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_ResultMatchesAlertIdAndName()
    {
        var alert = CreateAlert(id: 77, name: "Long Run Monitor", thresholdValue: 60);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 15);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.Equal(77, result.AlertId);
        Assert.Equal("Long Run Monitor", result.AlertName);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_VeryLongRuntime_Triggered()
    {
        // Arrange - 120 minutes runtime, threshold at 30 minutes
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 120);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.True(result.IsTriggered, "120-min runtime must trigger when threshold is 30 min (4x over)");
        Assert.Contains("120.0", result.Message);
    }

    [Fact]
    public void EvaluateRuntimeExceededCondition_RuntimeJustAboveThreshold_Triggered()
    {
        // Arrange - 31 minutes runtime, threshold at 30 minutes
        var alert = CreateAlert(id: 1, name: "Runtime Alert", thresholdValue: 30);
        var lastRun = CreateRunWithDuration(id: 1, durationMinutes: 31);

        var result = _sut.EvaluateRuntimeExceededCondition(alert, lastRun);

        Assert.True(result.IsTriggered, "31-min runtime must trigger when threshold is 30 min (just over the boundary)");
    }

    #endregion

    #region EvaluateErrorThresholdCondition Tests

    [Fact]
    public void EvaluateErrorThresholdCondition_ZeroErrors_NotTriggered()
    {
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 0);

        Assert.False(result.IsTriggered, "Zero recent errors must not trigger an error-threshold alert with positive threshold");
        Assert.Contains("0", result.Message);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ErrorsBelowThreshold_NotTriggered()
    {
        // Arrange - 3 errors, threshold at 5
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 3);

        Assert.False(result.IsTriggered, "3 errors must not trigger error-threshold alert when threshold is 5 (below threshold)");
        Assert.Contains("3", result.Message);
        Assert.Contains("5", result.Message);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ErrorsAboveThreshold_Triggered()
    {
        // Arrange - 10 errors, threshold at 5
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 10);

        Assert.True(result.IsTriggered, "10 errors must trigger error-threshold alert when threshold is 5 (above threshold)");
        Assert.Contains("10", result.Message);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ErrorsExactlyAtThreshold_NotTriggered()
    {
        // Arrange - 5 errors exactly at threshold (uses > not >=)
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 5);

        // Assert - 5 is NOT > 5, so should not be triggered (boundary is strict-greater-than, not >=)
        Assert.False(result.IsTriggered, "Error count exactly equal to threshold (5==5) must not trigger; comparison is strict >, not >=");
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ErrorsJustAboveThreshold_Triggered()
    {
        // Arrange - 6 errors, threshold at 5
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 6);

        Assert.True(result.IsTriggered, "6 errors must trigger error-threshold alert when threshold is 5 (just above the boundary)");
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ResultMatchesAlertIdAndName()
    {
        var alert = CreateAlert(id: 55, name: "Error Monitor", thresholdValue: 10);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 3);

        Assert.Equal(55, result.AlertId);
        Assert.Equal("Error Monitor", result.AlertName);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_MessageContainsLast24h()
    {
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 5);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 2);

        Assert.Contains("last 24h", result.Message);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_LargeErrorCount_Triggered()
    {
        // Arrange - 1000 errors, threshold at 100
        var alert = CreateAlert(id: 1, name: "Error Alert", thresholdValue: 100);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 1000);

        Assert.True(result.IsTriggered, "1000 errors must trigger error-threshold alert when threshold is 100 (10x over)");
        Assert.Contains("1000", result.Message);
    }

    [Fact]
    public void EvaluateErrorThresholdCondition_ThresholdZero_AnyErrorTriggers()
    {
        // Arrange - threshold at 0, so any error > 0 triggers
        var alert = CreateAlert(id: 1, name: "Zero Tolerance", thresholdValue: 0);

        var result = _sut.EvaluateErrorThresholdCondition(alert, recentErrorCount: 1);

        Assert.True(result.IsTriggered, "Zero-tolerance alert (threshold=0) must trigger on the very first error (1 > 0)");
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a ScraperAlert with the specified properties for testing.
    /// </summary>
    private static ScraperAlert CreateAlert(int id, string name, int thresholdValue)
    {
        return new ScraperAlert
        {
            Id = id,
            Name = name,
            ThresholdValue = thresholdValue,
            ScraperConfigurationId = 1,
            IsActive = true,
            AlertType = ScraperAlertType.FailureRate,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "test-user"
        };
    }

    /// <summary>
    /// Creates a ScraperRun with the specified ItemsFound count.
    /// </summary>
    private static ScraperRun CreateRun(int id, int itemsFound)
    {
        return new ScraperRun
        {
            Id = id,
            ScraperConfigurationId = 1,
            StartTime = DateTime.UtcNow.AddMinutes(-30),
            EndTime = DateTime.UtcNow,
            Status = ScraperRunStatus.Completed,
            ItemsFound = itemsFound
        };
    }

    /// <summary>
    /// Creates a ScraperRun with a specific Duration by setting StartTime and EndTime.
    /// Uses a fixed reference time to avoid timing drift between StartTime and EndTime.
    /// </summary>
    private static ScraperRun CreateRunWithDuration(int id, double durationMinutes)
    {
        var endTime = new DateTime(2025, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        var startTime = endTime.AddMinutes(-durationMinutes);
        return new ScraperRun
        {
            Id = id,
            ScraperConfigurationId = 1,
            StartTime = startTime,
            EndTime = endTime,
            Status = ScraperRunStatus.Completed,
            ItemsFound = 10
        };
    }

    #endregion
}

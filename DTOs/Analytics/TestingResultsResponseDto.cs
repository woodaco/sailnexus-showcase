namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Response DTO for testing results from Python service
/// </summary>
public class TestingResultsResponseDto
{
    public bool Success { get; set; }
    public TestingResultsDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class TestingResultsDataDto
{
    public string TestSuiteStatus { get; set; } = string.Empty;
    public int TotalTests { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Skipped { get; set; }
    public double SuccessRate { get; set; }
    public DateTime LastRun { get; set; }
    public Dictionary<string, TestCategoryResultDto> TestCategories { get; set; } = new();
    public List<string> CriticalFailures { get; set; } = new();
    public TestPerformanceMetricsDto PerformanceMetrics { get; set; } = new();
    public string? FilteredCategory { get; set; }
}

/// <summary>
/// Results for a specific test category
/// </summary>
public class TestCategoryResultDto
{
    public int Total { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int Skipped { get; set; }
    public double SuccessRate => Total > 0 ? (double)Passed / Total * 100 : 0;
    public List<TestFailureDto> Failures { get; set; } = new();
}

/// <summary>
/// Performance metrics for test execution
/// </summary>
public class TestPerformanceMetricsDto
{
    public double AverageTestDuration { get; set; }
    public double FastestTest { get; set; }
    public double SlowestTest { get; set; }
    public double MemoryUsageMb { get; set; }
    public double CpuUsagePercent { get; set; }
    public double TotalExecutionTime { get; set; }
    public int ConcurrentTests { get; set; }
}

/// <summary>
/// Information about a test failure
/// </summary>
public class TestFailureDto
{
    public string TestName { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string StackTrace { get; set; } = string.Empty;
    public DateTime FailedAt { get; set; }
    public string Severity { get; set; } = string.Empty;
    public Dictionary<string, object> Context { get; set; } = new();
}

/// <summary>
/// Request DTO for running specific test suites
/// </summary>
public class RunTestSuiteRequestDto
{
    public string? SuiteName { get; set; }
    public string? TestType { get; set; }
    public bool RunInBackground { get; set; } = true;
    public Dictionary<string, object> TestOptions { get; set; } = new();
}

/// <summary>
/// Response DTO for test suite execution request
/// </summary>
public class RunTestSuiteResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string TestRunId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int EstimatedDurationMinutes { get; set; }
    public string StatusUrl { get; set; } = string.Empty;
}
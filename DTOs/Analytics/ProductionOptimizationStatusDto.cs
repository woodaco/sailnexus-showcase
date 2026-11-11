using SailNexus.DTOs.Semantic;
using System.Text.Json;

namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Response DTO for production optimization status from Python service
/// </summary>
public class ProductionOptimizationStatusDto
{
    public bool IsOptimizing { get; set; }
    public OptimizationConfigDto CurrentConfig { get; set; } = new();
    public OptimizationMetricsDto CurrentMetrics { get; set; } = new();
    public OptimizationMetricsDto OptimizationMetrics { get; set; } = new();
    public Dictionary<string, double> PerformanceBaselines { get; set; } = new();
    public TuningParametersDto TuningParameters { get; set; } = new();
    public List<OptimizationActionDto> RecentActions { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// Configuration for optimization system
/// </summary>
public class OptimizationConfigDto
{
    public string Strategy { get; set; } = string.Empty;
    public string PerformanceMode { get; set; } = string.Empty;
    public double MaxCpuPercent { get; set; }
    public double MaxMemoryPercent { get; set; }
    public double TargetResponseTime { get; set; }
    public double TargetThroughput { get; set; }
}

/// <summary>
/// Real-time optimization metrics
/// </summary>
public class OptimizationMetricsDto
{
    public double CpuPercent { get; set; }
    public double MemoryPercent { get; set; }
    public double AvgResponseTime { get; set; }
    public double Throughput { get; set; }
    public double ErrorRate { get; set; }
    public int TotalOptimizations { get; set; }
    public int SuccessfulOptimizations { get; set; }
    public int PerformanceImprovements { get; set; }
    public double ResourceSavings { get; set; }
    public double AverageImprovement { get; set; }
    public double OptimizationEffectiveness { get; set; }
}

/// <summary>
/// Individual optimization action taken by the system
/// </summary>
public class OptimizationActionDto
{
    public string ActionType { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public string Parameter { get; set; } = string.Empty;
    public JsonElement? NewValue { get; set; }
    public bool Success { get; set; }
    public DateTime ExecutedAt { get; set; }
    public string Reason { get; set; } = string.Empty;
    public double ExpectedImprovement { get; set; }
    public List<string> ImpactMetrics { get; set; } = new();
}
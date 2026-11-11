namespace SailNexus.DTOs.Analytics;

public class WhatIfAnalysisResultDto
{
    public string ScenarioDescription { get; set; } = string.Empty;
    public decimal ProbabilityOfSuccess { get; set; }
    public Dictionary<string, decimal> ExpectedOutcomes { get; set; } = new();
    public List<string> Risks { get; set; } = new();
    public List<string> Opportunities { get; set; } = new();
}
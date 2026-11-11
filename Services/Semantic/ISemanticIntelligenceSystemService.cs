using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Aggregator surface over every other narrow semantic-intelligence
/// interface — powers the system overview, dashboard, and health
/// dashboard endpoints. Pulls from analytics + clusters + market
/// segments + recommendations + learning + analysis-results.
/// </summary>
public interface ISemanticIntelligenceSystemService
{
    Task<SemanticIntelligenceSystemDto> GetSystemOverviewAsync();
    Task<SemanticIntelligenceDashboardDto> GetDashboardDataAsync(SemanticIntelligenceDashboardRequest request);
    Task<SemanticIntelligenceHealthDto> GetSystemHealthAsync();
}

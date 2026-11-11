using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Complete Entity Framework Core implementation for adaptive learning rule repository
/// Provides data access for machine learning-powered scraper optimization and rule management
/// </summary>
public partial class AdaptiveLearningRuleRepository : GenericRepository<AdaptiveLearningRule>, IAdaptiveLearningRuleRepository
{
    private new readonly SailboatNexusContext _context;
    private readonly ILogger<AdaptiveLearningRuleRepository> _logger;

    public AdaptiveLearningRuleRepository(
        SailboatNexusContext context,
        ILogger<AdaptiveLearningRuleRepository> logger) : base(context)
    {
        _context = context;
        _logger = logger;
    }

}

public class LearningRuleAnalytics
{
    public int TotalRules { get; set; }
    public int ActiveRules { get; set; }
    public decimal AveragePerformance { get; set; }
    public decimal AverageConfidence { get; set; }
    public Dictionary<string, int> RulesByType { get; set; } = new();
    public Dictionary<string, decimal> EffectivenessByType { get; set; } = new();
    public List<AdaptiveLearningRule> TopPerformingRules { get; set; } = new();
    public List<AdaptiveLearningRule> UnderperformingRules { get; set; } = new();
    public Dictionary<string, object> TrendAnalysis { get; set; } = new();
}

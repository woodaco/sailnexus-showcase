using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Complete Entity Framework Core implementation for semantic recommendation item repository
/// Provides data access for AI-powered recommendation system with user interaction tracking
/// </summary>
public partial class SemanticRecommendationItemRepository : GenericRepository<SemanticRecommendationItem>, ISemanticRecommendationItemRepository
{
    private new readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticRecommendationItemRepository> _logger;

    public SemanticRecommendationItemRepository(
        SailboatNexusContext context,
        ILogger<SemanticRecommendationItemRepository> logger) : base(context)
    {
        _context = context;
        _logger = logger;
    }

}

public class RecommendationAnalytics
{
    public int TotalItems { get; set; }
    public decimal AverageConfidence { get; set; }
    public decimal AverageEffectiveness { get; set; }
    public int TotalInteractions { get; set; }
    public int ItemsWithFeedback { get; set; }
    public SemanticRecommendationItem? MostActiveItem { get; set; }
    public Dictionary<string, int> ConfidenceDistribution { get; set; } = new();
    public Dictionary<string, object> InteractionTrends { get; set; } = new();
    public List<string> TopReasons { get; set; } = new();
}

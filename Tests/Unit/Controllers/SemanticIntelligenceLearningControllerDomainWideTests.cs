using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Semantic;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.AdaptiveLearning;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Tests for SemanticIntelligenceLearningController.GetActiveLearningRulesQuery
/// — specifically the ScraperId=0 "domain-wide" rules inclusion.
///
/// Historical context: ScraperId == 0 means "domain-wide" — applies to every
/// scraper on the domain (used by the spec-coverage analyzer and by
/// rejection-feedback proposals that carry no per-scraper signal). The query
/// serves those alongside the requesting scraper's own rules.
/// </summary>
public class SemanticIntelligenceLearningControllerDomainWideTests
{
    private static SailboatNexusContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"DomainWide_{Guid.NewGuid()}")
            .Options;
        var ctx = new SailboatNexusContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private static SemanticIntelligenceLearningController CreateController(SailboatNexusContext ctx)
    {
        var services = new ServiceCollection();
        services.AddDbContext<SailboatNexusContext>(b =>
            b.UseInMemoryDatabase($"DomainWide_{Guid.NewGuid()}"));
        var provider = services.BuildServiceProvider();

        return new SemanticIntelligenceLearningController(
            Mock.Of<ISemanticLearningRulesManager>(),
            Mock.Of<ISemanticLearningPerformanceManager>(),
            Mock.Of<IAdaptiveLearningConfigurationManager>(),
            Mock.Of<IMarketIntelligenceManager>(),
            Mock.Of<IAdaptiveLearningOptimizer>(),
            NullLogger<SemanticIntelligenceLearningController>.Instance);
    }

    private async Task<AdaptiveLearningRule> AddRuleAsync(SailboatNexusContext ctx,
        string ruleId, string ruleName, int scraperId, int priority, bool isActive = true)
    {
        var anchor = new AdaptiveLearningResult
        {
            ScraperId = scraperId,
            ScraperRunId = 1,
            AnalysisId = $"test-anchor:{scraperId}",
            LearningMode = "test",
            ImprovementType = "test",
            Success = true,
            IsActive = true,
            LearningValue = 0m,
            ConfidenceScore = 0m,
            PerformanceImprovement = 0m,
        };
        ctx.AdaptiveLearningResults.Add(anchor);
        await ctx.SaveChangesAsync();

        var rule = new AdaptiveLearningRule
        {
            ScraperId = scraperId,
            AdaptiveLearningResultId = anchor.Id,
            RuleId = ruleId,
            RuleName = ruleName,
            RuleType = "sanitize",
            RuleCategory = "extraction",
            ConditionsJson = "{}",
            ActionsJson = "{}",
            RuleVersion = 1,
            Priority = priority,
            ConfidenceScore = 0.9m,
            ImpactScore = 0.5m,
            PerformanceScore = 0.5m,
            IsActive = isActive,
        };
        ctx.AdaptiveLearningRules.Add(rule);
        await ctx.SaveChangesAsync();
        return rule;
    }

    [Fact]
    public async Task GetActiveLearningRulesQuery_ScraperIdZero_ReturnsDomainWideRules()
    {
        using var ctx = CreateContext();
        await AddRuleAsync(ctx, "rule-0", "Domain Rule", 0, 1);
        await AddRuleAsync(ctx, "rule-5", "Specific Rule", 5, 2);

        var controller = CreateController(ctx);

        var result = await controller.GetActiveLearningRulesQuery(ctx, scraperId: 5);

        var okResult = Assert.IsAssignableFrom<OkObjectResult>(result.Result);
        var response = Assert.IsAssignableFrom<ApiResponse<ActiveRulesQueryResponse>>(okResult.Value);
        var data = response.Data;
        Assert.NotNull(data);
        Assert.Equal(2, data.Count);
        Assert.Equal(2, data.Rules.Count);
    }

    [Fact]
    public async Task GetActiveLearningRulesQuery_ScraperIdSpecific_ExcludesOtherScrapers()
    {
        using var ctx = CreateContext();
        await AddRuleAsync(ctx, "rule-5", "Scraper 5 Rule", 5, 1);
        await AddRuleAsync(ctx, "rule-10", "Scraper 10 Rule", 10, 2);

        var controller = CreateController(ctx);

        var result = await controller.GetActiveLearningRulesQuery(ctx, scraperId: 5);

        var okResult = Assert.IsAssignableFrom<OkObjectResult>(result.Result);
        var response = Assert.IsAssignableFrom<ApiResponse<ActiveRulesQueryResponse>>(okResult.Value);
        var data = response.Data;
        Assert.NotNull(data);
        Assert.Equal(1, data.Count);
        Assert.Single(data.Rules);
    }

    [Fact]
    public async Task GetActiveLearningRulesQuery_NoScraperId_ReturnsAllActiveRules()
    {
        using var ctx = CreateContext();
        await AddRuleAsync(ctx, "rule-0", "Domain Rule", 0, 1);
        await AddRuleAsync(ctx, "rule-5", "Specific Rule", 5, 2);

        var controller = CreateController(ctx);

        var result = await controller.GetActiveLearningRulesQuery(ctx, scraperId: null);

        var okResult = Assert.IsAssignableFrom<OkObjectResult>(result.Result);
        var response = Assert.IsAssignableFrom<ApiResponse<ActiveRulesQueryResponse>>(okResult.Value);
        var data = response.Data;
        Assert.NotNull(data);
        Assert.Equal(2, data.Count);
    }

    [Fact]
    public async Task GetActiveLearningRulesQuery_DomainWideRulesIncludedWithSpecific()
    {
        using var ctx = CreateContext();
        for (int i = 0; i < 3; i++)
        {
            await AddRuleAsync(ctx, $"domain-rule-{i}", $"Domain Rule {i}", 0, i + 1);
        }
        await AddRuleAsync(ctx, "specific-rule", "Specific Rule", 3, 1);

        var controller = CreateController(ctx);

        var result = await controller.GetActiveLearningRulesQuery(ctx, scraperId: 3);

        var okResult = Assert.IsAssignableFrom<OkObjectResult>(result.Result);
        var response = Assert.IsAssignableFrom<ApiResponse<ActiveRulesQueryResponse>>(okResult.Value);
        var data = response.Data;
        Assert.NotNull(data);
        Assert.Equal(4, data.Count);
        Assert.Equal(4, data.Rules.Count);
    }

    [Fact]
    public async Task GetActiveLearningRulesQuery_InactiveRules_Excluded()
    {
        using var ctx = CreateContext();
        await AddRuleAsync(ctx, "active-0", "Active Domain", 0, 1, isActive: true);
        await AddRuleAsync(ctx, "inactive-0", "Inactive Domain", 0, 1, isActive: false);
        await AddRuleAsync(ctx, "active-7", "Active Specific", 7, 2, isActive: true);

        var controller = CreateController(ctx);

        var result = await controller.GetActiveLearningRulesQuery(ctx, scraperId: 7);

        var okResult = Assert.IsAssignableFrom<OkObjectResult>(result.Result);
        var response = Assert.IsAssignableFrom<ApiResponse<ActiveRulesQueryResponse>>(okResult.Value);
        var data = response.Data;
        Assert.NotNull(data);
        Assert.Equal(2, data.Count);
        Assert.Equal(2, data.Rules.Count);
    }
}

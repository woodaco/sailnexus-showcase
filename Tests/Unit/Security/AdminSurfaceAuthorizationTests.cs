using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Controllers.Boats;
using SailNexus.Controllers.Scrapers;
using SailNexus.Controllers.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// S15 / FIND-001: the scraper-management and adaptive-learning surfaces are
/// operator-only. These assertions name the rule directly (the approved
/// inventory only records whatever HEAD happens to be), so a future edit that
/// relaxes a gate fails here with the rule in the message.
/// </summary>
[Trait("Category", "Unit")]
public class AdminSurfaceAuthorizationTests
{
    public static TheoryData<Type> AdminOnlyControllers() => new()
    {
        typeof(ScraperManagementController),
        typeof(ScraperAdminController),
        typeof(ScraperPythonController),
        typeof(SemanticIntelligenceLearningController),
    };

    [Theory]
    [MemberData(nameof(AdminOnlyControllers))]
    public void AdminOnlyController_IsClassGatedToAdminOrSuperAdmin(Type controller)
    {
        var classGates = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();

        Assert.Contains(classGates, a => RequiresAdminOrSuperAdmin(a.Roles));
        Assert.False(controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true),
            $"{controller.Name} must not be [AllowAnonymous]");
    }

    [Theory]
    [MemberData(nameof(AdminOnlyControllers))]
    public void AdminOnlyController_HasNoAnonymousAction(Type controller)
    {
        var anonymous = Actions(controller)
            .Where(m => m.IsDefined(typeof(AllowAnonymousAttribute), inherit: true))
            .Select(m => m.Name)
            .ToList();

        Assert.True(anonymous.Count == 0,
            $"{controller.Name} actions bypass the admin gate with [AllowAnonymous]: {string.Join(", ", anonymous)}");
    }

    [Theory]
    [InlineData(typeof(SemanticIntelligenceAdminController), nameof(SemanticIntelligenceAdminController.GetSemanticIntelligenceConfiguration))]
    [InlineData(typeof(SemanticIntelligenceAdminController), nameof(SemanticIntelligenceAdminController.ValidateSemanticIntelligenceSetup))]
    [InlineData(typeof(SemanticIntelligenceAdminController), nameof(SemanticIntelligenceAdminController.GetProductionOptimizationStatus))]
    [InlineData(typeof(SemanticIntelligenceController), nameof(SemanticIntelligenceController.GetAnalysisProgress))]
    public void SemanticAdminRead_RequiresAdminOrSuperAdmin(Type controller, string action)
    {
        var method = controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);

        var gates = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Concat(method!.GetCustomAttributes<AuthorizeAttribute>(inherit: true));
        Assert.Contains(gates, a => RequiresAdminOrSuperAdmin(a.Roles));
    }

    [Fact]
    public void SemanticCancelAnalysis_IsDeleted()
    {
        // No caller in the SPA, the Python service or the server: removed, not gated.
        Assert.Null(typeof(SemanticIntelligenceController).GetMethod("CancelAnalysis"));
    }

    [Theory]
    [InlineData(typeof(BoatListingStatsController), nameof(BoatListingStatsController.GetMarketStats))]
    [InlineData(typeof(BoatListingStatsController), nameof(BoatListingStatsController.GetFilterOptions))]
    [InlineData(typeof(BoatListingDealsController), nameof(BoatListingDealsController.GetTopDeals))]
    public void PublicMarketRead_IsExplicitlyAnonymous(Type controller, string action)
    {
        var method = controller.GetMethod(action, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);
        Assert.True(method!.IsDefined(typeof(AllowAnonymousAttribute), inherit: true),
            $"{controller.Name}.{action} is public by design and must say so with [AllowAnonymous]");
    }

    [Fact]
    public void EndpointInventory_HasNoUnannotatedEndpoints()
    {
        // There is no FallbackPolicy, so an endpoint with neither [Authorize] nor
        // [AllowAnonymous] is silently public. Every endpoint must declare its gate.
        var unannotated = EndpointAuthorizationInventoryTests.BuildInventory()
            .Where(line => line.Split(" | ").ElementAtOrDefault(2) == "NONE")
            .ToList();

        Assert.True(unannotated.Count == 0,
            "Endpoints without any authorization attribute:\n" + string.Join("\n", unannotated));
    }

    private static bool RequiresAdminOrSuperAdmin(string? roles)
    {
        if (string.IsNullOrWhiteSpace(roles)) return false;
        var set = roles.Split(',').Select(r => r.Trim()).Where(r => r.Length > 0).ToHashSet(StringComparer.Ordinal);
        // Exactly the operator roles: adding User/Pro/Moderator here would reopen FIND-001.
        return set.SetEquals(new[] { RoleNames.Admin, RoleNames.SuperAdmin });
    }

    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(NonActionAttribute), inherit: true));
}

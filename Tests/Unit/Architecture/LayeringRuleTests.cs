using System.Reflection;
using Xunit;

namespace SailNexus.Tests.Unit.Architecture;

/// <summary>
/// Manager / Service direction rule, per <c>docs/CLEANUP_CONVENTIONS.md</c>:
///   * a <c>*Service</c> may NOT inject any <c>*Manager</c>
///   * a <c>*Manager</c> may inject <c>*Service</c> and other <c>*Manager</c>
///
/// Enforced with PLAIN REFLECTION over the backend assembly — deliberately
/// not NetArchTest's IL-dependency scan, which also flags unrelated
/// <c>using</c> statements and would false-positive on this rule.
///
/// NetArchTest.Rules is still referenced (see the test project's
/// <c>SailNexus.Tests.Unit.csproj</c>) so future architecture rules can use
/// it; this suite just needs exact constructor-parameter control, which
/// plain reflection gives.
/// </summary>
[Trait("Category", "Architecture")]
public class LayeringRuleTests
{
    /// <summary>
    /// Pointwise exemption list: the one <c>*Service</c> that legitimately
    /// reaches for a <c>*Manager</c>. <c>E2ELlmBootstrapHostedService</c>
    /// resolves <c>IManagedLlmInstanceManager</c> from the
    /// <c>IServiceProvider</c> at boot (Services/Testing/
    /// E2ELlmBootstrapHostedService.cs). Skip exactly this full type name —
    /// re-verify via the same reflection scan before adding any other.
    /// </summary>
    private static readonly HashSet<string> ExemptTypeNames =
    [
        "SailNexus.Services.Testing.E2ELlmBootstrapHostedService",
    ];

    /// <summary>
    /// Every concrete top-level (public or internal) <c>*Service</c> class
    /// whose namespace is <c>SailNexus.Services</c> or a sub-namespace.
    /// Mirrors the rule's "Service" scope exactly.
    /// </summary>
    private static IEnumerable<Type> ServiceClasses()
    {
        var asm = typeof(Program).Assembly;
        return asm.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsNested)
            .Where(t => t.Name.EndsWith("Service", StringComparison.Ordinal))
            .Where(t => t.Namespace is not null
                && t.Namespace.StartsWith("SailNexus.Services", StringComparison.Ordinal));
    }

    [Fact]
    public void ServiceClasses_MustNotHaveAConstructorParameterWhoseTypeNameEndsInManager()
    {
        var services = ServiceClasses().ToArray();

        // Non-vacuity guard: if the reflection scan silently matched nothing
        // (e.g. assembly/namespace rename), the rule below would pass without
        // checking anything. Fail loudly instead.
        Assert.True(services.Length > 0,
            "Reflection scan matched zero *Service classes in SailNexus.Services — " +
            "the assembly or namespace layout probably changed; update this test.");

        var violations = services
            .Where(t => !ExemptTypeNames.Contains(t.FullName!))
            .SelectMany(t => t.GetConstructors()
                .SelectMany(c => c.GetParameters()
                    .Where(p => p.ParameterType.Name.EndsWith("Manager", StringComparison.Ordinal))
                    .Select(p => $"{t.FullName}..ctor({p.ParameterType.Name})")))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.True(violations.Length == 0,
            "A *Service constructor must not inject a *Manager " +
            "(docs/CLEANUP_CONVENTIONS.md, 'Manager / Service direction'). " +
            $"Offending parameters:\n  - {string.Join("\n  - ", violations)}");
    }

    [Fact]
    public void ManagerClasses_MayInjectServicesAndOtherManagers()
    {
        // Always-true documentation test: make the ALLOWED direction explicit
        // in the suite. Per CLEANUP_CONVENTIONS.md a *Manager may inject
        // *Service and other *Manager — assert at least one known Manager
        // actually does, so the rule is enforced by evidence, not implication.
        var asm = typeof(Program).Assembly;
        var userMgr = asm.GetType("SailNexus.Managers.Concrete.UserManager")
            ?? throw new InvalidOperationException(
                "SailNexus.Managers.Concrete.UserManager not found in the backend assembly.");

        var ctorParamTypeNames = userMgr
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType.Name)
            .ToArray();

        Assert.Contains(
            ctorParamTypeNames,
            n => n.EndsWith("Service", StringComparison.Ordinal)
              || n.EndsWith("Manager", StringComparison.Ordinal));
    }
}

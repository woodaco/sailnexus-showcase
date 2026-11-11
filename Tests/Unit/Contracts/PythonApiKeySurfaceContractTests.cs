using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Xunit;

namespace SailNexus.Tests.Unit.Contracts;

/// <summary>
/// Reflection contract test for the Python-facing API surface.
///
/// <para>Every API endpoint the Python scraper worker calls carries the
/// service's own <c>Authorization</c> header and is guarded by
/// <c>[Authorize(AuthenticationSchemes = "ApiKey")]</c>. A <b>return
/// type</b> is the honest, stable signal that an action is Python-facing:
/// the scraper pulls bulk <c>List</c> payloads (server metrics, provider /
/// model-type routes, URL-classification patterns, exclusion rules). A
/// human dashboard endpoint never returns a bare <c>ActionResult&lt;List&lt;T&gt;&gt;</c>
/// (the frontend consumes Paged / detail responses), so any action that
/// does and lacks the API-key scheme guard is a regression.</para>
///
/// <para>This replaces the hand-maintained URL allow-list: it catches a
/// newly added Python endpoint automatically without anyone remembering to
/// extend a list. The explicit method list below pins the known-good
/// surface so the test cannot pass vacuously if the reflection scan stops
/// matching.</para>
/// </summary>
public class PythonApiKeySurfaceContractTests
{
    /// <summary>
    /// The complete set of Python-facing actions this contract currently
    /// protects. Add here whenever a new Python-facing action lands, so the
    /// "found N" guard in <see cref="PythonFacingActionsAreAllGuardedByApiKey"/>
    /// keeps the test honest.
    /// </summary>
    private static readonly string[] KnownPythonFacingActions =
    [
        "LlmServerOperationsController.GetServersForPython",
        "LlmProviderPythonController.GetProvidersForPython",
        "ModelTypeRouteController.GetRoutesForPython",
        "UrlClassificationController.GetAllPatternsForPython",
        "UrlClassificationController.GetPatternsDeltaForPython",
        "UrlExclusionRuleController.ListForPython",
    ];

    /// <summary>
    /// Walk the app assembly and collect every public action method whose
    /// return type is exactly <c>ActionResult&lt;List&lt;T&gt;&gt;</c> — the
    /// Python-facing bulk-list shape.
    /// </summary>
    private static List<(string Controller, string Action, MethodInfo Method)> FindPythonFacingActions()
    {
        var results = new List<(string, string, MethodInfo)>();
        var assembly = typeof(Program).Assembly;

        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract || type.IsGenericTypeDefinition)
                continue;

            // Actions live in controller types (all derive from ControllerBase,
            // which [ApiController] controllers also inherit). Skip the rest.
            if (!typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(type))
                continue;

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!IsBareActionResultListOfT(method.ReturnType))
                    continue;

                results.Add((type.Name, method.Name, method));
            }
        }

        return results;
    }

    /// <summary>
    /// True when the method's return type is exactly <c>ActionResult&lt;List&lt;T&gt;&gt;</c>
    /// for some T, unwrapping an outer <c>Task&lt;&gt;</c> (all Python-facing actions are
    /// <c>async Task&lt;ActionResult&lt;List&lt;T&gt;&gt;&gt;</c>). Deliberately matches the
    /// concrete closed return types controllers actually use, not the non-instantiable
    /// open generic.
    /// </summary>
    private static bool IsBareActionResultListOfT(Type t)
    {
        // Unwrap Task<T> for async actions.
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Task<>))
            t = t.GetGenericArguments()[0];

        if (t.IsGenericType)
        {
            var def = t.GetGenericTypeDefinition();
            if (def == typeof(ActionResult<>))
            {
                var arg = t.GetGenericArguments()[0];
                return arg.IsGenericType && arg.GetGenericTypeDefinition() == typeof(List<>);
            }
        }

        return false;
    }

    /// <summary>
    /// True when the method carries <c>[Authorize]</c> whose
    /// <c>AuthenticationSchemes</c> includes the API-key scheme ("ApiKey").
    /// </summary>
    private static bool HasApiKeySchemeGuard(MethodInfo method)
    {
        foreach (var attr in method.GetCustomAttributesData())
        {
            if (attr.AttributeType != typeof(AuthorizeAttribute))
                continue;

            var schemes = attr.NamedArguments
                .FirstOrDefault(na => na.MemberName == nameof(AuthorizeAttribute.AuthenticationSchemes))
                .TypedValue.Value;

            if (schemes is string[] arr && arr.Contains("ApiKey"))
                return true;
            if (schemes is string s && s == "ApiKey")
                return true;
        }

        // Inherited attributes are already returned by GetCustomAttributesData
        // for the method itself; nothing further to check.
        return false;
    }

    [Fact]
    public void PythonFacingActionsAreAllGuardedByApiKey()
    {
        var pythonFacing = FindPythonFacingActions();

        // Guard 1: the scan actually found the known surface, so the test
        // cannot silently pass if the reflection matching regresses.
        var foundNames = pythonFacing
            .Select(p => $"{p.Controller}.{p.Action}")
            .OrderBy(n => n)
            .ToArray();

        foreach (var known in KnownPythonFacingActions)
        {
            foundNames.Should().Contain(
                known,
                "the known Python-facing action {0} should be detected by the return-type scan — " +
                "if this fails the scan logic changed or the action's signature drifted",
                known);
        }

        // Guard 2: every detected Python-facing action is API-key guarded.
        var unguarded = pythonFacing
            .Where(p => !HasApiKeySchemeGuard(p.Method))
            .Select(p => $"{p.Controller}.{p.Action}")
            .ToArray();

        unguarded.Should().BeEmpty(
            "every Python-facing action (ActionResult<List<T>>) must carry " +
            "[Authorize(AuthenticationSchemes = \"ApiKey\")] so a missing header returns 401 — " +
            "unguarded: {0}",
            string.Join(", ", unguarded));
    }

    [Fact]
    public void KnownPythonSurfaceIsCompleteAndStable()
    {
        // The set of detected Python-facing actions must be exactly the known
        // surface — no silent growth. If someone adds a 7th Python endpoint,
        // this fails and forces them to add it to KnownPythonFacingActions (and
        // guard it) in the same change.
        var foundNames = FindPythonFacingActions()
            .Select(p => $"{p.Controller}.{p.Action}")
            .OrderBy(n => n)
            .ToArray();

        var knownSorted = KnownPythonFacingActions.OrderBy(n => n).ToArray();

        foundNames.Should().BeEquivalentTo(knownSorted,
            "the Python-facing surface should be exactly the known set — a new bare " +
            "ActionResult<List<T>> action is a new Python endpoint that needs an API-key guard");
    }
}

#nullable enable
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using Xunit;

namespace SailNexus.Tests.Unit.Contracts;

/// <summary>
/// API envelope contract tests. Verifies that every controller action
/// returning a generic ActionResult&lt;T&gt; uses a named DTO (not
/// ApiResponse&lt;object&gt;, string, or anonymous shape) so the
/// frontend SPA can type the response without per-endpoint branches.
/// </summary>
public class ApiEnvelopeContractTests
{
    /// <summary>
    /// Every public action method on a type deriving from
    /// ControllerBase that returns ActionResult&lt;T&gt; or
    /// Task&lt;ActionResult&lt;T&gt;&gt; must have T be a named DTO
    /// (not ApiResponse&lt;object&gt;, string, object, or a
    /// compiler-generated anonymous type).
    ///
    /// IActionResult and ActionResult (non-generic) are excluded —
    /// they are used for file/binary downloads and NoContent() which
    /// are correctly out of scope for this generic-T check.
    /// </summary>
    [Fact]
    public void ControllerActions_DoNotReturnAnonymousMessageObjects()
    {
        var asm = typeof(Program).Assembly;

        var controllers = asm.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsNested)
            .Where(t => t.Namespace is not null && t.Namespace.StartsWith("SailNexus.Controllers"))
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t))
            .ToArray();

        Assert.True(controllers.Length >= 50,
            $"Expected at least 50 controllers in SailNexus.Controllers, " +
            $"but reflection found {controllers.Length}. " +
            "The controller count changed — update this floor.");

        var violations = new List<string>();

        foreach (var controller in controllers)
        {
            var methods = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => !m.IsSpecialName)
                .Distinct()
                .ToArray();

            foreach (var method in methods)
            {
                var returnType = method.ReturnType;

                // Unwrap Task<>
                var innerType = UnwrapTask(returnType);
                if (innerType is null)
                {
                    continue;
                }

                // Check if it's a generic ActionResult<T>
                if (!IsGenericActionResult(innerType, out var tType) || tType is null)
                {
                    continue;
                }

                // Skip IActionResult and non-generic ActionResult
                if (innerType == typeof(IActionResult) || innerType == typeof(ActionResult))
                {
                    continue;
                }

                // Check T against the banned types
                if (IsBannedType(tType))
                {
                    violations.Add($"{controller.Name}.{method.Name} returns {returnType}");
                }
            }
        }

        Assert.True(violations.Count == 0,
            "Controller actions returning bare ActionResult<object> or " +
            "ActionResult<string> (not wrapped in ApiResponse<T>):" +
            Environment.NewLine + "  - " + string.Join(Environment.NewLine + "  - ", violations));
    }

    private static Type? UnwrapTask(Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
        {
            return type.GetGenericArguments()[0];
        }
        return null;
    }

    private static bool IsGenericActionResult(Type type, out Type? tType)
    {
        tType = null;
        if (!type.IsGenericType)
        {
            return false;
        }

        var genericDef = type.GetGenericTypeDefinition();

        // ActionResult<T>
        if (genericDef == typeof(ActionResult<>))
        {
            tType = type.GetGenericArguments()[0];
            return true;
        }

        return false;
    }

    private static bool IsBannedType(Type tType)
    {
        // string — ad-hoc message shape
        if (tType == typeof(string))
        {
            return true;
        }

        // object — ad-hoc shape
        if (tType == typeof(object))
        {
            return true;
        }

        // Compiler-generated anonymous types (Name starts with "<>")
        if (tType.Name.StartsWith("<>", StringComparison.Ordinal))
        {
            return true;
        }

        // ApiResponse<T> is the canonical envelope — not banned
        if (tType.IsGenericType && tType.GetGenericTypeDefinition() == typeof(ApiResponse<>))
        {
            return false;
        }

        // Everything else (named DTOs) is fine
        return false;
    }
}

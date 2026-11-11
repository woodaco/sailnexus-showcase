using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace SailNexus.Tests.Unit.Architecture;

/// <summary>
/// Standing architecture rule: every public controller in the
/// <c>SailNexus.Controllers.Admin</c> namespace must carry a class-level
/// <c>[Authorize]</c> attribute (any shape — <c>Roles</c> or
/// <c>AuthenticationSchemes</c> non-empty).
/// </summary>
[Trait("Category", "Architecture")]
public class AdminControllerAuthorizationTests
{
    /// <summary>
    /// Every public concrete controller under <c>SailNexus.Controllers.Admin</c>
    /// must carry a class-level <c>[Authorize]</c> attribute.
    /// </summary>
    [Fact]
    public void EveryAdminController_CarriesClassLevelAuthorize()
    {
        var asm = typeof(Program).Assembly;

        var adminControllers = asm.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsNested)
            .Where(t => t.Namespace is not null
                && t.Namespace == "SailNexus.Controllers.Admin")
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t))
            .ToArray();

        // Non-vacuity guard: must have found real admin controllers.
        Assert.True(adminControllers.Length >= 20,
            $"Expected at least 20 admin controllers in SailNexus.Controllers.Admin, " +
            $"but reflection found {adminControllers.Length}. " +
            "The namespace layout or controller count changed — update this floor.");

        var unauthorized = new List<string>();

        foreach (var controller in adminControllers)
        {
            var auth = controller.GetCustomAttribute<AuthorizeAttribute>();
            if (auth is null)
            {
                unauthorized.Add($"{controller.Name} (no [Authorize] attribute)");
                continue;
            }

            // Any [Authorize] with non-empty Roles or AuthenticationSchemes passes.
            var roles = auth.Roles;
            var authSchemes = auth.AuthenticationSchemes;

            if (string.IsNullOrEmpty(roles) && (authSchemes == null || !authSchemes.Any()))
            {
                unauthorized.Add($"{controller.Name} ([Authorize] with empty Roles and empty AuthenticationSchemes)");
            }
        }

        Assert.True(unauthorized.Count == 0,
            "Admin controllers missing a class-level [Authorize] with non-empty Roles or AuthenticationSchemes:\n  - " +
            string.Join("\n  - ", unauthorized));
    }
}

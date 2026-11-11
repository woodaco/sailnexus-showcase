using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Routing;
using SailNexus.Infrastructure.Authorization;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// Approval-style inventory of the EFFECTIVE authorization gate on every MVC
/// controller action in the SailNexus assembly.
///
/// One line per (HTTP verb, combined route template, Controller.Action):
/// <c>VERB /route | Controller.Action | GATE [| extra filter attributes]</c>
///
/// GATE is
/// <list type="bullet">
///   <item><c>ANON</c> — [AllowAnonymous] on the class or the method (ASP.NET Core lets
///   either one win over any [Authorize]).</item>
///   <item><c>AUTH[...] &amp; AUTH[...]</c> — every IAuthorizeData on class then method; ASP.NET
///   Core AND-s multiple attributes, so each one is its own clause.</item>
///   <item><c>NONE</c> — no attribute at all.</item>
/// </list>
///
/// The approved file records the state of HEAD when it was generated — including the
/// insecure state pinned by FIND-001 (admin writes behind a bare class-level
/// [Authorize]). Any change to a gate flips this test; regenerate by copying
/// <c>endpoint-authorization.received.txt</c> over the approved file after review.
///
/// Approved/received files are located via [CallerFilePath] — i.e. next to this source
/// file — so no csproj copy-to-output item is needed.
/// </summary>
[Trait("Category", "Unit")]
public class EndpointAuthorizationInventoryTests
{
    private const string ApprovedFileName = "endpoint-authorization.approved.txt";
    private const string ReceivedFileName = "endpoint-authorization.received.txt";

    private static readonly string[] ExtraFilterKeywords =
        { "Auth", "ApiKey", "Csrf", "RateLimit", "Loopback", "Environment" };

    [Fact]
    public void EndpointAuthorizationInventory_MatchesApprovedFile()
    {
        var received = BuildInventory();
        ApprovalFile.Verify(received, SourceDirectory(), ApprovedFileName, ReceivedFileName, KeyOf);
    }

    internal static List<string> BuildInventory()
    {
        var assembly = typeof(Program).Assembly;
        var lines = new List<string>();

        var controllers = assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic && !t.ContainsGenericParameters
                        && typeof(ControllerBase).IsAssignableFrom(t)
                        && !t.IsDefined(typeof(NonControllerAttribute), inherit: true));

        foreach (var controller in controllers)
        {
            var controllerName = controller.Name.EndsWith("Controller", StringComparison.Ordinal)
                ? controller.Name[..^"Controller".Length]
                : controller.Name;

            var classAttributes = controller.GetCustomAttributes(inherit: true);
            var classTemplates = classAttributes.OfType<IRouteTemplateProvider>()
                .Where(p => p is not HttpMethodAttribute)
                .Select(p => p.Template)
                .DefaultIfEmpty(null)
                .ToList();

            var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => !m.IsSpecialName
                            && m.DeclaringType != typeof(ControllerBase)
                            && m.DeclaringType != typeof(Controller)
                            && m.DeclaringType != typeof(object)
                            && !m.IsDefined(typeof(NonActionAttribute), inherit: true)
                            && !m.ContainsGenericParameters);

            foreach (var action in actions)
            {
                var methodAttributes = action.GetCustomAttributes(inherit: true);
                var actionName = methodAttributes.OfType<ActionNameAttribute>().FirstOrDefault()?.Name ?? action.Name;

                var gate = RenderGate(classAttributes, methodAttributes);
                var extras = RenderExtras(classAttributes.Concat(methodAttributes));

                var routeProviders = methodAttributes.OfType<IRouteTemplateProvider>().ToList();
                var verbProviders = methodAttributes.OfType<IActionHttpMethodProvider>().ToList();

                // (verbs, methodTemplate) pairs. An HttpXxx attribute carries both;
                // a bare [Route] on the method carries a template for "ANY" verb.
                var routes = new List<(IEnumerable<string> Verbs, string? Template)>();
                foreach (var provider in routeProviders)
                {
                    var verbs = provider is IActionHttpMethodProvider hm && hm.HttpMethods.Any()
                        ? hm.HttpMethods
                        : verbProviders.SelectMany(v => v.HttpMethods).DefaultIfEmpty("ANY");
                    routes.Add((verbs, provider.Template));
                }
                if (routes.Count == 0)
                {
                    var verbs = verbProviders.SelectMany(v => v.HttpMethods).DefaultIfEmpty("ANY");
                    routes.Add((verbs, null));
                }

                foreach (var (verbs, methodTemplate) in routes)
                {
                    foreach (var classTemplate in classTemplates)
                    {
                        var template = CombineTemplates(classTemplate, methodTemplate)
                            .Replace("[controller]", controllerName, StringComparison.OrdinalIgnoreCase)
                            .Replace("[action]", actionName, StringComparison.OrdinalIgnoreCase);

                        foreach (var verb in verbs.Distinct())
                        {
                            var line = $"{verb} /{template} | {controller.Name}.{actionName} | {gate}";
                            if (extras.Length > 0) line += " | " + extras;
                            lines.Add(line.Trim());
                        }
                    }
                }
            }
        }

        return lines.Distinct().OrderBy(l => l, StringComparer.Ordinal).ToList();
    }

    private static string CombineTemplates(string? classTemplate, string? methodTemplate)
    {
        if (methodTemplate is not null &&
            (methodTemplate.StartsWith('/') || methodTemplate.StartsWith("~/", StringComparison.Ordinal)))
        {
            return methodTemplate.TrimStart('~').Trim('/');
        }

        var left = (classTemplate ?? string.Empty).Trim('/');
        var right = (methodTemplate ?? string.Empty).Trim('/');
        if (left.Length == 0) return right;
        if (right.Length == 0) return left;
        return left + "/" + right;
    }

    internal static string RenderGate(object[] classAttributes, object[] methodAttributes)
    {
        if (classAttributes.OfType<IAllowAnonymous>().Any() || methodAttributes.OfType<IAllowAnonymous>().Any())
        {
            return "ANON";
        }

        var clauses = classAttributes.OfType<IAuthorizeData>().Select(a => RenderAuthorize(a, "class"))
            .Concat(methodAttributes.OfType<IAuthorizeData>().Select(a => RenderAuthorize(a, "method")))
            .ToList();

        return clauses.Count == 0 ? "NONE" : string.Join(" & ", clauses);
    }

    private static string RenderAuthorize(IAuthorizeData data, string level)
    {
        var typeName = data.GetType() == typeof(AuthorizeAttribute)
            ? "AUTH"
            : "AUTH:" + data.GetType().Name;
        return $"{typeName}[{level};roles={Normalize(data.Roles)};policy={data.Policy ?? ""};schemes={Normalize(data.AuthenticationSchemes)}]";
    }

    private static string Normalize(string? csv) =>
        csv is null ? "" : string.Join(",", csv.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0));

    internal static string RenderExtras(IEnumerable<object> attributes)
    {
        var parts = new List<string>();
        foreach (var attribute in attributes)
        {
            if (attribute is RequireSubscriptionFeatureAttribute feature)
            {
                parts.Add($"RequireSubscriptionFeature({feature.Feature})");
                continue;
            }

            if (attribute is IAuthorizeData or IAllowAnonymous) continue;

            var isFilter = attribute is IAuthorizationFilter or IAsyncAuthorizationFilter
                or IActionFilter or IAsyncActionFilter or IFilterFactory or IResourceFilter or IAsyncResourceFilter;
            if (!isFilter) continue;

            var name = attribute.GetType().Name;
            if (ExtraFilterKeywords.Any(k => name.Contains(k, StringComparison.Ordinal)))
            {
                parts.Add(name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name);
            }
        }
        return string.Join(", ", parts.Distinct().OrderBy(p => p, StringComparer.Ordinal));
    }

    /// <summary>Key = "VERB /route | Controller.Action" — used to report changed lines.</summary>
    private static string KeyOf(string line)
    {
        var segments = line.Split(" | ");
        return segments.Length >= 2 ? segments[0] + " | " + segments[1] : line;
    }

    private static string SourceDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

/// <summary>
/// Shared approved-file comparison for the security inventory tests.
/// </summary>
internal static class ApprovalFile
{
    public static void Verify(
        IReadOnlyList<string> receivedLines,
        string directory,
        string approvedFileName,
        string receivedFileName,
        Func<string, string> keyOf)
    {
        var approvedPath = Path.Combine(directory, approvedFileName);
        var receivedPath = Path.Combine(directory, receivedFileName);

        var approvedLines = File.Exists(approvedPath)
            ? File.ReadAllLines(approvedPath).Select(l => l.Trim()).Where(l => l.Length > 0).ToList()
            : new List<string>();

        if (approvedLines.SequenceEqual(receivedLines, StringComparer.Ordinal))
        {
            if (File.Exists(receivedPath)) File.Delete(receivedPath);
            return;
        }

        File.WriteAllText(receivedPath, string.Join("\n", receivedLines) + "\n");

        var approvedSet = approvedLines.ToHashSet(StringComparer.Ordinal);
        var receivedSet = receivedLines.ToHashSet(StringComparer.Ordinal);
        var removed = approvedLines.Where(l => !receivedSet.Contains(l)).ToList();
        var added = receivedLines.Where(l => !approvedSet.Contains(l)).ToList();

        var removedByKey = removed.GroupBy(keyOf).ToDictionary(g => g.Key, g => g.ToList());
        var addedByKey = added.GroupBy(keyOf).ToDictionary(g => g.Key, g => g.ToList());
        var changedKeys = removedByKey.Keys.Intersect(addedByKey.Keys).ToHashSet();

        var report = new List<string>();
        foreach (var key in changedKeys.OrderBy(k => k, StringComparer.Ordinal))
        {
            foreach (var l in removedByKey[key]) report.Add("~ was: " + l);
            foreach (var l in addedByKey[key]) report.Add("~ now: " + l);
        }
        report.AddRange(removed.Where(l => !changedKeys.Contains(keyOf(l))).Select(l => "- " + l));
        report.AddRange(added.Where(l => !changedKeys.Contains(keyOf(l))).Select(l => "+ " + l));

        var message =
            $"{approvedFileName} does not match the current code " +
            $"({added.Count} added, {removed.Count} removed, {changedKeys.Count} changed keys). " +
            $"Received output written to {receivedPath}. If the change is intended, review it and copy it over the approved file.\n" +
            string.Join("\n", report.Take(50)) +
            (report.Count > 50 ? $"\n... {report.Count - 50} more" : string.Empty);

        Assert.Fail(message);
    }
}

using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.SignalR;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// Approval-style inventory of every client-invokable SignalR hub method in the
/// SailNexus assembly and its declarative gate.
///
/// One line per method:
/// <c>Hub | class=GATE | Method(ParamTypes) -&gt; ReturnType | method=GATE [| HubMethodName=...]</c>
///
/// Gates use the same rendering as <see cref="EndpointAuthorizationInventoryTests"/>
/// (ANON / AUTH[...] clauses / NONE). Inline <c>IsInRole</c>/ownership checks inside a
/// method body are NOT visible here — those are pinned behaviourally in
/// <c>Tests/Unit/Hubs/HubClientInvocationCharacterizationTests.cs</c>.
///
/// The approved file records HEAD at generation time, including FIND-002 (client-
/// invokable broadcast/send methods gated only by the class-level [Authorize]).
/// Files are located via [CallerFilePath], next to this source file.
/// </summary>
[Trait("Category", "Unit")]
public class HubMethodInventoryTests
{
    private const string ApprovedFileName = "hub-methods.approved.txt";
    private const string ReceivedFileName = "hub-methods.received.txt";

    private static readonly HashSet<string> ExcludedMethods = new(StringComparer.Ordinal)
    {
        nameof(Hub.OnConnectedAsync),
        nameof(Hub.OnDisconnectedAsync),
        nameof(Hub.Dispose),
    };

    [Fact]
    public void HubMethodInventory_MatchesApprovedFile()
    {
        var received = BuildInventory();
        ApprovalFile.Verify(received, SourceDirectory(), ApprovedFileName, ReceivedFileName, KeyOf);
    }

    internal static List<string> BuildInventory()
    {
        var assembly = typeof(Program).Assembly;
        var lines = new List<string>();

        var hubs = assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(Hub).IsAssignableFrom(t));

        foreach (var hub in hubs)
        {
            var classAttributes = hub.GetCustomAttributes(inherit: true);
            var classGate = EndpointAuthorizationInventoryTests.RenderGate(classAttributes, Array.Empty<object>());

            var methods = hub.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && !ExcludedMethods.Contains(m.Name));

            foreach (var method in methods)
            {
                var methodAttributes = method.GetCustomAttributes(inherit: true);
                var methodGate = EndpointAuthorizationInventoryTests.RenderGate(Array.Empty<object>(), methodAttributes);
                var parameters = string.Join(", ", method.GetParameters().Select(p => FriendlyName(p.ParameterType)));

                var line = $"{hub.Name} | class={classGate} | {method.Name}({parameters}) -> {FriendlyName(method.ReturnType)} | method={methodGate}";

                var hubMethodName = methodAttributes.OfType<HubMethodNameAttribute>().FirstOrDefault();
                if (hubMethodName is not null) line += $" | HubMethodName={hubMethodName.Name}";

                lines.Add(line.Trim());
            }
        }

        return lines.OrderBy(l => l, StringComparer.Ordinal).ToList();
    }

    private static string FriendlyName(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying) return FriendlyName(underlying) + "?";
        if (type.IsArray) return FriendlyName(type.GetElementType()!) + "[]";
        if (!type.IsGenericType) return type.Name;

        var name = type.Name[..type.Name.IndexOf('`')];
        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(FriendlyName))}>";
    }

    /// <summary>Key = "Hub | class | Method(params)" — used to report changed lines.</summary>
    private static string KeyOf(string line)
    {
        var segments = line.Split(" | ");
        return segments.Length >= 3 ? segments[0] + " | " + segments[2] : line;
    }

    private static string SourceDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

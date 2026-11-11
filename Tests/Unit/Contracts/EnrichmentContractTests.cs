#nullable enable
using System.Text.Json;
using NJsonSchema;
using NJsonSchema.Generation;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Contracts;

/// <summary>
/// Contract parity tests. The .NET and Python sides of the enrichment wire
/// protocol must serialize identically (camelCase property names, int enums,
/// same nullable shape). These tests generate a JSON Schema from the C#
/// records and diff it against a fixture produced from the Pydantic models
/// (<c>scraper_service/tests/artifacts/enrichment_dtos.schema.json</c>).
/// </summary>
public class EnrichmentContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly SystemTextJsonSchemaGeneratorSettings SchemaSettings = new()
    {
        SerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        },
    };

    private static JsonDocument LoadPythonArtifact()
    {
        var path = ResolveArtifactPath();
        Assert.True(File.Exists(path),
            $"Python contract artifact not found at {path}. Regenerate via scraper_service/tests/artifacts generation step.");
        return JsonDocument.Parse(File.ReadAllText(path));
    }

    private static string ResolveArtifactPath()
    {
        // Walk up from the current directory until we find SailNexus.csproj, then
        // use the known relative path from the repo root.
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SailNexus.csproj")))
        {
            dir = dir.Parent;
        }
        var root = dir?.FullName ?? Directory.GetCurrentDirectory();
        return Path.Combine(root, "scraper_service", "tests", "artifacts", "enrichment_dtos.schema.json");
    }

    private static JsonSchema GenerateSchema<T>() =>
        JsonSchema.FromType<T>(SchemaSettings);

    /// <summary>
    /// Extract a map of camelCase property name -> set of base JSON types
    /// (ignoring "null" — those are captured separately as nullability).
    /// Handles both direct <c>type</c> and <c>anyOf</c>/<c>oneOf</c> shapes.
    /// </summary>
    private static Dictionary<string, (HashSet<string> Types, bool Nullable)> ExtractProperties(JsonElement schemaRoot)
    {
        var result = new Dictionary<string, (HashSet<string>, bool)>(StringComparer.Ordinal);
        if (!schemaRoot.TryGetProperty("properties", out var props)) return result;

        foreach (var prop in props.EnumerateObject())
        {
            var (types, nullable) = ClassifyProperty(prop.Value, schemaRoot);
            result[prop.Name] = (types, nullable);
        }
        return result;
    }

    private static (HashSet<string> Types, bool Nullable) ClassifyProperty(JsonElement propNode, JsonElement schemaRoot)
    {
        var types = new HashSet<string>(StringComparer.Ordinal);
        var nullable = false;

        if (propNode.TryGetProperty("$ref", out var refNode))
        {
            var referenced = ResolveRef(refNode.GetString()!, schemaRoot);
            if (referenced.HasValue)
            {
                var (innerTypes, _) = ClassifyProperty(referenced.Value, schemaRoot);
                foreach (var t in innerTypes) types.Add(t);
            }
            return (types, nullable);
        }

        if (propNode.TryGetProperty("anyOf", out var anyOf))
        {
            foreach (var branch in anyOf.EnumerateArray())
            {
                var (bTypes, bNullable) = ClassifyProperty(branch, schemaRoot);
                foreach (var t in bTypes) types.Add(t);
                if (bNullable) nullable = true;
            }
            return (types, nullable);
        }
        if (propNode.TryGetProperty("oneOf", out var oneOf))
        {
            foreach (var branch in oneOf.EnumerateArray())
            {
                var (bTypes, bNullable) = ClassifyProperty(branch, schemaRoot);
                foreach (var t in bTypes) types.Add(t);
                if (bNullable) nullable = true;
            }
            return (types, nullable);
        }

        if (propNode.TryGetProperty("type", out var typeNode))
        {
            if (typeNode.ValueKind == JsonValueKind.String)
            {
                var t = typeNode.GetString()!;
                if (t == "null") nullable = true;
                else types.Add(NormalizeType(t));
            }
            else if (typeNode.ValueKind == JsonValueKind.Array)
            {
                foreach (var tEl in typeNode.EnumerateArray())
                {
                    var t = tEl.GetString()!;
                    if (t == "null") nullable = true;
                    else types.Add(NormalizeType(t));
                }
            }
        }

        if (propNode.TryGetProperty("nullable", out var nullableNode) && nullableNode.GetBoolean())
        {
            nullable = true;
        }

        return (types, nullable);
    }

    private static JsonElement? ResolveRef(string refPath, JsonElement schemaRoot)
    {
        // Supports both "#/$defs/Foo" (Python/Pydantic) and "#/definitions/Foo" (NJsonSchema).
        var parts = refPath.TrimStart('#', '/').Split('/');
        JsonElement current = schemaRoot;
        foreach (var part in parts)
        {
            if (!current.TryGetProperty(part, out var next)) return null;
            current = next;
        }
        return current;
    }

    // Map JSON Schema type to a normalized name — "integer" and "number" are
    // both numeric on the wire for a decimal?/float? and System.Text.Json will
    // happily accept either. We fold "integer" into "number" so the side that
    // declares decimal doesn't falsely diff against the side that declares float.
    private static string NormalizeType(string raw) => raw switch
    {
        "integer" => "number",
        _ => raw,
    };

    [Fact]
    public void GeneratesRequestSchemaMatchingPython()
    {
        var dotnetSchema = GenerateSchema<EnrichmentRequestPayload>();
        using var dotnetDoc = JsonDocument.Parse(dotnetSchema.ToJson());
        using var pythonDoc = LoadPythonArtifact();

        var dotnetProps = ExtractProperties(dotnetDoc.RootElement);
        var pythonProps = ExtractProperties(pythonDoc.RootElement.GetProperty("EnrichmentRequestPayload"));

        Assert.Equal(pythonProps.Keys.OrderBy(x => x), dotnetProps.Keys.OrderBy(x => x));

        foreach (var key in pythonProps.Keys)
        {
            var (pyTypes, pyNullable) = pythonProps[key];
            var (netTypes, netNullable) = dotnetProps[key];
            Assert.True(pyTypes.SetEquals(netTypes),
                $"Type set for '{key}' differs. python={string.Join(",", pyTypes)} dotnet={string.Join(",", netTypes)}");
            Assert.Equal(pyNullable, netNullable);
        }
    }

    [Fact]
    public void GeneratesResultSchemaMatchingPython()
    {
        var dotnetSchema = GenerateSchema<EnrichmentResultPayload>();
        using var dotnetDoc = JsonDocument.Parse(dotnetSchema.ToJson());
        using var pythonDoc = LoadPythonArtifact();

        var dotnetProps = ExtractProperties(dotnetDoc.RootElement);
        var pythonProps = ExtractProperties(pythonDoc.RootElement.GetProperty("EnrichmentResultPayload"));

        Assert.Equal(pythonProps.Keys.OrderBy(x => x), dotnetProps.Keys.OrderBy(x => x));

        foreach (var key in pythonProps.Keys)
        {
            var (pyTypes, pyNullable) = pythonProps[key];
            var (netTypes, netNullable) = dotnetProps[key];
            Assert.True(pyTypes.SetEquals(netTypes),
                $"Type set for '{key}' differs. python={string.Join(",", pyTypes)} dotnet={string.Join(",", netTypes)}");
            Assert.Equal(pyNullable, netNullable);
        }
    }

    [Fact]
    public void EnumValuesMatch_Scope()
    {
        Assert.Equal(1, (int)EnrichmentScope.SingleBoat);
        Assert.Equal(2, (int)EnrichmentScope.Listing);
        Assert.Equal(3, (int)EnrichmentScope.Model);
        Assert.Equal(4, (int)EnrichmentScope.Fleet);

        // Also cross-check against the Python artifact.
        using var doc = LoadPythonArtifact();
        var scopeEnum = doc.RootElement
            .GetProperty("EnrichmentRequestPayload")
            .GetProperty("$defs")
            .GetProperty("EnrichmentScope")
            .GetProperty("enum");

        var values = scopeEnum.EnumerateArray().Select(e => e.GetInt32()).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4 }, values);
    }

    [Fact]
    public void EnumValuesMatch_Outcome()
    {
        Assert.Equal(0, (int)EnrichmentOutcome.Success);
        Assert.Equal(1, (int)EnrichmentOutcome.NoMatch);
        Assert.Equal(2, (int)EnrichmentOutcome.Blocked);
        Assert.Equal(3, (int)EnrichmentOutcome.Error);

        using var doc = LoadPythonArtifact();
        var outcomeEnum = doc.RootElement
            .GetProperty("EnrichmentResultPayload")
            .GetProperty("$defs")
            .GetProperty("EnrichmentOutcome")
            .GetProperty("enum");

        var values = outcomeEnum.EnumerateArray().Select(e => e.GetInt32()).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 0, 1, 2, 3 }, values);
    }
}

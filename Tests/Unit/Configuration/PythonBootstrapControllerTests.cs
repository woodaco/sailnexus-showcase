using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.ConfigurationBootstrap;

public class PythonBootstrapJsonParsingTests
{
    private static IReadOnlyDictionary<string, T> ParseJsonDict<T>(string? json, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, T>();
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, T>>(json);
            return parsed ?? new Dictionary<string, T>();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"AntiBotConfiguration.{fieldName} contains malformed JSON: {ex.Message}. " +
                "Fix the row directly in the database or via the admin UI.",
                ex);
        }
    }

    [Fact]
    public void NullJson_ReturnsEmptyDict()
    {
        var result = ParseJsonDict<double>(null, "DomainTimeoutMultipliersJson");
        Assert.NotNull(result);
        Assert.True(result.Count == 0,
            $"null JSON input must yield an empty dict (sentinel for 'unconfigured'), got {result.Count} entries");
    }

    [Fact]
    public void EmptyJson_ReturnsEmptyDict()
    {
        var result = ParseJsonDict<double>("", "DomainTimeoutMultipliersJson");
        Assert.NotNull(result);
        Assert.True(result.Count == 0,
            $"empty-string JSON input must yield an empty dict, got {result.Count} entries");
    }

    [Fact]
    public void WhitespaceJson_ReturnsEmptyDict()
    {
        var result = ParseJsonDict<double>("   ", "DomainTimeoutMultipliersJson");
        Assert.NotNull(result);
        Assert.True(result.Count == 0,
            $"whitespace-only JSON input must yield an empty dict (treated identically to null/empty), got {result.Count} entries");
    }

    [Fact]
    public void ValidJson_ParsesCorrectly()
    {
        const string json = "{\"yachtworld.com\":1.5,\"boats.com\":2.0}";
        var result = ParseJsonDict<double>(json, "DomainTimeoutMultipliersJson");

        Assert.True(result.Count == 2,
            $"expected 2 entries from {json}, got {result.Count}: [{string.Join(",", result.Keys)}]");
        Assert.True(result.ContainsKey("yachtworld.com"),
            $"missing 'yachtworld.com' key; present keys: [{string.Join(",", result.Keys)}]");
        Assert.True(result.ContainsKey("boats.com"),
            $"missing 'boats.com' key; present keys: [{string.Join(",", result.Keys)}]");
        Assert.Equal(1.5, result["yachtworld.com"]);
        Assert.Equal(2.0, result["boats.com"]);
    }

    [Fact]
    public void ValidStringDict_ParsesCorrectly()
    {
        var result = ParseJsonDict<string>(
            "{\"yachtworld.com\":\"cloudflare\"}",
            "ProtectedDomainsJson");
        Assert.True(result.ContainsKey("yachtworld.com"),
            $"missing 'yachtworld.com' key in parsed protected-domains dict; present keys: [{string.Join(",", result.Keys)}]");
        Assert.Equal("cloudflare", result["yachtworld.com"]);
        Assert.True(result.Count == 1,
            $"expected exactly 1 entry, got {result.Count}");
    }

    [Fact]
    public void MalformedJson_ThrowsInvalidOperationException()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ParseJsonDict<double>("{not json", "DomainTimeoutMultipliersJson"));

        Assert.True(ex.Message.Contains("DomainTimeoutMultipliersJson"),
            $"error message must name the offending field so operators can locate the bad row; got: {ex.Message}");
        Assert.True(ex.Message.Contains("admin UI"),
            $"error message must direct operators to the admin UI for remediation; got: {ex.Message}");
        Assert.NotNull(ex.InnerException);
        Assert.IsType<JsonException>(ex.InnerException);
    }

    [Fact]
    public void WrongTypeInJson_ThrowsInvalidOperationException()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ParseJsonDict<double>(
                "{\"x\":\"not-a-number\"}",
                "DomainTimeoutMultipliersJson"));

        Assert.True(ex.Message.Contains("DomainTimeoutMultipliersJson"),
            $"type-mismatch failure must still surface the field name for diagnosis; got: {ex.Message}");
        Assert.NotNull(ex.InnerException);
        Assert.IsType<JsonException>(ex.InnerException);
    }
}

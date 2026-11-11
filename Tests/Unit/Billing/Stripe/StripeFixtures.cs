using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SailNexus.Extensions;
using SailNexus.Services.Users;
using Stripe;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// Recorded Stripe JSON for the S01 simulator seam.
///
/// Each fixture under <c>fixtures/*.json</c> is a Stripe API object shaped
/// after the Stripe.net 47.3.0 models and the API reference (see
/// REFACTOR_PLAN S01 "code-derived": the shapes are not captured traffic).
/// Fixtures are embedded resources with <c>{{token}}</c> placeholders that
/// <see cref="Render"/> fills; a placeholder left unfilled throws, so a
/// fixture can never silently ship a literal <c>{{…}}</c> to the code under
/// test.
///
/// Token values: a <see cref="string"/> is JSON-escaped for a position
/// inside quotes; a number is written invariantly; <see cref="Raw"/> /
/// <see cref="Json"/> insert JSON as-is for unquoted positions (objects,
/// nullable fields).
/// </summary>
public static class StripeFixtures
{
    private const string ResourcePrefix = "StripeFixtures.";
    private static readonly Regex Token = new(@"\{\{([a-z_]+)\}\}", RegexOptions.Compiled);

    /// <summary>JSON inserted verbatim at an unquoted token position.</summary>
    public sealed record RawJson(string Value);

    public static RawJson Raw(string json) => new(json);

    /// <summary>Serialises any value (string, null, dictionary …) as a JSON literal.</summary>
    public static RawJson Json(object? value) => new(JsonSerializer.Serialize(value));

    public static IReadOnlyList<string> Names { get; } = typeof(StripeFixtures).Assembly
        .GetManifestResourceNames()
        .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
        .Select(n => n[ResourcePrefix.Length..^".json".Length])
        .OrderBy(n => n, StringComparer.Ordinal)
        .ToList();

    public static string Load(string name)
    {
        using var stream = typeof(StripeFixtures).Assembly.GetManifestResourceStream($"{ResourcePrefix}{name}.json")
            ?? throw new InvalidOperationException(
                $"Stripe fixture '{name}' is not embedded. Known: {string.Join(", ", Names)}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The placeholder names a fixture declares.</summary>
    public static IReadOnlySet<string> Tokens(string name) =>
        Token.Matches(Load(name)).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    public static string Render(string name, IReadOnlyDictionary<string, object?> values)
    {
        var template = Load(name);
        var missing = Tokens(name).Where(t => !values.ContainsKey(t)).OrderBy(t => t).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Stripe fixture '{name}' needs values for: {string.Join(", ", missing)}");
        }

        var rendered = Token.Replace(template, m => Format(values[m.Groups[1].Value]));
        using (JsonDocument.Parse(rendered))
        {
            // Throws if a substitution produced invalid JSON.
        }
        return rendered;
    }

    public static string Render(string name, params (string Key, object? Value)[] values) =>
        Render(name, values.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal));

    /// <summary>A Stripe list envelope around already-rendered objects.</summary>
    public static string List(string url, IEnumerable<string> items) =>
        Render("list", ("url", url), ("data", Raw("[" + string.Join(",", items) + "]")));

    /// <summary>A Stripe error body, as the API returns for 4xx responses.</summary>
    public static string Error(string code, string message) =>
        Render("error", ("code", code), ("message", message));

    /// <summary>Deserialises through Stripe.net's own converter, exactly as the SDK does.</summary>
    public static T Parse<T>(string json) where T : IStripeEntity => StripeEntity.FromJson<T>(json);

    /// <summary>
    /// A real <see cref="StripeClient"/> built by the production
    /// <see cref="StripeClientFactory"/> over <paramref name="handler"/>, with
    /// network retries off so a scripted failure is seen exactly once.
    /// </summary>
    public static IStripeClient CreateClient(HttpMessageHandler handler, string apiKey = StripeSimulator.ApiKey) =>
        StripeClientFactory.Create(new StripeApiSettings(apiKey), handler, maxNetworkRetries: 0);

    public static long Unix(DateTimeOffset at) => at.ToUnixTimeSeconds();

    private static string Format(object? value) => value switch
    {
        null => "null",
        RawJson raw => raw.Value,
        string s => JsonEncodedText.Encode(s).ToString(),
        bool b => b ? "true" : "false",
        DateTimeOffset dto => dto.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new ArgumentException($"Unsupported fixture token value type {value.GetType().Name}"),
    };
}

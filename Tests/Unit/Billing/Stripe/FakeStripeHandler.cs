using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>One request the Stripe client sent, decoded the way the Stripe API reads it.</summary>
public sealed record FakeStripeRequest(
    HttpMethod Method,
    string Path,
    IReadOnlyDictionary<string, string> RouteValues,
    IReadOnlyDictionary<string, string> Query,
    IReadOnlyDictionary<string, string> Form,
    string? BearerKey,
    string? IdempotencyKey)
{
    /// <summary>A form field (POST) or query parameter (GET), e.g. <c>metadata[user_id]</c>.</summary>
    public string? Param(string key) =>
        Form.TryGetValue(key, out var f) ? f : Query.TryGetValue(key, out var q) ? q : null;

    public string Route(string name) => RouteValues[name];

    public override string ToString() => $"{Method} {Path}";
}

/// <summary>A scripted Stripe answer.</summary>
public sealed record FakeStripeResponse(HttpStatusCode Status, string Json)
{
    public static FakeStripeResponse Ok(string json) => new(HttpStatusCode.OK, json);

    public static FakeStripeResponse NotFound(string code, string message) =>
        new(HttpStatusCode.NotFound, StripeFixtures.Error(code, message));
}

/// <summary>
/// The S01 fake <see cref="HttpMessageHandler"/>: matches method + path
/// template (<c>/v1/customers/{id}</c>) to recorded JSON. Every request is
/// recorded with its decoded form/query parameters and the bearer key, so a
/// test asserts on what the app actually asked Stripe for.
///
/// An unmatched request is answered with a Stripe-shaped 404
/// (<c>fake_route_missing</c>) — not retried by the SDK, surfaced as a
/// <c>StripeException</c> naming the route — and is kept in
/// <see cref="Unmatched"/> so a test can assert the app made no call the
/// script did not expect. Nothing ever reaches the network.
/// </summary>
public sealed class FakeStripeHandler : HttpMessageHandler
{
    private readonly List<Route> _routes = new();
    private readonly ConcurrentQueue<FakeStripeRequest> _requests = new();
    private readonly ConcurrentQueue<FakeStripeRequest> _unmatched = new();

    public IReadOnlyList<FakeStripeRequest> Requests => _requests.ToList();

    public IReadOnlyList<FakeStripeRequest> Unmatched => _unmatched.ToList();

    /// <summary>Registers a route; the first registered match wins.</summary>
    public FakeStripeHandler On(HttpMethod method, string pathTemplate, Func<FakeStripeRequest, FakeStripeResponse> respond)
    {
        lock (_routes)
        {
            _routes.Add(new Route(method, pathTemplate, Compile(pathTemplate), respond));
        }
        return this;
    }

    /// <summary>
    /// Registers a route AHEAD of every existing one — how a test scripts a failure for a
    /// path the <see cref="StripeSimulator"/> already answers.
    /// </summary>
    public FakeStripeHandler Override(HttpMethod method, string pathTemplate, Func<FakeStripeRequest, FakeStripeResponse?> respond)
    {
        lock (_routes)
        {
            _routes.Insert(0, new Route(method, pathTemplate, Compile(pathTemplate), respond));
        }
        return this;
    }

    public FakeStripeHandler On(HttpMethod method, string pathTemplate, Func<FakeStripeRequest, string> respondJson) =>
        On(method, pathTemplate, r => FakeStripeResponse.Ok(respondJson(r)));

    /// <summary>Routes a request to a fixture rendered with the route values plus <paramref name="values"/>.</summary>
    public FakeStripeHandler OnFixture(HttpMethod method, string pathTemplate, string fixture, params (string Key, object? Value)[] values) =>
        On(method, pathTemplate, r =>
        {
            var all = values.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);
            foreach (var (k, v) in r.RouteValues)
            {
                all.TryAdd(k, v);
            }
            return StripeFixtures.Render(fixture, all);
        });

    public IReadOnlyList<FakeStripeRequest> RequestsTo(HttpMethod method, string pathPrefix) =>
        Requests.Where(r => r.Method == method && r.Path.StartsWith(pathPrefix, StringComparison.Ordinal)).ToList();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var query = Flatten(QueryHelpers.ParseQuery(request.RequestUri.Query));
        var form = request.Content is null
            ? new Dictionary<string, string>()
            : Flatten(QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken)));
        var bearer = request.Headers.Authorization is { Scheme: "Bearer" } auth ? auth.Parameter : null;
        var idempotency = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.FirstOrDefault() : null;

        Route[] routes;
        lock (_routes)
        {
            routes = _routes.ToArray();
        }

        foreach (var route in routes)
        {
            if (route.Method != request.Method) continue;
            var match = route.Pattern.Match(path);
            if (!match.Success) continue;

            var routeValues = route.Pattern.GetGroupNames()
                .Where(g => !int.TryParse(g, out _))
                .ToDictionary(g => g, g => Uri.UnescapeDataString(match.Groups[g].Value), StringComparer.Ordinal);
            var recorded = new FakeStripeRequest(request.Method, path, routeValues, query, form, bearer, idempotency);
            var answer = route.Respond(recorded);
            if (answer is null) continue; // an Override that declines this request
            _requests.Enqueue(recorded);
            return Respond(answer);
        }

        var unmatched = new FakeStripeRequest(request.Method, path, new Dictionary<string, string>(), query, form, bearer, idempotency);
        _requests.Enqueue(unmatched);
        _unmatched.Enqueue(unmatched);
        return Respond(FakeStripeResponse.NotFound(
            "fake_route_missing", $"FakeStripeHandler: no route for {request.Method} {path}"));
    }

    private static HttpResponseMessage Respond(FakeStripeResponse response) => new(response.Status)
    {
        Content = new StringContent(response.Json, Encoding.UTF8, "application/json"),
        Headers = { { "Request-Id", $"req_fake_{Guid.NewGuid():N}" } },
    };

    private static Dictionary<string, string> Flatten(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> values) =>
        values.ToDictionary(kv => kv.Key, kv => kv.Value.ToString(), StringComparer.Ordinal);

    private static Regex Compile(string template)
    {
        var pattern = Regex.Replace(Regex.Escape(template), @"\\\{([a-z_]+)\}", "(?<$1>[^/]+)");
        return new Regex("^" + pattern + "$", RegexOptions.Compiled);
    }

    private sealed record Route(
        HttpMethod Method,
        string Template,
        Regex Pattern,
        Func<FakeStripeRequest, FakeStripeResponse?> Respond);
}

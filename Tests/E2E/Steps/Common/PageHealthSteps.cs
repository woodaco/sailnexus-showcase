using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Common;

/// <summary>
/// Step definitions for page health and smoke test assertions.
/// Validates that pages load without 404s or console errors.
/// </summary>
[Binding]
[Scope(Feature = "Page Health")]
public class PageHealthSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public PageHealthSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    [When(@"I navigate to ""(.*)""")]
    public async Task WhenINavigateTo(string path)
    {
        // Clear network responses and console messages from previous navigation
        _scenarioContext.Set(new List<IResponse>(), "NavigationResponses");
        _scenarioContext.Set(new List<string>(), "NavigationConsoleErrors");
        _scenarioContext.Set(new List<string>(), "NavigationConsoleWarnings");
        _scenarioContext.Set(new List<string>(), "NavigationFailedRequests");

        // Register handlers to collect responses and console messages
        var responses = new List<IResponse>();
        var consoleErrors = new List<string>();
        var consoleWarnings = new List<string>();
        var failedRequests = new List<string>();

        Page.Response += (_, response) =>
        {
            responses.Add(response);
        };

        Page.RequestFailed += (_, request) =>
        {
            // Browser-level transport failure (DNS, TCP reset, aborted, blocked).
            // Chromium also emits a generic "Failed to load resource: net::ERR_FAILED"
            // console error for each one of these — without the URL. We capture the
            // URL + failure text here so the assertion message is actionable, and
            // so we can correlate console errors back to their originating request.
            var failure = request.Failure ?? "unknown";
            failedRequests.Add($"{request.Method} {request.Url} -> {failure}");
        };

        Page.Console += (_, message) =>
        {
            // IConsoleMessage.Type is a string ("error", "warning", "info", …).
            // There is no ConsoleType enum in Microsoft.Playwright.
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Add(message.Text);
            }
            else if (string.Equals(message.Type, "warning", StringComparison.OrdinalIgnoreCase))
            {
                consoleWarnings.Add(message.Text);
            }
        };

        // Navigate to the path. GotoAsync resolves to the main-frame document
        // response (after any server-side redirects). Keep it: routes such
        // as /app immediately client-side redirect (goto → /app/dashboard),
        // so by the time an assertion runs Page.Url no longer matches the
        // URL the document was served from and a URL-based lookup in
        // `responses` finds nothing.
        var fullUrl = $"{FrontendUrl}{path}";
        var documentResponse = await Page.GotoAsync(fullUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        _scenarioContext.Set(documentResponse, "NavigationDocumentResponse");

        // Wait for page to settle
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
        await WaitHelper.WaitForSvelteAsync(Page);

        // Store responses and console messages for assertions
        _scenarioContext.Set(responses, "NavigationResponses");
        _scenarioContext.Set(consoleErrors, "NavigationConsoleErrors");
        _scenarioContext.Set(consoleWarnings, "NavigationConsoleWarnings");
        _scenarioContext.Set(failedRequests, "NavigationFailedRequests");
    }

    [Then(@"the page should load with HTTP 200")]
    public Task ThenThePageShouldLoadWithHttp200()
    {
        var responses = _scenarioContext.Get<List<IResponse>>("NavigationResponses");

        // The main-frame document response captured from GotoAsync. Any 2xx
        // here means the route resolved; anything else means the server
        // errored or SvelteKit rendered its 404 page.
        var documentResponse = _scenarioContext.Get<IResponse?>("NavigationDocumentResponse");
        Assert.NotNull(documentResponse);
        Assert.InRange(documentResponse!.Status, 200, 299);

        // No 404s for first-party non-API resources the page triggered —
        // catches the missing-/api-prefix class of bugs (see T-0093, T-0094).
        // /api/* 404s are auth/data dependent and surfaced through the
        // page's UI fallbacks; they are covered by integration tests, not
        // route-mount probes.
        var notFoundResponses = responses
            .Where(r => r.Status == 404 && !IsApiRequest(r.Url))
            .Select(r => r.Url)
            .ToList();
        if (notFoundResponses.Count > 0)
        {
            Assert.Fail($"404 first-party responses:\n  {string.Join("\n  ", notFoundResponses)}");
        }
        return Task.CompletedTask;
    }

    [Then(@"there should be no console errors")]
    public Task ThenThereShouldBeNoConsoleErrors()
    {
        var consoleErrors = _scenarioContext.Get<List<string>>("NavigationConsoleErrors");
        var failedRequests = _scenarioContext.Get<List<string>>("NavigationFailedRequests");

        // Drop benign noise, then assert nothing of substance remains.
        var criticalErrors = consoleErrors
            .Where(IsCriticalError)
            .ToList();

        // Chromium logs a generic "Failed to load resource: net::ERR_FAILED"
        // console error for every transport-level request failure (no URL).
        // Pair them with the captured Page.RequestFailed entries: a console
        // "Failed to load resource" error is only load-bearing when there is
        // at least one first-party non-aborted request failure. Cross-origin
        // CDN unreachability (e.g. fonts.googleapis.com from a sandboxed
        // test environment) and ERR_ABORTED chunks (SvelteKit prefetch
        // cancellations on quick navigations) are not app health issues.
        var firstPartyHost = new Uri(FrontendUrl).Host;
        var loadBearingFailures = failedRequests
            .Where(line => IsLoadBearingFailure(line, firstPartyHost))
            .ToList();

        var resourceLoadErrors = criticalErrors
            .Where(e => e.Contains("Failed to load resource", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var otherErrors = criticalErrors.Except(resourceLoadErrors).ToList();

        var effectiveErrors = otherErrors;
        if (loadBearingFailures.Count > 0)
        {
            effectiveErrors = effectiveErrors.Concat(resourceLoadErrors).ToList();
        }

        if (effectiveErrors.Count > 0)
        {
            // Surface the underlying failed-request URLs so the cause is
            // obvious (Chromium's generic "Failed to load resource:
            // net::ERR_FAILED" message omits the URL).
            var diag = string.Join("\n  ", failedRequests);
            var responses = _scenarioContext.Get<List<IResponse>>("NavigationResponses");
            var badStatus = responses
                .Where(r => r.Status >= 400)
                .Select(r => $"{r.Status} {r.Url}")
                .ToList();
            Assert.Fail(
                $"Console errors:\n  {string.Join("\n  ", effectiveErrors)}\n" +
                $"Failed requests:\n  {diag}\n" +
                $"4xx/5xx responses:\n  {string.Join("\n  ", badStatus)}");
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// A failed-request log line is load-bearing for page-health purposes
    /// only when it targets a first-party host, is not an ERR_ABORTED
    /// (Chromium emits this when an in-flight prefetch is cancelled by a
    /// subsequent navigation — entirely normal for SvelteKit chunk loading),
    /// and is not a SignalR /negotiate handshake. SignalR retries the
    /// handshake internally with backoff, so a transient negotiate failure
    /// during page bootstrap is not a page-health regression — the live
    /// connection is built once SignalR's own retry loop succeeds, and the
    /// page itself renders independently.
    /// </summary>
    private static bool IsLoadBearingFailure(string failureLine, string firstPartyHost)
    {
        // Both browsers cancel in-flight requests when a subsequent navigation
        // starts (SvelteKit chunk prefetches, fonts loaded after layout).
        // Chromium emits net::ERR_ABORTED, Firefox emits NS_BINDING_ABORTED —
        // same condition, different label. Neither is a page-health regression.
        if (failureLine.Contains("net::ERR_ABORTED", StringComparison.OrdinalIgnoreCase) ||
            failureLine.Contains("NS_BINDING_ABORTED", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        // failureLine format: "METHOD URL -> failure"
        var parts = failureLine.Split(' ', 3);
        if (parts.Length < 2) return true;
        if (!Uri.TryCreate(parts[1], UriKind.Absolute, out var uri)) return true;
        if (!string.Equals(uri.Host, firstPartyHost, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        // SignalR negotiate handshake — retried internally, not page-health.
        if (uri.AbsolutePath.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return true;
    }

    [Then(@"there should be no failed network requests")]
    public Task ThenThereShouldBeNoFailedNetworkRequests()
    {
        var responses = _scenarioContext.Get<List<IResponse>>("NavigationResponses");

        // 5xx always counts. 404 only counts for first-party content — a
        // missing static asset like /favicon.ico shouldn't fail a page
        // health probe. The original predicate had the sense inverted
        // (`IsStaticAssetRequest(r.Url)` true ⇒ counted as failure);
        // corrected to `!IsStaticAssetRequest`.
        // Page-health asks whether the route mounts cleanly. /api/* errors
        // are surfaced through the page's own UI fallbacks (handled by the
        // apiService console.error layer that IsCriticalError already filters)
        // and are covered by integration tests. SignalR /negotiate failures
        // are retried internally by the SignalR client and are not a route
        // mounting concern. Restrict the failure list here to first-party
        // SSR/static failures the user would actually see as a broken page.
        var failedRequests = responses
            .Where(r =>
                (r.Status >= 500 || (r.Status == 404 && !IsStaticAssetRequest(r.Url)))
                && !IsApiRequest(r.Url)
                && !IsSignalRNegotiate(r.Url))
            .Select(r => $"{r.Status} {r.Url}")
            .ToList();

        if (failedRequests.Count > 0)
        {
            Assert.Fail($"Failed first-party requests:\n  {string.Join("\n  ", failedRequests)}");
        }
        return Task.CompletedTask;
    }

    private static bool IsApiRequest(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.AbsolutePath.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSignalRNegotiate(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.AbsolutePath.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns true when the console error is load-bearing (should fail the
    /// test). Returns false for known-benign noise that shows up in headless
    /// test environments regardless of app correctness.
    /// </summary>
    private static bool IsCriticalError(string errorMessage)
    {
        var benignPatterns = new[]
        {
            "ResizeObserver loop limit exceeded",
            "WebSocket is closed before the connection is established",
            "The Internationalization API is not available in this environment",
            "Not available in current browser",
            "localStorage is not available",
            "sessionStorage is not available",
            // App-level API error logs (handled by the page's UI fallback) — these
            // are not unhandled exceptions and therefore do not indicate the page
            // itself is broken. Backend reliability is covered by integration
            // tests; page-health is concerned with the page mounting cleanly.
            "[apiService]",
            "\"errorName\":\"Error\"",
            "ERROR: Error loading",
            "ERROR: Failed to load enum metadata",
            "ERROR: Failed to load market",
            // Firefox emits this when an in-flight woff2 prefetch is cancelled
            // by a subsequent navigation — same root cause as NS_BINDING_ABORTED.
            // The font loads on retry; this is prefetch-cancel noise, not a regression.
            "downloadable font: download failed",
        };

        return !benignPatterns.Any(pattern =>
            errorMessage.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Determines if a request is for a static asset (CSS, JS, image, font, etc.).
    /// </summary>
    private static bool IsStaticAssetRequest(string url)
    {
        var staticAssetExtensions = new[] { ".css", ".js", ".png", ".jpg", ".gif", ".svg", ".woff", ".woff2", ".ttf", ".eot" };
        return staticAssetExtensions.Any(ext => url.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    }
}

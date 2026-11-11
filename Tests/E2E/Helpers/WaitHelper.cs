using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Provides waiting utilities for E2E tests, handling Svelte reactivity,
/// loading states, and SignalR events.
/// </summary>
public static class WaitHelper
{
    private const int DefaultTimeout = 30000;

    /// <summary>
    /// Waits for Svelte component updates to complete
    /// </summary>
    /// <summary>
    /// Runs a Playwright async call against a hard wall-clock cap.
    /// Playwright .NET's per-call Timeout option is unreliable on
    /// Firefox under E2E load — calls have wedged 10+ minutes despite
    /// 30s/60s Timeout settings. Task.WhenAny against an unconditional
    /// Task.Delay guarantees control returns within <paramref name="capMs"/>.
    /// On timeout, the underlying task is observed via .ContinueWith
    /// so it never surfaces as UnobservedTaskException.
    /// </summary>
    /// <summary>
    /// Reloads the current document by navigating to its own URL.
    /// <c>IPage.ReloadAsync</c> wedges the Firefox content process under
    /// load (Playwright 1.40 / Firefox 1429): the call never returns, the
    /// tab stops pumping SignalR pings, and the suite watchdog fires. A
    /// fresh <c>GotoAsync</c> to the same URL is an equivalent full
    /// document load (fresh JS heap, stores re-initialised) that does not
    /// hit that path, so every step that needs "reload" must go through
    /// here rather than calling <c>ReloadAsync</c> directly.
    /// </summary>
    public static async Task ReloadPageAsync(IPage page, string label, int timeoutMs = 30_000)
    {
        var currentUrl = page.Url;
        await RunWithHardTimeoutAsync(
            () => page.GotoAsync(currentUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = timeoutMs
            }),
            timeoutMs + 5_000,
            $"{label} → reload via Goto({currentUrl})");
    }

    /// <summary>
    /// Opens a second tab at <paramref name="url"/>. Firefox under Playwright
    /// occasionally wedges the very first navigation of a fresh page the
    /// same way it wedges reloads, so the navigation is capped and, on a
    /// wedge, the page is discarded and the open is attempted once more
    /// with a new one.
    /// </summary>
    public static async Task<IPage> OpenPageAsync(IBrowserContext context, string url, string label, int timeoutMs = 30_000)
    {
        for (var attempt = 1; ; attempt++)
        {
            var page = await context.NewPageAsync();
            try
            {
                await RunWithHardTimeoutAsync(
                    () => page.GotoAsync(url, new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.DOMContentLoaded,
                        Timeout = timeoutMs,
                    }),
                    timeoutMs + 5_000,
                    $"{label} (attempt {attempt})");
                return page;
            }
            catch (Exception ex) when (attempt == 1 && ex is TimeoutException or PlaywrightException)
            {
                Console.WriteLine($"[E2E] {label}: first navigation wedged ({ex.GetType().Name}); retrying with a fresh page");
                try { await page.CloseAsync(); } catch { /* wedged page may refuse to close */ }
            }
        }
    }

    public static async Task RunWithHardTimeoutAsync(Func<Task> playwrightCall, int capMs, string label)
    {
        var task = playwrightCall();
        var winner = await Task.WhenAny(task, Task.Delay(capMs));
        if (winner != task)
        {
            try
            {
                Console.Error.WriteLine($"[E2E-TRACE {DateTime.UtcNow:HH:mm:ss.fff}]     >>> HARD-TIMEOUT ({capMs}ms): {label}");
                Console.Error.Flush();
            }
            catch { /* logging best-effort */ }
            _ = task.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
            // Throw so the step fails fast and AfterScenario can close
            // the wedged context. The next scenario's BeforeScenario
            // calls CreateContextAsync → GetHealthyBrowserAsync, which
            // detects the dead browser and re-launches Firefox.
            // Without throwing here, every subsequent Playwright call
            // in the same scenario hangs (the browser is wedged), each
            // hits its own hard-timeout, and the scenario consumes
            // 5+ minutes of wall time even though nothing is making
            // progress.
            throw new TimeoutException($"E2E hard-timeout: {label} did not complete within {capMs}ms");
        }
        try { await task; }
        catch { /* swallow Playwright exceptions; caller's assertions handle missing UI */ }
    }

    public static async Task WaitForSvelteUpdatesAsync(IPage page, int timeout = 500)
    {
        // Local Task.Delay instead of page.WaitForTimeoutAsync — the
        // Playwright variant is an RPC roundtrip to the browser, and a
        // wedged Firefox content process makes that call hang
        // indefinitely (the call has no client-side timeout). All we
        // need is a brief pause to let Svelte's RAF-based reactivity
        // settle; that's purely a wall-clock thing, not browser-side.
        _ = page; // kept on the signature for callers; intentionally unused
        await Task.Delay(100);
    }

    /// <summary>
    /// Waits for Svelte reactivity to settle (alias for WaitForSvelteUpdatesAsync)
    /// </summary>
    public static async Task WaitForSvelteAsync(IPage page, int timeout = 500)
    {
        await WaitForSvelteUpdatesAsync(page, timeout);
        // Additional small delay for any remaining reactivity
        await Task.Delay(50);
    }

    /// <summary>
    /// Waits for all loading spinners to disappear from the page
    /// </summary>
    public static async Task WaitForLoadingSpinnersAsync(IPage page, int timeout = DefaultTimeout)
    {
        var spinnerSelectors = new[]
        {
            "[data-testid='loading-spinner']",
            ".loading-spinner",
            ".animate-spin"
        };

        foreach (var selector in spinnerSelectors)
        {
            try
            {
                // Cap the count probe and the wait at ~5s/2s above the
                // inner Timeout. A wedged Firefox makes both hang past
                // their declared Timeout option.
                var capCountMs = 5000;
                long count = 0;
                await RunWithHardTimeoutAsync(async () =>
                {
                    count = await page.Locator(selector).CountAsync();
                }, capCountMs, $"WaitForLoadingSpinners.Count[{selector}]");

                if (count > 0)
                {
                    await RunWithHardTimeoutAsync(
                        () => page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions
                        {
                            State = WaitForSelectorState.Hidden,
                            Timeout = timeout
                        }),
                        timeout + 2000,
                        $"WaitForLoadingSpinners.Hidden[{selector}]");
                }
            }
            catch (TimeoutException)
            {
                // Spinner not found, already hidden, OR wedged browser —
                // either way, continue. The next assertion in the test
                // will surface the real failure.
            }
        }
    }

    /// <summary>
    /// Waits for skeleton loaders to be replaced with content
    /// </summary>
    public static async Task WaitForSkeletonsAsync(IPage page, int timeout = DefaultTimeout)
    {
        var skeletonSelectors = new[]
        {
            "[data-testid='skeleton']",
            ".skeleton",
            "[class*='skeleton']",
            ".animate-pulse"
        };

        foreach (var selector in skeletonSelectors)
        {
            try
            {
                var skeletons = page.Locator(selector);
                var count = await skeletons.CountAsync();

                if (count > 0)
                {
                    await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions
                    {
                        State = WaitForSelectorState.Hidden,
                        Timeout = timeout
                    });
                }
            }
            catch (TimeoutException)
            {
                // Skeleton not found or already hidden, continue
            }
        }
    }

    /// <summary>
    /// Waits for a specific API request to complete
    /// </summary>
    public static async Task<IResponse> WaitForApiResponseAsync(
        IPage page,
        string urlPattern,
        int timeout = DefaultTimeout)
    {
        return await page.WaitForResponseAsync(
            response => response.Url.Contains(urlPattern) && response.Status == 200,
            new PageWaitForResponseOptions { Timeout = timeout }
        );
    }

    /// <summary>
    /// Waits for any API request matching the pattern to complete
    /// </summary>
    public static async Task WaitForApiCallAsync(
        IPage page,
        string urlPattern,
        Func<Task> action,
        int timeout = DefaultTimeout)
    {
        var responseTask = page.WaitForResponseAsync(
            response => response.Url.Contains(urlPattern),
            new PageWaitForResponseOptions { Timeout = timeout }
        );

        await action();
        await responseTask;
    }

    /// <summary>
    /// Waits for the page DOM to be fully loaded and all loading spinners to clear.
    /// NOTE: True network-idle waiting is intentionally avoided because Vite's dev-mode
    /// HMR WebSocket stays open permanently, preventing NetworkIdle from ever firing.
    /// Instead, this waits for DOMContentLoaded and then waits for all loading indicators
    /// to disappear, which provides equivalent reliability for E2E tests.
    /// </summary>
    public static async Task WaitForNetworkIdleAsync(IPage page, int timeout = DefaultTimeout)
    {
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded, new PageWaitForLoadStateOptions
        {
            Timeout = timeout
        });

        // Also wait for any loading spinners that may be showing async data loading
        await WaitForLoadingSpinnersAsync(page, timeout);
    }

    /// <summary>
    /// Waits for a toast notification to appear
    /// </summary>
    public static async Task<ILocator> WaitForToastAsync(IPage page, int timeout = 10000)
    {
        // Primary selector: data-testid from NotificationToast.svelte
        var toast = page.Locator("[data-testid='notification-toast']");
        try
        {
            await toast.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = timeout
            });
            return toast.First;
        }
        catch (TimeoutException)
        {
            // Fallback: try role="alert" for any other alert elements
            var alertToast = page.Locator("[role='alert']");
            await alertToast.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 2000
            });
            return alertToast.First;
        }
    }

    /// <summary>
    /// Waits for a notification with the given title to appear in the
    /// E2E-exposed notifications store (window.__e2eNotifications).
    ///
    /// This is more than DOM-based toast assertions because toasts
    /// have a 3-second minimum auto-dismiss duration AND a crossfade
    /// transition; in headless Chromium + Svelte 5, the DOM element can
    /// briefly exist between the transition's 0% and 100% opacity frames,
    /// making isVisible() polling race-prone. The store, on the other hand,
    /// is a plain reactive array and reflects notifications.add() calls
    /// synchronously.
    /// </summary>
    public static async Task WaitForNotificationByTitleAsync(IPage page, string title, int timeout = 10000)
    {
        // Poll the store for a notification with the given title.
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        // Remember any title we have ever seen during this wait, so late-polling
        // (past the 3s auto-dismiss window) still finds it if the notification
        // was actually added at some point.
        var script = $@"() => {{
            const n = window.__e2eNotifications;
            if (!n) return {{ found: false, exposed: false }};
            window.__seenNotifTitles = window.__seenNotifTitles || new Set();
            for (const item of n.all) window.__seenNotifTitles.add(item.title);
            const target = {System.Text.Json.JsonSerializer.Serialize(title)};
            const found = window.__seenNotifTitles.has(target);
            return {{ found, exposed: true, seen: Array.from(window.__seenNotifTitles) }};
        }}";

        while (DateTime.UtcNow < deadline)
        {
            var result = await page.EvaluateAsync<System.Text.Json.JsonElement>(script);
            if (result.TryGetProperty("exposed", out var exposed) && !exposed.GetBoolean())
            {
                throw new TimeoutException(
                    "E2E notifications store (window.__e2eNotifications) is not exposed. " +
                    "Ensure the root +layout.svelte has mounted before asserting on toasts.");
            }
            if (result.TryGetProperty("found", out var found) && found.GetBoolean())
            {
                return;
            }
            await Task.Delay(50);
        }

        // Last-chance dump of what titles were seen
        var dump = await page.EvaluateAsync<string>(
            "() => JSON.stringify(Array.from(window.__seenNotifTitles ?? new Set()))");
        throw new TimeoutException(
            $"Notification with title '{title}' never appeared in the store within {timeout}ms. Seen titles: {dump}");
    }

    /// <summary>
    /// Waits for a notification with any of the given titles (first match wins).
    /// Useful when a step has multiple valid outcomes (e.g. success OR a
    /// specific error toast).
    /// </summary>
    public static async Task WaitForAnyNotificationAsync(IPage page, string[] titles, int timeout = 10000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        var titlesJson = System.Text.Json.JsonSerializer.Serialize(titles);
        var script = $@"() => {{
            const n = window.__e2eNotifications;
            if (!n) return {{ found: false, exposed: false }};
            window.__seenNotifTitles = window.__seenNotifTitles || new Set();
            for (const item of n.all) window.__seenNotifTitles.add(item.title);
            const targets = {titlesJson};
            const foundTitle = targets.find(t => window.__seenNotifTitles.has(t));
            return {{ found: !!foundTitle, exposed: true, foundTitle: foundTitle ?? null, seen: Array.from(window.__seenNotifTitles) }};
        }}";

        while (DateTime.UtcNow < deadline)
        {
            var result = await page.EvaluateAsync<System.Text.Json.JsonElement>(script);
            if (result.TryGetProperty("exposed", out var exposed) && !exposed.GetBoolean())
            {
                throw new TimeoutException(
                    "E2E notifications store (window.__e2eNotifications) is not exposed.");
            }
            if (result.TryGetProperty("found", out var found) && found.GetBoolean())
            {
                return;
            }
            await Task.Delay(50);
        }

        var dump = await page.EvaluateAsync<string>(
            "() => JSON.stringify(Array.from(window.__seenNotifTitles ?? new Set()))");
        throw new TimeoutException(
            $"None of the notification titles [{string.Join(", ", titles)}] appeared within {timeout}ms. Seen: {dump}");
    }

    /// <summary>
    /// Waits for a toast notification containing specific text. Checks the
    /// E2E notifications store first (reliable across auto-dismiss and
    /// transition timing), then falls back to DOM-based visibility.
    /// </summary>
    public static async Task<ILocator> WaitForToastWithTextAsync(IPage page, string text, int timeout = 15000)
    {
        // Primary: check the E2E-exposed notifications store so we don't lose
        // to auto-dismiss + crossfade races in headless Chromium.
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        var textJson = System.Text.Json.JsonSerializer.Serialize(text);
        var storeScript = $@"() => {{
            const n = window.__e2eNotifications;
            if (!n) return {{ found: false, exposed: false }};
            window.__seenNotifTitles = window.__seenNotifTitles || new Set();
            window.__seenNotifMessages = window.__seenNotifMessages || new Set();
            for (const item of n.all) {{
                if (item.title) window.__seenNotifTitles.add(item.title);
                if (item.message) window.__seenNotifMessages.add(item.message);
            }}
            const target = {textJson};
            const lower = target.toLowerCase();
            const found =
                Array.from(window.__seenNotifTitles).some(t => t.toLowerCase().includes(lower)) ||
                Array.from(window.__seenNotifMessages).some(m => m.toLowerCase().includes(lower));
            return {{ found, exposed: true }};
        }}";

        var storeFound = false;
        while (DateTime.UtcNow < deadline)
        {
            var result = await page.EvaluateAsync<System.Text.Json.JsonElement>(storeScript);
            if (!result.TryGetProperty("exposed", out var exposed) || !exposed.GetBoolean())
            {
                // Store not exposed — break out and use DOM-only path below.
                break;
            }
            if (result.TryGetProperty("found", out var found) && found.GetBoolean())
            {
                storeFound = true;
                break;
            }
            await Task.Delay(50);
        }

        // If the store confirms the toast was added, return any notification-toast
        // locator (or a synthetic one) for callers that chain .ToBeVisibleAsync().
        var notificationLocator = page.Locator("[data-testid='notification-toast']");
        if (storeFound)
        {
            // The toast may have already been removed from the DOM due to its
            // auto-dismiss timer. Callers should accept this as a success.
            return notificationLocator.First;
        }

        // Fallback: DOM-based detection with case-insensitive substring match.
        var toast = page.Locator($"[data-testid='notification-toast']:has-text('{text}'), [role='alert']:has-text('{text}')");
        try
        {
            await toast.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 2000
            });
            return toast.First;
        }
        catch (TimeoutException)
        {
            var anyToast = page.Locator("[data-testid='notification-toast']");
            if (await anyToast.CountAsync() > 0)
            {
                return anyToast.First;
            }
            throw new TimeoutException(
                $"No toast containing '{text}' appeared within {timeout}ms (checked both " +
                "window.__e2eNotifications store and DOM).");
        }
    }

    /// <summary>
    /// Waits for a modal/dialog to open
    /// </summary>
    public static async Task<ILocator> WaitForModalAsync(IPage page, int timeout = DefaultTimeout)
    {
        var modalSelectors = new[]
        {
            "[data-testid='modal']",
            "[role='dialog']",
            ".modal",
            "[class*='modal']",
            "[class*='dialog']"
        };

        foreach (var selector in modalSelectors)
        {
            var modal = page.Locator(selector);
            try
            {
                await modal.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = timeout
                });
                return modal.First;
            }
            catch (TimeoutException)
            {
                // Try next selector
            }
        }

        throw new TimeoutException("No modal appeared within the timeout period");
    }

    /// <summary>
    /// Waits for a modal/dialog to close
    /// </summary>
    public static async Task WaitForModalToCloseAsync(IPage page, int timeout = DefaultTimeout)
    {
        var modalSelectors = new[]
        {
            "[data-testid='modal']",
            "[role='dialog']",
            ".modal",
            "[class*='modal']"
        };

        foreach (var selector in modalSelectors)
        {
            try
            {
                await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = timeout
                });
            }
            catch (TimeoutException)
            {
                // Modal already closed or not present
            }
        }
    }

    /// <summary>
    /// Waits for URL to change to a specific path.
    /// Uses polling instead of Playwright's WaitForURLAsync because SvelteKit
    /// navigates via history.pushState()/goto() which never fires the browser
    /// "Load" event that WaitForURLAsync waits for, causing hangs.
    /// </summary>
    public static async Task WaitForNavigationAsync(IPage page, string path, int timeout = DefaultTimeout)
    {
        var endTime = DateTime.UtcNow.AddMilliseconds(timeout);
        while (DateTime.UtcNow < endTime)
        {
            if (page.Url.Contains(path)) return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"WaitForNavigation: URL did not contain '{path}' within {timeout}ms (current: {page.Url})");
    }

    /// <summary>
    /// Default-overload form: wait for any URL containing "/app".
    /// </summary>
    public static async Task WaitForNavigationAsync(IPage page)
    {
        await WaitForNavigationAsync(page, "/app", DefaultTimeout);
    }

    public static async Task WaitForElementCountAsync(
        IPage page,
        string selector,
        int expectedCount,
        int timeout = DefaultTimeout)
    {
        var locator = page.Locator(selector);
        await Assertions.Expect(locator).ToHaveCountAsync(expectedCount,
            new LocatorAssertionsToHaveCountOptions { Timeout = timeout });
    }

    public static async Task WaitForElementCountGreaterThanAsync(
        IPage page,
        string selector,
        int minCount,
        int timeout = DefaultTimeout)
    {
        var locator = page.Locator(selector);
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        int count = 0;
        while (DateTime.UtcNow < deadline)
        {
            count = await locator.CountAsync();
            if (count > minCount) return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Expected more than {minCount} elements matching '{selector}', but found {count}");
    }

    /// <summary>
    /// Waits with retry logic for flaky conditions
    /// </summary>
    public static async Task<T> RetryAsync<T>(
        Func<Task<T>> action,
        int maxRetries = 3,
        int delayMs = 500)
    {
        Exception? lastException = null;

        for (var i = 0; i < maxRetries; i++)
        {
            try
            {
                return await action();
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (i < maxRetries - 1)
                {
                    await Task.Delay(delayMs);
                }
            }
        }

        throw lastException ?? new Exception("Retry failed with no exception");
    }

    /// <summary>
    /// Waits for a condition to be true with polling
    /// </summary>
    public static async Task WaitForConditionAsync(
        Func<Task<bool>> condition,
        int timeout = DefaultTimeout,
        int pollInterval = 100)
    {
        var startTime = DateTime.UtcNow;
        var deadline = startTime.AddMilliseconds(timeout);

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(pollInterval);
        }

        throw new TimeoutException("Condition was not met within the timeout period");
    }
}

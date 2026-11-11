using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Step definitions for the Atlas Educational Content E2E feature
/// (Tests/E2E/Features/Atlas/AtlasContent.feature). Exercises the
/// pillar grid → individual pillar → glossary → constellation flow.
/// </summary>
[Binding]
public class AtlasContentSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public AtlasContentSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    [Given(@"I am on the atlas landing page")]
    public async Task GivenIAmOnTheAtlasLandingPage()
    {
        // The shared E2E fixture's ResetTestDataAsync clears every DbSet
        // — including AtlasPillars / AtlasGlossaryTerms which are normally
        // seeded by EF HasData. Re-seed the minimum atlas dataset the UI
        // and the pillar / glossary endpoints need before we navigate.
        await EnsureAtlasSeedDataAsync();

        var atlas = new AtlasPage(Page, FrontendUrl);
        await atlas.NavigateAsync();
        _scenarioContext.Set(atlas, "AtlasPage");
        _scenarioContext.Set(atlas, "CurrentPage");
    }

    /// <summary>
    /// Re-seed the atlas dataset via the test-fixtures HTTP surface so
    /// the /api/atlas/pillars, /api/atlas/glossary, and
    /// /api/atlas/pillars/{slug} endpoints all return non-empty results
    /// regardless of any prior scenario's reset. The endpoint is
    /// idempotent server-side.
    /// </summary>
    private async Task EnsureAtlasSeedDataAsync()
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        using var fixtures = new TestFixturesClient(serverFixture);
        await fixtures.SeedAtlasAsync();

        // Poll GET /api/atlas/pillars until the projection reflects the seed.
        // The atlas-seed endpoint can return 200 before the read-side query that
        // /api/atlas/pillars uses has caught up (cache, EF tracking, etc.). The
        // Svelte page renders the pillar grid behind a {#if pillars.length > 0}
        // guard, so an empty initial fetch leaves the grid hidden until reload.
        // Wait until the GET returns at least 3 pillars (15 are seeded; we use
        // 3 as a generous lower bound) before allowing navigation.
        using var http = new System.Net.Http.HttpClient
        {
            BaseAddress = new Uri(serverFixture.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(5),
        };
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var resp = await http.GetAsync("api/atlas/pillars");
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(
                        await resp.Content.ReadAsStringAsync());
                    var root = doc.RootElement;
                    int count = 0;
                    if (root.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        count = root.GetArrayLength();
                    }
                    else if (root.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        // Some envelopes wrap the array in { items: [...] } or { data: [...] }
                        if (root.TryGetProperty("items", out var items)
                            && items.ValueKind == System.Text.Json.JsonValueKind.Array)
                            count = items.GetArrayLength();
                        else if (root.TryGetProperty("data", out var data)
                            && data.ValueKind == System.Text.Json.JsonValueKind.Array)
                            count = data.GetArrayLength();
                        else if (root.TryGetProperty("pillars", out var pill)
                            && pill.ValueKind == System.Text.Json.JsonValueKind.Array)
                            count = pill.GetArrayLength();
                    }
                    if (count >= 3) return;
                }
            }
            catch
            {
                // Transient — retry within the deadline.
            }
            await Task.Delay(250);
        }
        // Fall through: navigation will surface the real failure if pillars
        // never appeared.
    }

    [Then(@"the atlas pillar grid should be visible")]
    public async Task ThenTheAtlasPillarGridShouldBeVisible()
    {
        var atlas = _scenarioContext.Get<AtlasPage>("AtlasPage");
        await atlas.PillarGridSection.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 60000
        });
        Assert.True(await atlas.PillarGridSection.IsVisibleAsync(),
            "Atlas pillar grid section should be visible.");
    }

    [Then(@"the atlas pillar grid should contain at least (.*) pillar card")]
    [Then(@"the atlas pillar grid should contain at least (.*) pillar cards")]
    public async Task ThenTheAtlasPillarGridShouldContainAtLeastPillarCards(int minimum)
    {
        var atlas = _scenarioContext.Get<AtlasPage>("AtlasPage");
        // Wait until the grid has hydrated and at least one pillar anchor appears.
        await atlas.PillarCards.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });
        var count = await atlas.GetPillarCardCountAsync();
        Assert.True(count >= minimum,
            $"Expected at least {minimum} pillar card(s) in the atlas grid, found {count}.");
    }

    [When(@"I open the first pillar from the atlas grid")]
    public async Task WhenIOpenTheFirstPillarFromTheAtlasGrid()
    {
        var atlas = _scenarioContext.Get<AtlasPage>("AtlasPage");
        // Make sure cards are present before clicking.
        await atlas.PillarCards.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });
        await atlas.OpenFirstPillarAsync();
    }

    [Then(@"I should be on an atlas pillar page")]
    public Task ThenIShouldBeOnAnAtlasPillarPage()
    {
        Assert.Contains("/app/atlas/pillar/", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the atlas pillar header should be visible")]
    public async Task ThenTheAtlasPillarHeaderShouldBeVisible()
    {
        // Pillar pages render an <h1> inside the gradient hero header.
        // Wait for it to appear; this confirms the pillar payload loaded.
        var heading = Page.Locator("h1").First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });
        var text = (await heading.TextContentAsync())?.Trim() ?? string.Empty;
        Assert.False(string.IsNullOrEmpty(text), "Pillar header heading should have text content.");
        // Loading placeholder uses an ellipsis ("Loading…"); ensure we're past it.
        Assert.DoesNotContain("Loading", text);
    }

    [When(@"I open the atlas glossary")]
    public async Task WhenIOpenTheAtlasGlossary()
    {
        var atlas = _scenarioContext.Get<AtlasPage>("AtlasPage");
        await atlas.OpenGlossaryAsync();
    }

    [Then(@"I should be on the atlas glossary page")]
    public Task ThenIShouldBeOnTheAtlasGlossaryPage()
    {
        Assert.Contains("/app/atlas/glossary", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the atlas glossary should list at least (.*) term")]
    [Then(@"the atlas glossary should list at least (.*) terms")]
    public async Task ThenTheAtlasGlossaryShouldListAtLeastTerms(int minimum)
    {
        // The glossary page renders either a term-count header
        // ("N of M terms") + per-letter sections, or a "No terms" empty
        // state, or a loading spinner. Wait for the spinner to disappear,
        // then assert at least `minimum` term cards (h3 inside the term
        // grid) are visible.
        var spinner = Page.Locator(".animate-spin");
        try
        {
            await spinner.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 30000
            });
        }
        catch (TimeoutException)
        {
            // No spinner ever appeared — fine.
        }

        // Each term renders as <h3 class="font-semibold ... maritime-font">
        // inside the per-letter grid.
        var termHeadings = Page.Locator("section h3.maritime-font");
        // Give Svelte a moment to materialize the list after data load.
        await termHeadings.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });
        var count = await termHeadings.CountAsync();
        Assert.True(count >= minimum,
            $"Expected at least {minimum} glossary term(s), found {count}.");
    }

    [When(@"I launch the constellation atlas")]
    public async Task WhenILaunchTheConstellationAtlas()
    {
        var atlas = _scenarioContext.Get<AtlasPage>("AtlasPage");
        await atlas.OpenConstellationAsync();
    }

    [Then(@"I should be on the atlas constellation page")]
    public Task ThenIShouldBeOnTheAtlasConstellationPage()
    {
        Assert.Contains("/app/atlas/constellation", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the constellation atlas frame should be visible")]
    public async Task ThenTheConstellationAtlasFrameShouldBeVisible()
    {
        // The constellation page renders a fixed full-screen black frame
        // containing either the lazy loader text, the WebGL component, or
        // a load-error message. The frame itself is the stable anchor:
        // a div with `fixed inset-0 bg-black` plus the back-link to the
        // atlas. Asserting the back-link is the most resilient signal that
        // the constellation route mounted.
        var backLink = Page.Locator("a[href='/app/atlas']").First;
        await backLink.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });
        Assert.True(await backLink.IsVisibleAsync(),
            "Constellation page back-link should be visible, indicating the constellation frame mounted.");
    }

    // ── W9-9: Bosun + entry reader + lab shell + lab-validation ────

    [When(@"I open the atlas bosun page")]
    public async Task WhenIOpenTheAtlasBosunPage()
    {
        await Page.GotoAsync($"{FrontendUrl.TrimEnd('/')}/app/atlas/bosun");
    }

    [Then(@"I should be on the atlas bosun page")]
    public Task ThenIShouldBeOnTheAtlasBosunPage()
    {
        Assert.Contains("/app/atlas/bosun", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the bosun question input should be visible")]
    public async Task ThenTheBosunQuestionInputShouldBeVisible()
    {
        // The bosun page renders a single text <input> for the question.
        var input = Page.Locator("input[type='text']").First;
        await input.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000,
        });
        Assert.True(await input.IsVisibleAsync(),
            "Bosun question input should be visible on the bosun page.");
    }

    [When(@"I open the first codex entry from the constellation graph")]
    public async Task WhenIOpenTheFirstCodexEntryFromTheConstellationGraph()
    {
        // The constellation/entries-all endpoint returns every published codex
        // entry; use it to pick a real seeded slug to navigate to. Avoids
        // depending on UI scroll-into-view for what is a navigation step.
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        using var http = new HttpClient
        {
            BaseAddress = new Uri(serverFixture.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        var resp = await http.GetAsync("api/atlas/entries/all");
        resp.EnsureSuccessStatusCode();
        using var doc = System.Text.Json.JsonDocument.Parse(
            await resp.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        Assert.True(data.GetArrayLength() > 0, "Atlas seed should produce at least one codex entry.");
        var firstSlug = data[0].GetProperty("slug").GetString();
        Assert.False(string.IsNullOrEmpty(firstSlug), "Codex entry slug should not be empty.");

        await Page.GotoAsync($"{FrontendUrl.TrimEnd('/')}/app/atlas/entry/{firstSlug}");
    }

    [Then(@"I should be on an atlas codex entry page")]
    public Task ThenIShouldBeOnAnAtlasCodexEntryPage()
    {
        Assert.Contains("/app/atlas/entry/", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the codex entry reader should display a body")]
    public async Task ThenTheCodexEntryReaderShouldDisplayABody()
    {
        // The reader renders the body MDX inside an <article>. Wait for
        // hydration + render, then assert the article is non-empty.
        var article = Page.Locator("article").First;
        await article.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000,
        });
        var text = await article.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Codex entry article should contain rendered body text.");
    }

    [When(@"I open the first interactive lab")]
    public async Task WhenIOpenTheFirstInteractiveLab()
    {
        var slug = await GetFirstLabSlugAsync();
        await Page.GotoAsync($"{FrontendUrl.TrimEnd('/')}/app/atlas/lab/{slug}");
        _scenarioContext.Set(slug, "FirstLabSlug");
    }

    [Then(@"I should be on an atlas lab page")]
    public Task ThenIShouldBeOnAnAtlasLabPage()
    {
        Assert.Contains("/app/atlas/lab/", Page.Url);
        return Task.CompletedTask;
    }

    [Then(@"the lab shell should display a lab title")]
    public async Task ThenTheLabShellShouldDisplayALabTitle()
    {
        // The shell renders an <h1> with the lab title once the GET
        // /api/atlas/labs/{slug} response lands. Allow time for that fetch
        // plus the Svelte 5 lazy lab component to mount its shell.
        var heading = Page.Locator("h1").First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000,
        });
        var title = (await heading.TextContentAsync())?.Trim() ?? string.Empty;
        Assert.False(string.IsNullOrEmpty(title), "Lab shell h1 should have text content.");
    }

    [When(@"I submit a lab completion score of (\d+) for the first interactive lab")]
    public async Task WhenISubmitALabCompletionScoreForTheFirstInteractiveLab(int score)
    {
        var slug = await GetFirstLabSlugAsync();

        // The Background logged in through the UI, so the probe picks the
        // session's JWT up from the page and adds the CSRF double-submit the
        // POST needs — a bare HttpClient here would be rejected before the
        // controller's score validation ever ran.
        var probe = new E2EApiProbe(_scenarioContext, _featureContext);
        var response = await probe.PostJsonAsync($"api/atlas/labs/{slug}/complete", new { ScorePct = score });
        _scenarioContext.Set(response, "LabCompleteResponse");
    }

    [Then(@"the lab completion response should be a 400 validation error")]
    public Task ThenTheLabCompletionResponseShouldBe400()
    {
        var response = _scenarioContext.Get<ProbeResponse>("LabCompleteResponse");
        Assert.True(response.StatusCode == 400,
            $"expected the controller to reject the out-of-range score with 400, got {response.Describe()}");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Resolve the first published lab slug via GET /api/atlas/labs. The
    /// atlas-seed fixture re-applies the full content corpus (labs
    /// included) after the per-feature database reset, so an empty page
    /// is a seed regression and fails the scenario outright.
    /// </summary>
    private async Task<string> GetFirstLabSlugAsync()
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        using var http = new HttpClient
        {
            BaseAddress = new Uri(serverFixture.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        var resp = await http.GetAsync("api/atlas/labs?pageSize=1");
        var body = await resp.Content.ReadAsStringAsync();
        Assert.True(resp.IsSuccessStatusCode, $"GET /api/atlas/labs returned {(int)resp.StatusCode}: {body}");
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        System.Text.Json.JsonElement items = default;
        var hasLabs = doc.RootElement.TryGetProperty("data", out var data)
                      && data.TryGetProperty("items", out items)
                      && items.ValueKind == System.Text.Json.JsonValueKind.Array
                      && items.GetArrayLength() > 0;
        Assert.True(hasLabs, $"Atlas seed should produce at least one interactive lab: {body}");
        var slug = items[0].GetProperty("slug").GetString();
        Assert.False(string.IsNullOrEmpty(slug), "Interactive lab slug should not be empty.");
        return slug!;
    }
}

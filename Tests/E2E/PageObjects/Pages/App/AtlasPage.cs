using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the Sailing Atlas landing hub at /app/atlas.
///
/// The atlas markup does not currently expose data-testid hooks, so this
/// page object derives selectors from the stable structure: pillar cards
/// are anchors whose href starts with /app/atlas/pillar/, the glossary
/// link is a single anchor pointing at /app/atlas/glossary, and the
/// constellation launcher is an anchor pointing at
/// /app/atlas/constellation. These selectors mirror the production
/// frontend in frontend/src/routes/app/atlas/+page.svelte.
/// </summary>
public class AtlasPage : BasePage
{
    public override string Path => "/app/atlas";

    public AtlasPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    /// <summary>The "fifteen pillars" section heading container.</summary>
    public ILocator PillarGridSection => Page.Locator("section[aria-label='Knowledge pillars']");

    /// <summary>All pillar cards in the grid (anchors to individual pillar pages).</summary>
    public ILocator PillarCards => Page.Locator("a[href^='/app/atlas/pillar/']");

    /// <summary>The glossary entry-point link in the quick-links row.</summary>
    public ILocator GlossaryLink => Page.Locator("a[href='/app/atlas/glossary']").First;

    /// <summary>The constellation atlas launcher anchor.</summary>
    public ILocator ConstellationLink => Page.Locator("a[href='/app/atlas/constellation']").First;

    /// <summary>Returns the count of pillar cards currently rendered.</summary>
    public Task<int> GetPillarCardCountAsync() => PillarCards.CountAsync();

    /// <summary>
    /// Clicks the first pillar card in the grid and waits for SvelteKit
    /// client-side navigation into /app/atlas/pillar/{slug}.
    /// </summary>
    public async Task OpenFirstPillarAsync()
    {
        var first = PillarCards.First;
        await first.ScrollIntoViewIfNeededAsync();
        await first.ClickAsync();
        await WaitForSvelteNavigationAsync(DefaultTimeout, "/app/atlas/pillar/");
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>Click the Glossary link and wait for navigation.</summary>
    public async Task OpenGlossaryAsync()
    {
        await GlossaryLink.ClickAsync();
        await WaitForSvelteNavigationAsync(DefaultTimeout, "/app/atlas/glossary");
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>Click the Constellation Atlas link and wait for navigation.</summary>
    public async Task OpenConstellationAsync()
    {
        // Wait for the pillar grid to render — the constellation card and
        // the pillar grid both live inside the same {#if pillars.length > 0}
        // block, so the card only exists after the atlasStore.load() promise
        // resolves. Without this the click locator would race the data load.
        await PillarCards.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = DefaultTimeout
        });

        // The constellation card is rendered far below the fold on the atlas
        // landing page. Scroll it into view explicitly so click hit-testing
        // doesn't have to fight a fixed-position header for the click target.
        await ConstellationLink.ScrollIntoViewIfNeededAsync();
        await ConstellationLink.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = DefaultTimeout
        });
        await ConstellationLink.ClickAsync();
        await WaitForSvelteNavigationAsync(DefaultTimeout, "/app/atlas/constellation");
        // Constellation page does not run the standard loading-spinner
        // pattern (it uses an await block on a dynamic import), so we
        // skip WaitForLoadingToCompleteAsync here.
    }
}

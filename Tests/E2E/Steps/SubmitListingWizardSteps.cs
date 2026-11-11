using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Step definitions for the full happy-path Submit Listing wizard scenarios
/// (T-0308). Walks the 7-step wizard end to end by seeding a complete draft
/// in localStorage (so client-side validation passes on every step), then
/// clicking Next through steps 1-6 and Submit on step 7.
///
/// All step phrasings are namespaced with the words "submit listing wizard"
/// so they do not collide with the existing infrastructure-level
/// SubmitListingSteps bindings (which use phrasings like "submit listing
/// page" / "the form").
/// </summary>
[Binding]
public class SubmitListingWizardSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public SubmitListingWizardSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private SubmitListingPage GetSubmitListingPage()
    {
        if (!_scenarioContext.TryGetValue<SubmitListingPage>("SubmitListingWizardPage", out var page))
        {
            page = new SubmitListingPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "SubmitListingWizardPage");
        }
        return page;
    }

    /// <summary>
    /// Builds a fully-populated listing draft (every required field across
    /// steps 1-6) and writes it to localStorage at the requested step so the
    /// submissionStore restores the wizard into a state where every step
    /// validates as valid.
    /// </summary>
    private static string BuildSeedScript(int step) => $@"() => {{
        const draft = {{
            title: '2020 Catalina 355 - Wizard Happy Path',
            description: 'A well-maintained 2020 Catalina 355 with full systems, recent rigging, and excellent maintenance history.',
            price: 185000,
            condition: 'Good',
            make: 'Catalina',
            model: '355',
            year: 2020,
            matchedBoatId: 1,
            createNewModel: false,
            newBoatModel: null,
            lengthOverall: 35.5,
            beam: 11.9,
            draft: 5.75,
            displacement: 13500,
            engineType: 'Diesel',
            engineMake: 'Yanmar',
            engineHorsepower: 29,
            engineHours: 450,
            engineYear: 2020,
            hullMaterial: 'Fiberglass',
            hullConfiguration: 'Monohull',
            rigType: 'Sloop',
            keelType: 'Fin',
            berths: 6,
            heads: 1,
            cabins: 2,
            fuelCapacity: 34,
            waterCapacity: 68,
            holdingTankCapacity: 25,
            city: 'San Diego',
            state: 'California',
            country: 'United States',
            marinaId: null,
            marinaName: '',
            sellerType: 'Owner',
            contactName: 'Wizard Tester',
            contactEmail: 'wizard@test.com',
            contactPhone: '(555) 123-4567',
            showContactPublicly: true,
            equipment: '',
            electronics: '',
            safety: ''
        }};
        localStorage.setItem('sailboat_listing_draft', JSON.stringify({{
            draft: draft,
            step: {step},
            savedAt: new Date().toISOString()
        }}));
    }}";

    [Given(@"the submit listing wizard API is mocked")]
    public Task GivenTheSubmitListingWizardApiIsMocked()
    {
        // All three previously mocked endpoints now hit the real backend:
        //   POST /api/submissions/listings      — UserSubmissionsController
        //   POST /api/submissions/boats/match   — model suggestion endpoint
        //   GET  /api/subscription/usage        — seeded by E2ESubscriptionSeeder
        return Task.CompletedTask;
    }

    [Given(@"I seed a complete listing wizard draft at step (\d+)")]
    public async Task GivenISeedACompleteListingWizardDraftAtStep(int step)
    {
        // Visit a same-origin page first so localStorage is writable.
        // The login flow already navigated us to /app/dashboard, but in case
        // the scenario opens cold we go to the page origin.
        if (!Page.Url.StartsWith(FrontendUrl, StringComparison.OrdinalIgnoreCase))
        {
            await Page.GotoAsync($"{FrontendUrl}/app/dashboard", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded
            });
        }

        await Page.EvaluateAsync(BuildSeedScript(step));
    }

    [Given(@"I open the submit listing wizard")]
    public async Task GivenIOpenTheSubmitListingWizard()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/submit-listing", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });

        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();
        await WaitHelper.WaitForSvelteAsync(Page);
    }

    [When(@"I advance the submit listing wizard to step (\d+)")]
    public async Task WhenIAdvanceTheSubmitListingWizardToStep(int targetStep)
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.ClickNextAsync();
        await WaitHelper.WaitForSvelteAsync(Page);

        // Poll until the step indicator reflects the target step (Svelte
        // reactivity can take a tick after the click).
        var deadline = DateTime.UtcNow.AddSeconds(10);
        string? observed = null;
        while (DateTime.UtcNow < deadline)
        {
            observed = await submitPage.GetCurrentStepNumberAsync();
            if (observed != null && observed.Contains(targetStep.ToString()))
            {
                return;
            }
            await Task.Delay(100);
        }

        Assert.Fail(
            $"Expected wizard to advance to step {targetStep}, but step indicator shows: '{observed}'");
    }

    [Then(@"the submit listing wizard step indicator shows ""(.*)""")]
    public async Task ThenTheSubmitListingWizardStepIndicatorShows(string expectedStep)
    {
        var submitPage = GetSubmitListingPage();
        var observed = await submitPage.GetCurrentStepNumberAsync();
        Assert.NotNull(observed);
        Assert.True(observed!.Contains(expectedStep),
            $"Expected step indicator to show '{expectedStep}' but got '{observed}'");
    }

    [Then(@"the submit listing wizard submit button is visible")]
    public async Task ThenTheSubmitListingWizardSubmitButtonIsVisible()
    {
        var submitPage = GetSubmitListingPage();
        Assert.True(await submitPage.IsSubmitButtonVisibleAsync(),
            "Expected the submit button to be visible on step 7 of the wizard");
    }

    [Then(@"the submit listing wizard basic info fields should be visible")]
    public async Task ThenTheSubmitListingWizardBasicInfoFieldsShouldBeVisible()
    {
        // Step 1 inputs: title (#listing-title), price (number), description (#listing-description)
        var title = Page.Locator("#listing-title");
        await title.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        Assert.True(await title.IsVisibleAsync(), "Expected listing-title input to be visible on step 1");

        var description = Page.Locator("#listing-description");
        Assert.True(await description.IsVisibleAsync(), "Expected listing-description textarea to be visible on step 1");

        var price = Page.Locator("input[type='number'][min='0'][step='100']").First;
        Assert.True(await price.IsVisibleAsync(), "Expected price input to be visible on step 1");
    }

    [When(@"I submit the submit listing wizard")]
    public async Task WhenISubmitTheSubmitListingWizard()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.ClickSubmitAsync();
        await WaitHelper.WaitForSvelteAsync(Page);
    }

    [Then(@"the submit listing wizard confirmation should appear")]
    public async Task ThenTheSubmitListingWizardConfirmationShouldAppear()
    {
        // After successful submission the page either:
        //   1. shows the SubmissionSuccess modal ("Submission Received!" /
        //      "Congratulations!" headings), and on close redirects to
        //      /app/my-submissions?success=listing, OR
        //   2. (if the modal is auto-dismissed by some flow) redirects
        //      directly to /app/my-submissions.
        // We accept either signal as confirmation.
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (Page.Url.Contains("/app/my-submissions", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var modalHeading = Page.Locator("h2", new PageLocatorOptions
            {
                HasTextString = "Submission Received"
            });
            if (await modalHeading.CountAsync() > 0 && await modalHeading.First.IsVisibleAsync())
            {
                return;
            }

            var congratsHeading = Page.Locator("h2", new PageLocatorOptions
            {
                HasTextString = "Congratulations"
            });
            if (await congratsHeading.CountAsync() > 0 && await congratsHeading.First.IsVisibleAsync())
            {
                return;
            }

            await Task.Delay(200);
        }

        Assert.Fail(
            $"Expected the submit listing wizard confirmation (success modal or redirect to /app/my-submissions) after submitting, but final URL was '{Page.Url}'");
    }
}

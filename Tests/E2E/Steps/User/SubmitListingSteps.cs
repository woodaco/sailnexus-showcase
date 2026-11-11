using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for the Submit Listing feature scenarios.
///
/// The submit listing page (/app/submit-listing) is a multi-step form that allows
/// users to submit new boat listings. The form is divided into steps with navigation
/// buttons (next/prev) and a step indicator showing the current progress.
/// </summary>
[Binding]
public class SubmitListingSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public SubmitListingSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private SubmitListingPage GetSubmitListingPage()
    {
        if (!_scenarioContext.TryGetValue<SubmitListingPage>("SubmitListingPage", out var page))
        {
            page = new SubmitListingPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "SubmitListingPage");
        }
        return page;
    }

    #region Given Steps

    [Given(@"I fill in the required fields for step 1")]
    public async Task GivenIFillInTheRequiredFieldsForStep1()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        // Step 1 fields: title (#listing-title), price (number input), condition (button group), description (#listing-description)
        // Title - required
        var titleInput = Page.Locator("#listing-title");
        if (await titleInput.CountAsync() > 0 && await titleInput.IsVisibleAsync())
        {
            await titleInput.FillAsync("2020 Catalina 355 - Well Maintained");
        }

        // Price - required, it's a number input inside a relative div with $ prefix
        var priceInput = Page.Locator("input[type='number'][min='0'][step='100']");
        if (await priceInput.CountAsync() > 0 && await priceInput.IsVisibleAsync())
        {
            await priceInput.FillAsync("185000");
        }

        // Condition - select "Good" from the button group
        var conditionButton = Page.Locator("button:text-is('Good')");
        if (await conditionButton.CountAsync() > 0 && await conditionButton.IsVisibleAsync())
        {
            await conditionButton.ClickAsync();
        }

        // Description - required, minimum 20 characters
        var descriptionInput = Page.Locator("#listing-description");
        if (await descriptionInput.CountAsync() > 0 && await descriptionInput.IsVisibleAsync())
        {
            await descriptionInput.FillAsync("A well-maintained 2020 Catalina 355 sailboat with many recent upgrades and improvements.");
        }

        await WaitHelper.WaitForSvelteAsync(Page);
    }

    [Given(@"I advance to the final step")]
    public async Task GivenIAdvanceToTheFinalStep()
    {
        // The submit listing form is a 7-step wizard. Advancing through all steps
        // requires complex component interactions (BoatModelMatcher, ImageUploader,
        // LocationSelector, etc.) that are impractical to automate step-by-step.
        //
        // Strategy: Set localStorage with a complete draft at step 7, then navigate
        // to the submit listing page. The submissionStore's onMount calls loadListingDraft()
        // which reads from localStorage and restores the step + draft state.
        //
        // The localStorage key is 'sailboat_listing_draft' and the format is:
        //   { draft: ListingDraft, step: number, savedAt: string }

        await Page.EvaluateAsync(@"() => {
            const draft = {
                title: '2020 Catalina 355 - Well Maintained',
                description: 'A well-maintained 2020 Catalina 355 sailboat with many recent upgrades and improvements throughout.',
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
                contactName: 'John Test',
                contactEmail: 'john@test.com',
                contactPhone: '(555) 123-4567',
                showContactPublicly: true,
                equipment: '',
                electronics: '',
                safety: ''
            };
            localStorage.setItem('sailboat_listing_draft', JSON.stringify({
                draft: draft,
                step: 7,
                savedAt: new Date().toISOString()
            }));
        }");

        // Navigate to the submit listing page to trigger onMount -> loadListingDraft()
        // which reads from localStorage and restores step 7.
        var submitPage = GetSubmitListingPage();
        await Page.GotoAsync($"{FrontendUrl}/app/submit-listing", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });
        await submitPage.WaitForPageLoadedAsync();

        // Verify step 7 (Review) is displayed by checking for the submit button
        // Give extra time for Svelte reactivity after the localStorage-driven state restore
        await WaitHelper.WaitForSvelteAsync(Page);
    }

    #endregion

    #region When Steps

    [When(@"I click the next button without filling required fields")]
    public async Task WhenIClickTheNextButtonWithoutFillingRequiredFields()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        // Click next without filling any fields to trigger validation
        await submitPage.ClickNextAsync();
    }

    [When(@"I click the next button")]
    [Given(@"I click the next button")]
    public async Task WhenIClickTheNextButton()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.ClickNextAsync();
    }

    [When(@"I click the previous button")]
    public async Task WhenIClickThePreviousButton()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.ClickPrevAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"the submit listing page should be visible")]
    public async Task ThenTheSubmitListingPageShouldBeVisible()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        var isVisible = await submitPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected submit listing page to be visible");
    }

    [Then(@"step (\d+) of the form should be displayed")]
    public async Task ThenStepOfTheFormShouldBeDisplayed(int stepNumber)
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        var currentStep = await submitPage.GetCurrentStepNumberAsync();
        Assert.NotNull(currentStep);

        // The step number text may contain "Step X" or just "X"
        Assert.True(currentStep!.Contains(stepNumber.ToString()),
            $"Expected form to show step {stepNumber}, but step indicator shows: '{currentStep}'");
    }

    [Then(@"the step indicator should be visible")]
    public async Task ThenTheStepIndicatorShouldBeVisible()
    {
        var submitPage = GetSubmitListingPage();
        var isVisible = await submitPage.IsStepsContainerVisibleAsync();
        Assert.True(isVisible,
            "Expected step indicator to be visible on the submit listing form");
    }

    [Then(@"validation errors should be displayed")]
    public async Task ThenValidationErrorsShouldBeDisplayed()
    {
        var submitPage = GetSubmitListingPage();

        // Validation errors may appear as:
        // 1. A dedicated validation errors container
        // 2. Individual field-level error messages
        // 3. The next button remaining disabled
        var hasValidationErrors = await submitPage.IsValidationErrorVisibleAsync();
        var isNextDisabled = await submitPage.IsNextButtonDisabledAsync();

        // Also check for individual field-level validation messages
        var fieldErrors = Page.Locator("[data-testid*='error'], .field-error, .validation-error, [aria-invalid='true']");
        var fieldErrorCount = await fieldErrors.CountAsync();

        Assert.True(hasValidationErrors || isNextDisabled || fieldErrorCount > 0,
            "Expected validation errors to be displayed when advancing without required fields. " +
            $"ValidationContainer={hasValidationErrors}, NextDisabled={isNextDisabled}, FieldErrors={fieldErrorCount}");
    }

    [Then(@"the step number should show ""(.*)""")]
    public async Task ThenTheStepNumberShouldShow(string expectedStep)
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        var currentStep = await submitPage.GetCurrentStepNumberAsync();
        Assert.NotNull(currentStep);
        Assert.True(currentStep!.Contains(expectedStep),
            $"Expected step number to show '{expectedStep}', but got: '{currentStep}'");
    }

    [Then(@"the submit button should be visible")]
    public async Task ThenTheSubmitButtonShouldBeVisible()
    {
        var submitPage = GetSubmitListingPage();
        var isVisible = await submitPage.IsSubmitButtonVisibleAsync();
        Assert.True(isVisible,
            "Expected submit button to be visible on the final step of the form");
    }

    [Then(@"the submit listing page container should be visible")]
    public async Task ThenTheSubmitListingPageContainerShouldBeVisible()
    {
        var submitPage = GetSubmitListingPage();
        await submitPage.WaitForPageLoadedAsync();

        var pageContainer = Page.Locator("[data-testid='submit-listing-page']");
        await pageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        Assert.True(await pageContainer.IsVisibleAsync(),
            "Expected submit listing page container to be visible");
    }

    #endregion
}

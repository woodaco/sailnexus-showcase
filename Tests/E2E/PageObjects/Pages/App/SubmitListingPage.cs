using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the submit listing page (/app/submit-listing).
/// Multi-step form for submitting new boat listings.
/// </summary>
public class SubmitListingPage : BasePage
{
    public override string Path => "/app/submit-listing";

    public SubmitListingPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='submit-listing-page']");

    // Step indicators
    private ILocator StepsContainer => Page.Locator("[data-testid='submit-listing-steps']");
    private ILocator StepNumber => Page.Locator("[data-testid='submit-listing-step-number']");
    private ILocator StepTitle => Page.Locator("[data-testid='submit-listing-step-title']");

    // Navigation buttons
    private ILocator NextButton => Page.Locator("[data-testid='submit-listing-next']");
    private ILocator PrevButton => Page.Locator("[data-testid='submit-listing-prev']");
    private ILocator SubmitButton => Page.Locator("[data-testid='submit-listing-submit']");

    // Validation
    private ILocator ValidationErrors => Page.Locator("[data-testid='submit-listing-validation-errors']");

    public async Task WaitForPageLoadedAsync()
    {
        await PageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    public async Task<string?> GetCurrentStepNumberAsync()
    {
        return await GetTextContentAsync(StepNumber);
    }

    public async Task<string?> GetCurrentStepTitleAsync()
    {
        return await GetTextContentAsync(StepTitle);
    }

    public async Task ClickNextAsync()
    {
        await NextButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickPrevAsync()
    {
        await PrevButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickSubmitAsync()
    {
        await SubmitButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsValidationErrorVisibleAsync()
    {
        return await IsVisibleAsync(ValidationErrors, timeout: 3000);
    }

    public async Task<bool> IsNextButtonDisabledAsync()
    {
        var isDisabled = await NextButton.GetAttributeAsync("disabled");
        return isDisabled != null;
    }

    public async Task<bool> IsPrevButtonVisibleAsync()
    {
        return await IsVisibleAsync(PrevButton, timeout: 3000);
    }

    public async Task<bool> IsSubmitButtonVisibleAsync()
    {
        return await IsVisibleAsync(SubmitButton, timeout: 3000);
    }

    public async Task<bool> IsStepsContainerVisibleAsync()
    {
        return await IsVisibleAsync(StepsContainer, timeout: 10000);
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }
}

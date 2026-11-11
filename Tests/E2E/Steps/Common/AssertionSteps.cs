using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Components;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Common;

/// <summary>
/// Common assertion step definitions used across multiple features
/// </summary>
[Binding]
public class AssertionSteps
{
    private readonly ScenarioContext _scenarioContext;

    public AssertionSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see ""(.*)""")]
    public async Task ThenIShouldSee(string text)
    {
        var element = Page.GetByText(text).First;
        await element.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    [Then(@"I should not see ""(.*)""")]
    public async Task ThenIShouldNotSee(string text)
    {
        var element = Page.GetByText(text);
        await element.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = 5000
        });
    }

    [Then(@"the element ""(.*)"" should be visible")]
    public async Task ThenTheElementShouldBeVisible(string selector)
    {
        var element = Page.Locator(selector);
        await element.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    [Then(@"the element ""(.*)"" should not be visible")]
    public async Task ThenTheElementShouldNotBeVisible(string selector)
    {
        var element = Page.Locator(selector);
        await element.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = 5000
        });
    }

    [Then(@"the element ""(.*)"" should contain ""(.*)""")]
    public async Task ThenTheElementShouldContain(string selector, string expectedText)
    {
        var element = Page.Locator(selector);
        await Assertions.Expect(element).ToContainTextAsync(expectedText,
            new LocatorAssertionsToContainTextOptions { Timeout = 15000 });
    }

    [Then(@"I should see a success message")]
    [Then(@"I should see a success notification")]
    public async Task ThenIShouldSeeASuccessMessage()
    {
        var toast = new NotificationToastComponent(Page);
        await toast.WaitForSuccessToastAsync();
    }

    [Then(@"I should see a success message ""(.*)""")]
    [Then(@"I should see a success notification ""(.*)""")]
    public async Task ThenIShouldSeeASuccessMessage(string message)
    {
        var toast = new NotificationToastComponent(Page);
        await toast.WaitForToastWithTextAsync(message);
        Assert.True(await toast.IsSuccessToastVisibleAsync());
    }

    [Then(@"I should see an error message")]
    public async Task ThenIShouldSeeAnErrorMessage()
    {
        var toast = new NotificationToastComponent(Page);
        await toast.WaitForErrorToastAsync();
    }

    [Then(@"I should see an error message ""(.*)""")]
    public async Task ThenIShouldSeeAnErrorMessage(string message)
    {
        var toast = new NotificationToastComponent(Page);
        await toast.WaitForToastWithTextAsync(message);
        Assert.True(await toast.IsErrorToastVisibleAsync());
    }

    [Then(@"I should see a loading indicator")]
    public async Task ThenIShouldSeeALoadingIndicator()
    {
        var loadingSelector = "[data-testid='loading'], .loading, [aria-busy='true'], .spinner";
        var loading = Page.Locator(loadingSelector);
        await loading.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
    }

    [Then(@"the loading indicator should disappear")]
    public async Task ThenTheLoadingIndicatorShouldDisappear()
    {
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Then(@"I should see (\d+) items")]
    public async Task ThenIShouldSeeItems(int expectedCount)
    {
        var items = Page.Locator("[data-testid='item'], [data-testid='boat-card'], article");
        await Assertions.Expect(items).ToHaveCountAsync(expectedCount,
            new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Then(@"I should see at least (\d+) items")]
    public async Task ThenIShouldSeeAtLeastItems(int minCount)
    {
        var items = Page.Locator("[data-testid='item'], [data-testid='boat-card'], article");
        await Assertions.Expect(items.Nth(minCount - 1)).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the page title should be ""(.*)""")]
    public async Task ThenThePageTitleShouldBe(string expectedTitle)
    {
        await Assertions.Expect(Page).ToHaveTitleAsync(
            new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(expectedTitle)),
            new PageAssertionsToHaveTitleOptions { Timeout = 5000 });
    }

    [Then(@"the button ""(.*)"" should be disabled")]
    public async Task ThenTheButtonShouldBeDisabled(string buttonText)
    {
        var button = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = buttonText });
        await Assertions.Expect(button).ToBeDisabledAsync(
            new LocatorAssertionsToBeDisabledOptions { Timeout = 15000 });
    }

    [Then(@"the button ""(.*)"" should be enabled")]
    public async Task ThenTheButtonShouldBeEnabled(string buttonText)
    {
        var button = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = buttonText });
        await Assertions.Expect(button).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 15000 });
    }

    [Then(@"I should see a modal")]
    public async Task ThenIShouldSeeAModal()
    {
        await WaitHelper.WaitForModalAsync(Page);
    }

    [Then(@"the modal should close")]
    public async Task ThenTheModalShouldClose()
    {
        await WaitHelper.WaitForModalToCloseAsync(Page);
    }

    [When(@"I click ""(.*)""")]
    public async Task WhenIClick(string text)
    {
        var element = Page.GetByText(text, new PageGetByTextOptions { Exact = false });
        // Wait for the element to be visible before clicking to avoid
        // clicking on elements that haven't rendered yet.
        await element.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await element.First.ClickAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click the ""(.*)"" button")]
    public async Task WhenIClickTheButton(string buttonText)
    {
        var button = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = buttonText });
        // Wait for the button to be visible and stable before clicking
        await button.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await button.ClickAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click the ""(.*)"" link")]
    public async Task WhenIClickTheLink(string linkText)
    {
        var link = Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = linkText });
        // Wait for the link to be visible before clicking
        await link.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await link.ClickAsync();
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I wait for (\d+) seconds")]
    public async Task WhenIWaitForSeconds(int seconds)
    {
        await Page.WaitForTimeoutAsync(seconds * 1000);
    }
}

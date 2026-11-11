using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Subscription;

/// <summary>
/// Page object for the billing management page (/app/billing).
/// Opens the Stripe billing portal for payment methods; manages plan changes, cancellation, and billing history.
/// </summary>
public class BillingPage : BasePage
{
    public override string Path => "/app/billing";

    public BillingPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container - billing page uses data-testid="subscription-management-page"
    private ILocator PageContainer => Page.Locator("[data-testid='subscription-management-page']");

    // Current plan section - CurrentPlanCard.svelte uses data-testid="current-subscription"
    private ILocator CurrentPlanCard => Page.Locator("[data-testid='current-subscription']");
    // Plan name and price inside CurrentPlanCard use "current-plan-name" and "current-plan-price"
    private ILocator PlanName => Page.Locator("[data-testid='current-plan-name']");
    private ILocator PlanPrice => Page.Locator("[data-testid='current-plan-price']");

    // Payment method section - billing page uses data-testid="payment-method"
    private ILocator PaymentMethodCard => Page.Locator("[data-testid='payment-method']");
    // S09: card management is Stripe's hosted portal, opened by data-testid="manage-billing-portal"
    private ILocator ManageBillingPortalButton => Page.Locator("[data-testid='manage-billing-portal']");

    // Cancel subscription - button uses data-testid="cancel-subscription"
    private ILocator CancelButton => Page.Locator("[data-testid='cancel-subscription']");
    // Dialog uses data-testid="cancellation-dialog"
    private ILocator CancelDialog => Page.Locator("[data-testid='cancellation-dialog']");
    private ILocator RetentionOffer => Page.Locator("[data-testid='retention-offer']");
    // Accept offer button uses data-testid="accept-offer"
    private ILocator AcceptOfferButton => Page.Locator("[data-testid='accept-offer']");
    // Keep subscription button uses data-testid="keep-subscription"
    private ILocator KeepSubButton => Page.Locator("[data-testid='keep-subscription']");
    // Confirm cancel button uses data-testid="confirm-cancel"
    private ILocator ConfirmCancelButton => Page.Locator("[data-testid='confirm-cancel']");

    // Change plan
    private ILocator ChangePlanButton => Page.Locator("[data-testid='change-plan-button']");
    private ILocator ChangePlanDialog => Page.Locator("[data-testid='change-plan-dialog']");
    // Confirm downgrade button uses data-testid="confirm-downgrade"
    private ILocator ConfirmDowngradeButton => Page.Locator("[data-testid='confirm-downgrade']");

    // Billing history - InvoiceTable.svelte uses data-testid="billing-history" and "invoice-row"
    private ILocator BillingHistory => Page.Locator("[data-testid='billing-history']");
    private ILocator BillingHistoryRows => Page.Locator("[data-testid='invoice-row']");

    // Reactivate
    private ILocator ReactivateButton => Page.Locator("[data-testid='reactivate-button']");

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

    public async Task ClickCancelSubscriptionAsync()
    {
        await CancelButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsCancelDialogVisibleAsync()
    {
        return await IsVisibleAsync(CancelDialog, timeout: 5000);
    }

    public async Task<bool> IsRetentionOfferVisibleAsync()
    {
        return await IsVisibleAsync(RetentionOffer, timeout: 5000);
    }

    public async Task ClickAcceptOfferAsync()
    {
        await AcceptOfferButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickKeepSubscriptionAsync()
    {
        await KeepSubButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickConfirmCancelAsync()
    {
        await ConfirmCancelButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickManageBillingPortalAsync()
    {
        await ManageBillingPortalButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickChangePlanAsync()
    {
        await ChangePlanButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the change plan dialog to be visible in the DOM (portaled by bits-ui).
        // The dialog may take a moment to render after the button click triggers state change.
        await ChangePlanDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    public async Task<bool> IsChangePlanDialogVisibleAsync()
    {
        return await IsVisibleAsync(ChangePlanDialog, timeout: 5000);
    }

    public async Task SelectPlanAsync(string planName)
    {
        // Ensure the change plan dialog is visible before trying to select a plan option.
        // The plan options are inside the portaled dialog content from bits-ui.
        await ChangePlanDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for the plan selection radiogroup to be rendered inside the dialog.
        // bits-ui Dialog renders content in a portal, and there can be a brief delay
        // between the dialog container appearing and the inner content rendering.
        var planSelection = Page.Locator("[data-testid='plan-selection']");
        await planSelection.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var planOption = Page.Locator($"[data-testid='plan-option-{planName.ToLowerInvariant()}']");
        // Explicitly wait for the plan option to be visible before clicking.
        // This handles the case where the dialog is visible but the plan options
        // haven't rendered yet inside the portaled content.
        await planOption.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await planOption.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickConfirmDowngradeAsync()
    {
        await ConfirmDowngradeButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<int> GetBillingHistoryCountAsync()
    {
        // Wait for at least one invoice row to render. The billing page issues
        // an async fetchBillingHistory() in onMount; without an explicit wait,
        // CountAsync() runs before the store hydrates and returns 0 — even
        // though the section container is already visible (it shows a skeleton
        // / empty state while loading). Poll until the first row attaches or
        // we hit the timeout, then return the final count.
        try
        {
            await BillingHistoryRows.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Fall through and let the caller see the 0 count + assert on it.
        }
        return await BillingHistoryRows.CountAsync();
    }

    public async Task<bool> IsBillingHistoryVisibleAsync()
    {
        return await IsVisibleAsync(BillingHistory, timeout: 5000);
    }

    public async Task ClickReactivateAsync()
    {
        await ReactivateButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsReactivateVisibleAsync()
    {
        // Use a longer timeout because the reactivate button depends on the subscription
        // store being hydrated with cancelAtPeriodEnd=true. The app layout's initialize()
        // may race with the billing page's onMount, and the $effect guard needs time to
        // restore the correct subscription state from the hydrated snapshot.
        return await IsVisibleAsync(ReactivateButton, timeout: 15000);
    }

    public async Task<bool> IsCurrentPlanVisibleAsync()
    {
        return await IsVisibleAsync(CurrentPlanCard, timeout: 10000);
    }

    public async Task<string?> GetPlanNameAsync()
    {
        return await GetTextContentAsync(PlanName);
    }
}

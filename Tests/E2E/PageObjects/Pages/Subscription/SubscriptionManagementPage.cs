using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Subscription;

/// <summary>
/// Page object for the subscription management page.
/// Handles viewing current plan, upgrading/downgrading, cancellation, and billing history.
/// </summary>
public class SubscriptionManagementPage : BasePage
{
    public override string Path => "/app/billing";

    public SubscriptionManagementPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    #region Page Element Locators

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='subscription-management-page']");

    // Current subscription section
    // CurrentPlanCard.svelte renders inside a Card.Root that contains "Current Plan" in Card.Title
    private ILocator CurrentSubscriptionSection => Page.Locator("[data-testid='current-subscription'], .current-subscription, section:has-text('Current Plan'), div:has(h3:has-text('Current Plan'))");
    private ILocator CurrentPlanName => CurrentSubscriptionSection.Locator("[data-testid='current-plan-name'], .plan-name, h2, h3");
    private ILocator CurrentPlanPrice => CurrentSubscriptionSection.Locator("[data-testid='current-plan-price'], .plan-price, .price");
    // Status badge is rendered by shadcn Badge component (data-slot="badge")
    private ILocator SubscriptionStatus => CurrentSubscriptionSection.Locator("[data-testid='subscription-status'], .subscription-status, .status-badge, [data-slot='badge']");
    private ILocator NextBillingDate => CurrentSubscriptionSection.Locator("[data-testid='next-billing-date'], .next-billing, :has-text('Next billing'), :has-text('Renews on'), :has-text('Ends on')");
    private ILocator BillingPeriod => CurrentSubscriptionSection.Locator("[data-testid='billing-period'], .billing-period");

    // Plan features on current plan
    private ILocator CurrentPlanFeatures => CurrentSubscriptionSection.Locator("[data-testid='plan-features'] li, .plan-features li, .feature-list li");

    // Action buttons
    private ILocator ChangePlanButton => Page.Locator("[data-testid='change-plan-button'], button:has-text('Change Plan'), button:has-text('Upgrade Plan')");
    private ILocator CancelSubscriptionButton => Page.Locator("[data-testid='cancel-subscription'], button:has-text('Cancel Subscription')");
    private ILocator ReactivateButton => Page.Locator("[data-testid='reactivate-button'], button:has-text('Reactivate Subscription'), button:has-text('Reactivate')");
    private ILocator UpdatePaymentMethodButton => Page.Locator("[data-testid='update-payment'], button:has-text('Update Payment'), button:has-text('Manage Payment Methods'), button:has-text('Change Payment')");
    private ILocator ViewBillingHistoryButton => Page.Locator("[data-testid='billing-history'], [data-testid='view-billing-history'], button:has-text('Billing History'), a:has-text('Billing History')");

    // Plan selection (when changing plan)
    private ILocator PlanSelectionSection => Page.Locator("[data-testid='plan-selection']").First;
    private ILocator GetPlanOption(string planName) => PlanSelectionSection.Locator($"[data-plan='{planName.ToLower()}']");

    // Cancellation dialog/modal
    // The billing page uses Dialog.Root with "Cancel Subscription" title
    // Dialog contains "Keep My Subscription" and "Cancel Subscription" (destructive variant) buttons
    private ILocator CancellationDialog => Page.Locator("[data-testid='cancellation-dialog'], [role='dialog']:has-text('Cancel Subscription')").First;
    private ILocator CancellationReason => CancellationDialog.Locator("select, [role='listbox'], textarea, textarea[name='reason']");
    private ILocator ConfirmCancellationButton => CancellationDialog.Locator("[data-testid='confirm-cancel'], button[data-testid='confirm-cancel']");
    private ILocator KeepSubscriptionButton => CancellationDialog.Locator("[data-testid='keep-subscription'], button:has-text('Keep My Subscription')");
    private ILocator CancellationFeatureLoss => CancellationDialog.Locator("[role='alert']");
    private ILocator RetentionOffer => CancellationDialog.Locator("[data-testid='retention-offer']");
    private ILocator AcceptRetentionOfferButton => CancellationDialog.Locator("[data-testid='accept-offer']");

    // Downgrade confirmation
    private ILocator DowngradeDialog => Page.Locator("[data-testid='downgrade-dialog'], [role='dialog']:has-text('Downgrade'), .modal:has-text('change')");
    private ILocator DowngradeWarning => DowngradeDialog.Locator("[data-testid='downgrade-warning'], .warning, .alert");
    private ILocator DowngradeLostFeatures => DowngradeDialog.Locator("[data-testid='lost-features'], .lost-features, ul");
    private ILocator DowngradeEffectiveDate => DowngradeDialog.Locator("[data-testid='effective-date'], .effective-date, :has-text('effective')");
    private ILocator ConfirmDowngradeButton => DowngradeDialog.Locator("[data-testid='confirm-downgrade'], button:has-text('Confirm'), button:has-text('Yes')");

    // Payment method section
    private ILocator PaymentMethodSection => Page.Locator("[data-testid='payment-method']");
    private ILocator CurrentCardLast4 => PaymentMethodSection.Locator("[data-testid='card-last4']");
    private ILocator CardExpiry => PaymentMethodSection.Locator("[data-testid='card-expiry'], .card-expiry");
    private ILocator CardBrand => PaymentMethodSection.Locator("[data-testid='card-brand'], .card-brand, img[alt*='card']");

    // Update payment method form/modal
    private ILocator UpdatePaymentModal => Page.Locator("[data-testid='update-payment-modal'], [role='dialog']:has-text('Payment'), .modal:has-text('Payment')");
    private ILocator NewCardNumberInput => UpdatePaymentModal.Locator("input[name='cardNumber'], [data-testid='new-card-number']");
    private ILocator NewExpirationInput => UpdatePaymentModal.Locator("input[name='expiration'], [data-testid='new-expiration']");
    private ILocator NewCvvInput => UpdatePaymentModal.Locator("input[name='cvv'], [data-testid='new-cvv']");
    private ILocator SavePaymentMethodButton => UpdatePaymentModal.Locator("[data-testid='save-payment'], button:has-text('Save'), button[type='submit']");

    // Billing history section
    private ILocator BillingHistorySection => Page.Locator("[data-testid='billing-history']");
    private ILocator InvoiceList => BillingHistorySection.Locator("table tbody");
    private ILocator InvoiceRows => BillingHistorySection.Locator("[data-testid='invoice-row'], table tbody tr");
    private ILocator GetInvoiceDownloadButton(int index) => InvoiceRows.Nth(index).Locator("[data-testid='invoice-download'], button[title='Download PDF'], button:has-text('Download'), a:has-text('Download')");

    // Success/Error messages
    private ILocator SuccessMessage => Page.Locator("[data-testid='success-message'], .success-message, [role='alert'][class*='success']");
    private ILocator ErrorMessage => Page.Locator("[data-testid='error-message'], .error-message, [role='alert'][class*='error']");

    #endregion

    #region Navigation and Page State

    /// <summary>
    /// Checks if the subscription management page is displayed
    /// </summary>
    public async Task<bool> IsSubscriptionManagementPageDisplayedAsync()
    {
        return await IsVisibleAsync(PageContainer);
    }

    /// <summary>
    /// Overrides base navigation to wait for async subscription data hydration.
    /// The billing page's onMount fetches data from API (falls back to localStorage)
    /// and populates subscriptionStore, which triggers reactive UI rendering.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await base.NavigateAsync();

        // Wait for the subscription data to hydrate from API/localStorage
        // The billing page's onMount is async and populates the store after API calls settle
        try
        {
            await PageContainer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Page container might not appear if not authenticated
        }

        // Wait for the current subscription card to render with data
        try
        {
            await CurrentSubscriptionSection.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Subscription section may not appear if no subscription data
        }

        // Extra wait for all Svelte reactive updates to complete after hydration
        await WaitForSvelteAsync();
        await Task.Delay(500);
    }

    /// <summary>
    /// Checks if the current subscription section is visible
    /// </summary>
    public async Task<bool> IsCurrentSubscriptionSectionVisibleAsync()
    {
        return await IsVisibleAsync(CurrentSubscriptionSection);
    }

    #endregion

    #region Current Subscription

    /// <summary>
    /// Gets the current plan name
    /// </summary>
    public async Task<string?> GetCurrentPlanNameAsync()
    {
        if (await CurrentPlanName.CountAsync() > 0)
        {
            return await CurrentPlanName.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the current plan price
    /// </summary>
    public async Task<string?> GetCurrentPlanPriceAsync()
    {
        if (await CurrentPlanPrice.CountAsync() > 0)
        {
            return await CurrentPlanPrice.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the subscription status (e.g., "Active", "Cancelling", "Expired")
    /// </summary>
    public async Task<string?> GetSubscriptionStatusAsync()
    {
        if (await SubscriptionStatus.CountAsync() > 0)
        {
            return await SubscriptionStatus.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the next billing date
    /// </summary>
    public async Task<string?> GetNextBillingDateAsync()
    {
        if (await NextBillingDate.CountAsync() > 0)
        {
            return await NextBillingDate.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the list of features for the current plan
    /// </summary>
    public async Task<List<string>> GetCurrentPlanFeaturesAsync()
    {
        var features = new List<string>();
        var count = await CurrentPlanFeatures.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await CurrentPlanFeatures.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                features.Add(text.Trim());
            }
        }

        return features;
    }

    #endregion

    #region Change Plan

    /// <summary>
    /// Clicks the "Change Plan" button and waits for the plan selection dialog to appear.
    /// </summary>
    public async Task ClickChangePlanAsync()
    {
        await WaitForSvelteAsync();
        await ChangePlanButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await ChangePlanButton.ClickAsync();
        await WaitForSvelteAsync();
        await PlanSelectionSection.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
    }

    /// <summary>
    /// Checks if the plan selection section is visible
    /// </summary>
    public async Task<bool> IsPlanSelectionVisibleAsync()
    {
        return await IsVisibleAsync(PlanSelectionSection, 10000);
    }

    /// <summary>
    /// Selects a plan from the available options. Waits for the plan option to be visible.
    /// </summary>
    public async Task SelectPlanAsync(string planName)
    {
        var planOption = GetPlanOption(planName);
        await planOption.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await planOption.ClickAsync();
        await WaitForSvelteAsync();
    }

    #endregion

    #region Downgrade

    /// <summary>
    /// Checks if the downgrade confirmation dialog is visible
    /// </summary>
    public async Task<bool> IsDowngradeDialogVisibleAsync()
    {
        return await IsVisibleAsync(DowngradeDialog, 10000);
    }

    /// <summary>
    /// Gets the list of features that will be lost on downgrade.
    /// Waits for the downgrade dialog to be visible first.
    /// </summary>
    public async Task<List<string>> GetDowngradeLostFeaturesAsync()
    {
        await DowngradeDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var features = new List<string>();
        var items = DowngradeLostFeatures.Locator("li");
        var count = await items.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await items.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                features.Add(text.Trim());
            }
        }

        return features;
    }

    /// <summary>
    /// Gets the effective date for the downgrade.
    /// Waits for the downgrade dialog to be visible first.
    /// </summary>
    public async Task<string?> GetDowngradeEffectiveDateAsync()
    {
        await DowngradeDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        if (await DowngradeEffectiveDate.CountAsync() > 0)
        {
            return await DowngradeEffectiveDate.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Confirms the downgrade. Waits for the confirm button to be visible.
    /// </summary>
    public async Task ConfirmDowngradeAsync()
    {
        await DowngradeDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ConfirmDowngradeButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ConfirmDowngradeButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Checks if the downgrade warning is visible
    /// </summary>
    public async Task<bool> IsDowngradeWarningVisibleAsync()
    {
        return await IsVisibleAsync(DowngradeWarning, 10000);
    }

    #endregion

    #region Cancellation

    /// <summary>
    /// Clicks the "Cancel Subscription" button and waits for the dialog to appear.
    /// </summary>
    public async Task ClickCancelSubscriptionAsync()
    {
        // Ensure the page has fully loaded and subscription data is hydrated
        await WaitForSvelteAsync();

        await CancelSubscriptionButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await CancelSubscriptionButton.ClickAsync();
        await WaitForSvelteAsync();
        await CancellationDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Checks if the cancellation dialog is visible
    /// </summary>
    public async Task<bool> IsCancellationDialogVisibleAsync()
    {
        return await IsVisibleAsync(CancellationDialog, 10000);
    }

    /// <summary>
    /// Checks if the feature loss warning is displayed
    /// </summary>
    public async Task<bool> IsFeatureLossWarningVisibleAsync()
    {
        return await IsVisibleAsync(CancellationFeatureLoss);
    }

    /// <summary>
    /// Gets the text describing what features will be lost
    /// </summary>
    public async Task<string?> GetFeatureLossTextAsync()
    {
        if (await CancellationFeatureLoss.CountAsync() > 0)
        {
            return await CancellationFeatureLoss.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if a retention offer is displayed
    /// </summary>
    public async Task<bool> IsRetentionOfferVisibleAsync()
    {
        return await IsVisibleAsync(RetentionOffer);
    }

    /// <summary>
    /// Gets the retention offer text
    /// </summary>
    public async Task<string?> GetRetentionOfferTextAsync()
    {
        if (await RetentionOffer.CountAsync() > 0)
        {
            return await RetentionOffer.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Accepts the retention offer
    /// </summary>
    public async Task AcceptRetentionOfferAsync()
    {
        await AcceptRetentionOfferButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Confirms the cancellation. Waits for the confirm button to be visible.
    /// </summary>
    public async Task ConfirmCancellationAsync()
    {
        // Ensure the dialog is visible first
        await CancellationDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ConfirmCancellationButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ConfirmCancellationButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Clicks to keep the subscription (dismiss cancellation dialog)
    /// </summary>
    public async Task ClickKeepSubscriptionAsync()
    {
        await KeepSubscriptionButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await KeepSubscriptionButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    #endregion

    #region Reactivation

    /// <summary>
    /// Checks if the reactivate button is visible
    /// </summary>
    public async Task<bool> IsReactivateButtonVisibleAsync()
    {
        return await IsVisibleAsync(ReactivateButton, 10000);
    }

    /// <summary>
    /// Clicks the reactivate subscription button. Waits for it to be visible.
    /// </summary>
    public async Task ClickReactivateAsync()
    {
        await WaitForSvelteAsync();
        await ReactivateButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await ReactivateButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    #endregion

    #region Payment Method

    /// <summary>
    /// Checks if the payment method section is visible
    /// </summary>
    public async Task<bool> IsPaymentMethodSectionVisibleAsync()
    {
        return await IsVisibleAsync(PaymentMethodSection);
    }

    /// <summary>
    /// Gets the last 4 digits of the saved card
    /// </summary>
    public async Task<string?> GetCardLast4Async()
    {
        if (await CurrentCardLast4.CountAsync() > 0)
        {
            var text = await CurrentCardLast4.First.TextContentAsync();
            // Extract just the digits from "ending in 4242" or similar
            return text?.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        }
        return null;
    }

    /// <summary>
    /// Clicks the "Update Payment Method" button and waits for the modal to appear.
    /// Scrolls the button into view first since it may be in the sidebar below the fold.
    /// </summary>
    public async Task ClickUpdatePaymentMethodAsync()
    {
        await WaitForSvelteAsync();
        await UpdatePaymentMethodButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await UpdatePaymentMethodButton.ScrollIntoViewIfNeededAsync();
        await UpdatePaymentMethodButton.ClickAsync();
        await WaitForSvelteAsync();
        // Small delay for dialog animation to begin rendering
        await Task.Delay(300);
        await UpdatePaymentModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
    }

    /// <summary>
    /// Checks if the update payment modal is visible
    /// </summary>
    public async Task<bool> IsUpdatePaymentModalVisibleAsync()
    {
        return await IsVisibleAsync(UpdatePaymentModal, 10000);
    }

    /// <summary>
    /// Updates the payment method with new card details.
    /// Waits for the modal and inputs to be visible.
    /// </summary>
    public async Task UpdatePaymentMethodAsync(string cardNumber, string expiration, string cvv)
    {
        await UpdatePaymentModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await NewCardNumberInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await NewCardNumberInput.FillAsync(cardNumber);
        await NewExpirationInput.FillAsync(expiration);
        await NewCvvInput.FillAsync(cvv);
        await SavePaymentMethodButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    #endregion

    #region Billing History

    /// <summary>
    /// Clicks the "View Billing History" button or scrolls to the billing history section.
    /// On the billing page, InvoiceTable is always rendered inline so we primarily scroll to it
    /// and wait for invoice rows to appear.
    /// </summary>
    public async Task ClickViewBillingHistoryAsync()
    {
        // Ensure the billing history section is visible and scrolled into view
        try
        {
            await BillingHistorySection.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
            await BillingHistorySection.ScrollIntoViewIfNeededAsync();
        }
        catch (TimeoutException)
        {
            // Billing history section may not be rendered yet - try clicking a dedicated button
            var dedicatedButton = Page.Locator("[data-testid='view-billing-history'], button:has-text('Billing History'), a:has-text('Billing History')");
            if (await dedicatedButton.CountAsync() > 0)
            {
                await dedicatedButton.First.ClickAsync();
            }
        }

        // Wait for Svelte reactive updates and invoice data to render
        await WaitForSvelteAsync();

        // Wait briefly for invoice rows to appear (data may be hydrating from localStorage)
        try
        {
            await InvoiceRows.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Invoice rows may not appear if no billing history exists
        }
    }

    /// <summary>
    /// Checks if the billing history section is visible
    /// </summary>
    public async Task<bool> IsBillingHistorySectionVisibleAsync()
    {
        return await IsVisibleAsync(BillingHistorySection);
    }

    /// <summary>
    /// Gets the number of invoices in the billing history
    /// </summary>
    public async Task<int> GetInvoiceCountAsync()
    {
        return await InvoiceRows.CountAsync();
    }

    /// <summary>
    /// Downloads an invoice by index. Waits for the invoice row and download button to be visible.
    /// </summary>
    public async Task DownloadInvoiceAsync(int index)
    {
        // Wait for invoice rows to be present
        await InvoiceRows.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        var downloadButton = GetInvoiceDownloadButton(index);
        await downloadButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await downloadButton.ClickAsync();
    }

    /// <summary>
    /// Checks if invoice download buttons are present
    /// </summary>
    public async Task<bool> AreInvoiceDownloadsAvailableAsync()
    {
        var count = await InvoiceRows.CountAsync();
        if (count == 0) return false;

        var downloadButton = GetInvoiceDownloadButton(0);
        return await downloadButton.CountAsync() > 0;
    }

    #endregion

    #region Messages

    /// <summary>
    /// Checks if a success message is visible
    /// </summary>
    public async Task<bool> IsSuccessMessageVisibleAsync()
    {
        return await IsVisibleAsync(SuccessMessage);
    }

    /// <summary>
    /// Gets the success message text
    /// </summary>
    public async Task<string?> GetSuccessMessageAsync()
    {
        if (await SuccessMessage.CountAsync() > 0)
        {
            return await SuccessMessage.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if an error message is visible
    /// </summary>
    public async Task<bool> IsErrorMessageVisibleAsync()
    {
        return await IsVisibleAsync(ErrorMessage);
    }

    /// <summary>
    /// Gets the error message text
    /// </summary>
    public async Task<string?> GetErrorMessageAsync()
    {
        if (await ErrorMessage.CountAsync() > 0)
        {
            return await ErrorMessage.First.TextContentAsync();
        }
        return null;
    }

    #endregion
}

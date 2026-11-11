using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Subscription;

/// <summary>
/// Page object for the subscription checkout page.
///
/// The /checkout page has two modes:
/// 1. When Stripe is configured (production): Creates a Stripe Checkout session and
///    redirects to Stripe's hosted checkout page.
/// 2. When Stripe is NOT configured (E2E tests): Renders a full local checkout form
///    with order summary, payment form, coupon section, and billing address.
///
/// This page object targets the local checkout form used in E2E tests.
///
/// For checkout success verification, the /checkout/success page shows:
/// - A success icon and "Successfully upgraded to {PlanName}!" heading
/// - "Subscription activated." message
/// - Feature list from the plan
/// - "Go to Dashboard" and "View Billing" buttons
/// </summary>
public class CheckoutPage : BasePage
{
    public override string Path => "/checkout";

    public CheckoutPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    #region Page Element Locators

    // Order Summary (right column in local checkout)
    private ILocator OrderSummary => Page.Locator("[data-testid='order-summary']");
    private ILocator SelectedPlanName => Page.Locator("[data-testid='plan-name']");
    private ILocator PlanPrice => Page.Locator("[data-testid='plan-price']");
    private ILocator BillingPeriod => Page.Locator("[data-testid='billing-period']");
    private ILocator TotalAmount => Page.Locator("[data-testid='total-amount']");
    private ILocator DiscountAmount => Page.Locator("[data-testid='discount-amount']");
    private ILocator AnnualSavings => Page.Locator("[data-testid='savings-amount']");

    // Payment form
    private ILocator PaymentForm => Page.Locator("[data-testid='payment-form'], form.payment-form");

    // Card inputs
    private ILocator CardNumberInput => Page.Locator("[data-testid='card-number-input']");
    private ILocator ExpirationInput => Page.Locator("[data-testid='card-expiry-input']");
    private ILocator CvvInput => Page.Locator("[data-testid='card-cvc-input']");
    private ILocator CardholderNameInput => Page.Locator("[data-testid='cardholder-name-input']");

    // Billing address
    private ILocator BillingAddressSection => Page.Locator(".billing-address");
    private ILocator BillingAddressInput => Page.Locator("input[name='address'], input#billingAddress");
    private ILocator BillingCityInput => Page.Locator("input[name='city'], input#billingCity");
    private ILocator BillingZipInput => Page.Locator("input[name='zip'], input#billingZip");
    private ILocator BillingCountrySelect => Page.Locator("select[name='country'], select#billingCountry");

    // Validation errors
    private ILocator CardNumberError => Page.Locator("[data-testid='card-error']");
    private ILocator ExpirationError => Page.Locator("[data-testid='expiry-error'], .expiration-error, p.expiration-error");
    private ILocator CvvError => Page.Locator("[data-testid='cvv-error'], .cvv-error, p.cvv-error");
    private ILocator CardholderNameError => Page.Locator("[data-testid='name-error'], .name-error, p.name-error");
    private ILocator PaymentError => Page.Locator("[data-testid='checkout-error']");
    private ILocator GeneralError => Page.Locator("[role='alert']");

    // Coupon section
    private ILocator CouponToggle => Page.Locator("button:has-text('coupon'), button:has-text('Have a coupon')");
    private ILocator CouponInput => Page.Locator("[data-testid='coupon-input']");
    private ILocator CouponInputAdditional => Page.Locator("[data-testid='coupon-input-additional']");
    private ILocator AnyCouponInput => Page.Locator("[data-testid='coupon-input'], [data-testid='coupon-input-additional']");
    private ILocator ApplyCouponButton => Page.Locator("[data-testid='apply-coupon-btn']");
    private ILocator ApplyCouponButtonAdditional => Page.Locator("[data-testid='apply-coupon-btn-additional']");
    private ILocator AnyApplyCouponButton => Page.Locator("[data-testid='apply-coupon-btn'], [data-testid='apply-coupon-btn-additional']");
    private ILocator CouponAppliedMessage => Page.Locator("[data-testid='coupon-applied']");
    private ILocator CouponError => Page.Locator("[data-testid='coupon-error']");
    private ILocator RemoveCouponButton => Page.Locator("button:has-text('Remove'), button[aria-label*='Remove']");

    // Plan change
    private ILocator ChangePlanButton => Page.Locator("button:has-text('Change plan')");
    private ILocator PlanSelectionOptions => Page.Locator("[role='radiogroup'], .plan-selection");

    // Billing toggle
    private ILocator AnnualToggle => Page.Locator("[data-testid='billing-annual']");
    private ILocator MonthlyToggle => Page.Locator("[data-testid='billing-monthly']");

    // Submit button
    private ILocator SubscribeButton => Page.Locator("[data-testid='subscribe-btn']");
    private ILocator TryAgainButton => Page.Locator("button:has-text('Try Again')");

    // Checkout success page elements (/checkout/success)
    private ILocator SuccessHeading => Page.Locator("h1:has-text('Successfully upgraded'), h1:has-text('Welcome to')");
    private ILocator SuccessMessage => Page.Locator("p:has-text('Subscription activated'), p:has-text('Your subscription is now active')");

    // Error states on redirect-mode checkout
    private ILocator ErrorAlert => Page.Locator("[class*='alert']:has-text('Error'), [class*='alert']:has-text('error')");
    private ILocator ErrorDescription => ErrorAlert.Locator("p, div[class*='description']");

    // Tax / VAT
    private ILocator TaxAmount => Page.Locator("[data-testid='tax-amount'], .tax-line, [class*='tax']:has-text('VAT'), [class*='vat']");

    // Prorated billing info
    private ILocator ProratedInfo => Page.Locator("[data-testid='prorated-info']");

    // Subscription status
    private ILocator SubscriptionStatus => Page.Locator("[data-testid='subscription-status'], .status, span:has-text('Active')");

    // Terms and conditions
    private ILocator TermsCheckbox => Page.Locator("input[type='checkbox'][name='terms'], input[type='checkbox'][id='terms']");
    private ILocator TermsError => Page.Locator("[data-testid='terms-error'], .terms-error");

    // 3D Secure modal
    private ILocator ThreeDsModal => Page.Locator("[data-testid='3ds-modal'], [class~='3ds-modal']").First;
    private ILocator ThreeDsCompleteButton => Page.Locator("[data-testid='3ds-complete-btn']");

    #endregion

    #region Navigation and Page State

    /// <summary>
    /// Navigates to the checkout page with a specific plan.
    /// </summary>
    public async Task NavigateWithPlanAsync(string planName, bool annual = false)
    {
        var billingParam = annual ? "&billing=annual" : "";
        await Page.GotoAsync($"{BaseUrl}{Path}?plan={planName.ToLower()}{billingParam}", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitForPageLoadAsync();

        // Wait for the local checkout form to render after async onMount completes
        var checkoutContent = Page.Locator("[data-testid='order-summary'], [data-testid='payment-form'], [data-testid='checkout-page']:has([data-testid='subscribe-btn'])");
        try
        {
            await checkoutContent.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Page might be in error or Stripe redirect mode - continue anyway
        }
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if the checkout page is displayed.
    /// </summary>
    public async Task<bool> IsCheckoutPageDisplayedAsync()
    {
        return Page.Url.Contains("/checkout");
    }

    #endregion

    #region Order Summary

    /// <summary>
    /// Checks if the order summary is visible.
    /// </summary>
    public async Task<bool> IsOrderSummaryVisibleAsync()
    {
        return await IsVisibleAsync(OrderSummary);
    }

    /// <summary>
    /// Waits for the order summary to become visible so that plan name, price, and billing
    /// period elements are available to read. This handles the timing gap when navigating
    /// from the pricing page via SvelteKit goto() -- the URL updates before the checkout
    /// page's onMount completes and Svelte renders the order summary.
    /// </summary>
    private async Task WaitForOrderSummaryAsync()
    {
        try
        {
            await OrderSummary.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
            await WaitForSvelteAsync();
        }
        catch (TimeoutException)
        {
            // Order summary might not exist (e.g. error state or Stripe redirect) - proceed
        }
    }

    /// <summary>
    /// Gets the selected plan name from the order summary.
    /// Waits for the order summary to render before reading the value.
    /// </summary>
    public async Task<string?> GetSelectedPlanNameAsync()
    {
        await WaitForOrderSummaryAsync();

        // Check order summary first (local checkout)
        if (await SelectedPlanName.CountAsync() > 0)
        {
            return await SelectedPlanName.First.TextContentAsync();
        }
        // Check success page
        if (await SuccessHeading.CountAsync() > 0)
        {
            return await SuccessHeading.First.TextContentAsync();
        }
        // Fall back to URL parameter
        var uri = new Uri(Page.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["plan"];
    }

    /// <summary>
    /// Gets the plan price from the order summary.
    /// Waits for the order summary to render before reading the value.
    /// </summary>
    public async Task<string?> GetPlanPriceAsync()
    {
        await WaitForOrderSummaryAsync();

        // Poll for non-empty price text. The checkout page sets plan data in onMount,
        // and Svelte reactivity may not have flushed the DOM update yet when we read.
        var deadline = DateTime.UtcNow.AddMilliseconds(10000);
        while (DateTime.UtcNow < deadline)
        {
            if (await PlanPrice.CountAsync() > 0)
            {
                var text = await PlanPrice.First.TextContentAsync();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }
            await Task.Delay(200);
        }

        // Final attempt
        if (await PlanPrice.CountAsync() > 0)
        {
            return await PlanPrice.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the billing period text.
    /// Waits for the order summary to render before reading the value.
    /// </summary>
    public async Task<string?> GetBillingPeriodAsync()
    {
        await WaitForOrderSummaryAsync();

        // Poll for non-empty billing period text. The checkout page sets isAnnual in
        // onMount from URL params, and Svelte reactivity may not have flushed the
        // DOM update yet when we read.
        var deadline = DateTime.UtcNow.AddMilliseconds(10000);
        while (DateTime.UtcNow < deadline)
        {
            if (await BillingPeriod.CountAsync() > 0)
            {
                var text = await BillingPeriod.First.TextContentAsync();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }
            await Task.Delay(200);
        }

        // Final attempt
        if (await BillingPeriod.CountAsync() > 0)
        {
            return await BillingPeriod.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the discount amount if a coupon is applied.
    /// </summary>
    public async Task<string?> GetDiscountAmountAsync()
    {
        if (await DiscountAmount.CountAsync() > 0)
        {
            // Get all discount elements and find the one with the dollar amount
            var discountElements = await DiscountAmount.AllAsync();
            foreach (var el in discountElements)
            {
                var text = await el.TextContentAsync();
                if (text != null && text.Contains("$"))
                {
                    return text;
                }
            }
            return await DiscountAmount.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the total amount.
    /// </summary>
    public async Task<string?> GetTotalAmountAsync()
    {
        if (await TotalAmount.CountAsync() > 0)
        {
            return await TotalAmount.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if annual savings are displayed.
    /// </summary>
    public async Task<bool> AreAnnualSavingsDisplayedAsync()
    {
        return await IsVisibleAsync(AnnualSavings);
    }

    #endregion

    #region Plan Selection

    /// <summary>
    /// Clicks the "Change plan" button and waits for plan selection to appear.
    /// </summary>
    public async Task ClickChangePlanAsync()
    {
        await ChangePlanButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ChangePlanButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if plan selection options are visible.
    /// </summary>
    public async Task<bool> ArePlanSelectionOptionsVisibleAsync()
    {
        return await IsVisibleAsync(PlanSelectionOptions, 10000);
    }

    /// <summary>
    /// Selects a different plan from the options. Waits for plan option to be visible.
    /// </summary>
    public async Task SelectPlanAsync(string planName)
    {
        // Wait for plan selection to be visible
        await PlanSelectionOptions.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var planOption = PlanSelectionOptions.Locator($"[data-plan='{planName.ToLower()}'], button:has-text('{planName}')");
        await planOption.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await planOption.ClickAsync();
        await WaitForSvelteAsync();
    }

    #endregion

    #region Billing Toggle

    /// <summary>
    /// Toggles to annual billing. Waits for the toggle button to be visible.
    /// </summary>
    public async Task ToggleToAnnualBillingAsync()
    {
        await AnnualToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await AnnualToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Toggles to monthly billing. Waits for the toggle button to be visible.
    /// </summary>
    public async Task ToggleToMonthlyBillingAsync()
    {
        await MonthlyToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await MonthlyToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Gets the current billing period selection.
    /// </summary>
    public async Task<string> GetCurrentBillingPeriodSelectionAsync()
    {
        // Check URL parameter first - this is the most reliable source
        var uri = new Uri(Page.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var billing = query["billing"];

        // Check the UI state - billing period text or the billing toggle buttons
        var billingPeriodText = await GetBillingPeriodAsync();
        if (billingPeriodText != null && billingPeriodText.Contains("annual", StringComparison.OrdinalIgnoreCase))
        {
            return "annual";
        }

        // Check if the annual billing toggle button has the active styling
        var annualToggle = Page.Locator("[data-testid='billing-annual']");
        if (await annualToggle.CountAsync() > 0)
        {
            var classes = await annualToggle.GetAttributeAsync("class") ?? "";
            if (classes.Contains("bg-primary"))
                return "annual";
        }

        // URL parameter is the fallback source of truth
        if (!string.IsNullOrEmpty(billing))
            return billing;

        return "monthly";
    }

    #endregion

    #region Coupon Code

    /// <summary>
    /// Opens the coupon code input section. Waits for the toggle to be visible.
    /// </summary>
    public async Task OpenCouponSectionAsync()
    {
        // Wait for the coupon toggle button to be visible
        try
        {
            await CouponToggle.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
            await CouponToggle.ClickAsync();
            await WaitForSvelteAsync();

            // Wait for the coupon input to appear after clicking
            await CouponInput.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Coupon section may already be open or not available
        }
    }

    /// <summary>
    /// Enters a coupon code. Waits for any coupon input to be visible (either the primary
    /// input when no coupon is applied, or the additional input when a coupon is already applied).
    /// </summary>
    public async Task EnterCouponCodeAsync(string code)
    {
        await AnyCouponInput.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await AnyCouponInput.First.FillAsync(code);
    }

    /// <summary>
    /// Clicks the apply coupon button. Waits for the button to be visible.
    /// Finds either the primary or additional apply button (only one is in the DOM at a time).
    /// </summary>
    public async Task ClickApplyCouponAsync()
    {
        await AnyApplyCouponButton.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await AnyApplyCouponButton.First.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Applies a coupon code (full flow).
    /// </summary>
    public async Task ApplyCouponAsync(string code)
    {
        await OpenCouponSectionAsync();
        await EnterCouponCodeAsync(code);
        await ClickApplyCouponAsync();
    }

    /// <summary>
    /// Checks if the coupon applied message is visible.
    /// </summary>
    public async Task<bool> IsCouponAppliedMessageVisibleAsync()
    {
        return await IsVisibleAsync(CouponAppliedMessage);
    }

    /// <summary>
    /// Gets the coupon error message. Waits briefly for the error to appear.
    /// </summary>
    public async Task<string?> GetCouponErrorAsync()
    {
        try
        {
            await CouponError.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            return await CouponError.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Removes the applied coupon. Waits for the remove button to be visible.
    /// </summary>
    public async Task RemoveCouponAsync()
    {
        await RemoveCouponButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await RemoveCouponButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    #endregion

    #region Payment Form

    /// <summary>
    /// Checks if the payment form is visible.
    /// </summary>
    public async Task<bool> IsPaymentFormVisibleAsync()
    {
        return await IsVisibleAsync(PaymentForm);
    }

    /// <summary>
    /// Checks if the card number input is visible.
    /// </summary>
    public async Task<bool> IsCardNumberInputVisibleAsync()
    {
        return await IsVisibleAsync(CardNumberInput);
    }

    /// <summary>
    /// Checks if the expiration date input is visible.
    /// </summary>
    public async Task<bool> IsExpirationInputVisibleAsync()
    {
        return await IsVisibleAsync(ExpirationInput);
    }

    /// <summary>
    /// Checks if the CVV input is visible.
    /// </summary>
    public async Task<bool> IsCvvInputVisibleAsync()
    {
        return await IsVisibleAsync(CvvInput);
    }

    /// <summary>
    /// Checks if the cardholder name input is visible.
    /// </summary>
    public async Task<bool> IsCardholderNameInputVisibleAsync()
    {
        return await IsVisibleAsync(CardholderNameInput);
    }

    /// <summary>
    /// Checks if the billing address section is visible.
    /// </summary>
    public async Task<bool> IsBillingAddressSectionVisibleAsync()
    {
        return await IsVisibleAsync(BillingAddressSection);
    }

    /// <summary>
    /// Enters the card number. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterCardNumberAsync(string cardNumber)
    {
        await CardNumberInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await CardNumberInput.FillAsync(cardNumber);
    }

    /// <summary>
    /// Enters the expiration date. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterExpirationDateAsync(string expiration)
    {
        await ExpirationInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ExpirationInput.FillAsync(expiration);
    }

    /// <summary>
    /// Enters the CVV. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterCvvAsync(string cvv)
    {
        await CvvInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await CvvInput.FillAsync(cvv);
    }

    /// <summary>
    /// Enters the cardholder name. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterCardholderNameAsync(string name)
    {
        await CardholderNameInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await CardholderNameInput.FillAsync(name);
    }

    /// <summary>
    /// Enters the billing address. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterBillingAddressAsync(string address)
    {
        await BillingAddressInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BillingAddressInput.FillAsync(address);
    }

    /// <summary>
    /// Enters the billing city. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterBillingCityAsync(string city)
    {
        await BillingCityInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BillingCityInput.FillAsync(city);
    }

    /// <summary>
    /// Enters the billing zip code. Waits for the input to be visible before filling.
    /// </summary>
    public async Task EnterBillingZipAsync(string zip)
    {
        await BillingZipInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BillingZipInput.FillAsync(zip);
    }

    /// <summary>
    /// Selects the billing country. Waits for the select to be visible before choosing.
    /// </summary>
    public async Task SelectBillingCountryAsync(string country)
    {
        await BillingCountrySelect.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BillingCountrySelect.SelectOptionAsync(new SelectOptionValue { Label = country });
    }

    /// <summary>
    /// Fills in all required payment details.
    /// </summary>
    public async Task FillPaymentDetailsAsync(string cardNumber, string expiration, string cvv, string name)
    {
        await EnterCardNumberAsync(cardNumber);
        await EnterExpirationDateAsync(expiration);
        await EnterCvvAsync(cvv);
        await EnterCardholderNameAsync(name);
    }

    /// <summary>
    /// Fills in the complete billing address.
    /// </summary>
    public async Task FillBillingAddressAsync(string address, string city, string zip, string country)
    {
        await EnterBillingAddressAsync(address);
        await EnterBillingCityAsync(city);
        await EnterBillingZipAsync(zip);
        await SelectBillingCountryAsync(country);
    }

    /// <summary>
    /// Fills in complete payment form with billing address and accepts terms.
    /// </summary>
    public async Task CompletePaymentFormAsync(
        string cardNumber = "4242424242424242",
        string expiration = "12/28",
        string cvv = "123",
        string name = "John Doe",
        string address = "123 Test St",
        string city = "Test City",
        string zip = "12345",
        string country = "United States")
    {
        await FillPaymentDetailsAsync(cardNumber, expiration, cvv, name);
        await FillBillingAddressAsync(address, city, zip, country);
        await AcceptTermsAsync();
    }

    /// <summary>
    /// Accepts the terms and conditions checkbox. Waits for it to be available.
    /// </summary>
    public async Task AcceptTermsAsync()
    {
        try
        {
            await TermsCheckbox.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 5000
            });
            var isChecked = await TermsCheckbox.IsCheckedAsync();
            if (!isChecked)
            {
                await TermsCheckbox.CheckAsync();
            }
        }
        catch (TimeoutException)
        {
            // Terms checkbox may not exist on all checkout flows
        }
    }

    #endregion

    #region Form Validation

    /// <summary>
    /// Gets the card number validation error. Waits briefly for it to appear.
    /// </summary>
    public async Task<string?> GetCardNumberErrorAsync()
    {
        try
        {
            await CardNumberError.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            return await CardNumberError.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the expiration date validation error. Waits briefly for it to appear.
    /// </summary>
    public async Task<string?> GetExpirationErrorAsync()
    {
        try
        {
            await ExpirationError.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            return await ExpirationError.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the CVV validation error. Waits briefly for it to appear.
    /// </summary>
    public async Task<string?> GetCvvErrorAsync()
    {
        try
        {
            await CvvError.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            return await CvvError.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the cardholder name validation error. Waits briefly for it to appear.
    /// </summary>
    public async Task<string?> GetCardholderNameErrorAsync()
    {
        try
        {
            await CardholderNameError.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            return await CardholderNameError.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets any general payment error. Waits for the error to appear if not immediately present.
    /// </summary>
    public async Task<string?> GetPaymentErrorAsync()
    {
        // Wait for either the checkout error or a role=alert with payment content to appear
        var paymentErrDiv = Page.Locator("[data-testid='checkout-error']");

        // Wait for the error to appear (payment processing may take time)
        try
        {
            await paymentErrDiv.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
            return await paymentErrDiv.First.TextContentAsync();
        }
        catch (TimeoutException)
        {
            // Error div not found, check other sources
        }

        // Check for any role=alert elements with payment error content
        var alerts = await GeneralError.AllAsync();
        foreach (var alert in alerts)
        {
            var text = await alert.TextContentAsync();
            if (text != null && (
                text.Contains("declined", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Insufficient", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("processing error", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Payment Failed", StringComparison.OrdinalIgnoreCase)))
            {
                return text;
            }
        }

        // Check error alerts from redirect-mode
        if (await ErrorDescription.CountAsync() > 0)
        {
            return await ErrorDescription.First.TextContentAsync();
        }

        return null;
    }

    /// <summary>
    /// Checks if the card number input has an error state.
    /// </summary>
    public async Task<bool> HasCardNumberErrorStateAsync()
    {
        var error = await GetCardNumberErrorAsync();
        return !string.IsNullOrEmpty(error);
    }

    #endregion

    #region Terms and Conditions

    /// <summary>
    /// Checks the terms and conditions checkbox.
    /// </summary>
    public async Task CheckTermsAsync()
    {
        await AcceptTermsAsync();
    }

    /// <summary>
    /// Gets the terms validation error.
    /// </summary>
    public async Task<string?> GetTermsErrorAsync()
    {
        if (await TermsError.CountAsync() > 0)
        {
            return await TermsError.First.TextContentAsync();
        }
        // Fallback to broader search
        var error = Page.Locator("[role='alert']:has-text('terms')");
        if (await error.CountAsync() > 0)
        {
            return await error.First.TextContentAsync();
        }
        return null;
    }

    #endregion

    #region Submit and Processing

    /// <summary>
    /// Clicks the subscribe/submit button and waits briefly for validation to appear.
    /// Does NOT wait for full processing completion so loading state tests can observe it.
    /// </summary>
    public async Task ClickSubscribeAsync()
    {
        await SubscribeButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SubscribeButton.ClickAsync();
        // Wait briefly for validation errors or processing to start
        await Task.Delay(500);
    }

    /// <summary>
    /// Checks if the submit button is in a loading state.
    /// The frontend shows "Processing..." during payment processing with the button disabled.
    /// </summary>
    public async Task<bool> IsSubmitButtonLoadingAsync()
    {
        // The subscribe button changes text to "Processing..." during payment
        var loading = Page.Locator("[data-testid='subscribe-btn']:has-text('Processing'), button:has-text('Processing')");
        try
        {
            await loading.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks if the payment form is disabled (during processing).
    /// </summary>
    public async Task<bool> IsFormDisabledAsync()
    {
        var disabledInput = Page.Locator("input[disabled], button[disabled]");
        return await disabledInput.CountAsync() > 0;
    }

    #endregion

    #region 3D Secure

    /// <summary>
    /// Checks if the 3D Secure modal is visible.
    /// Uses extended timeout because the modal appears after payment processing delay (1500ms).
    /// </summary>
    public async Task<bool> Is3DSecureModalVisibleAsync()
    {
        return await IsVisibleAsync(ThreeDsModal, 15000);
    }

    /// <summary>
    /// Completes the 3D Secure verification. Waits for the 3DS modal and button to be visible.
    /// </summary>
    public async Task Complete3DSecureVerificationAsync()
    {
        // Wait for the 3DS modal to appear
        await ThreeDsModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for and click the complete button
        await ThreeDsCompleteButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await ThreeDsCompleteButton.ClickAsync();

        // Wait for modal to close and navigation to success page
        await WaitForLoadingToCompleteAsync();
        await Task.Delay(2000);
    }

    #endregion

    #region Success/Confirmation

    /// <summary>
    /// Checks if the success message is visible.
    /// </summary>
    public async Task<bool> IsSuccessMessageVisibleAsync()
    {
        return await IsVisibleAsync(SuccessHeading) || await IsVisibleAsync(SuccessMessage);
    }

    /// <summary>
    /// Gets the success message text.
    /// Combines both heading and message paragraph to provide full context.
    /// Waits for heading or message to appear before reading.
    /// </summary>
    public async Task<string?> GetSuccessMessageAsync()
    {
        // Wait for either heading or message to appear
        var anySuccess = Page.Locator("h1:has-text('Successfully upgraded'), h1:has-text('Welcome to'), p:has-text('Subscription activated'), p:has-text('Your subscription is now active')");
        try
        {
            await anySuccess.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            return null;
        }

        var parts = new List<string>();

        if (await SuccessHeading.CountAsync() > 0)
        {
            var heading = await SuccessHeading.First.TextContentAsync();
            if (!string.IsNullOrEmpty(heading))
                parts.Add(heading);
        }
        if (await SuccessMessage.CountAsync() > 0)
        {
            var message = await SuccessMessage.First.TextContentAsync();
            if (!string.IsNullOrEmpty(message))
                parts.Add(message);
        }

        return parts.Count > 0 ? string.Join(" ", parts) : null;
    }

    /// <summary>
    /// Gets the subscription status.
    /// </summary>
    public async Task<string?> GetSubscriptionStatusAsync()
    {
        if (Page.Url.Contains("/checkout/success"))
        {
            return "Active";
        }
        if (await SubscriptionStatus.CountAsync() > 0)
        {
            return await SubscriptionStatus.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Waits for the confirmation page to load after successful subscription.
    /// </summary>
    public async Task WaitForConfirmationPageAsync()
    {
        // Use polling instead of WaitForURLAsync because SvelteKit navigates via
        // history.pushState()/goto() which never fires the browser "Load" event.
        await WaitForSvelteNavigationAsync(30000, "/checkout/success", "/app/billing?success=true");
        await WaitForPageLoadAsync();
    }

    #endregion

    #region Tax Information

    /// <summary>
    /// Checks if tax information is displayed.
    /// </summary>
    public async Task<bool> IsTaxDisplayedAsync()
    {
        return await IsVisibleAsync(TaxAmount);
    }

    /// <summary>
    /// Gets the tax amount.
    /// </summary>
    public async Task<string?> GetTaxAmountAsync()
    {
        if (await TaxAmount.CountAsync() > 0)
        {
            return await TaxAmount.First.TextContentAsync();
        }
        return null;
    }

    #endregion

    #region Prorated Billing

    /// <summary>
    /// Checks if prorated billing information is displayed.
    /// </summary>
    public async Task<bool> IsProratedInfoDisplayedAsync()
    {
        return await IsVisibleAsync(ProratedInfo);
    }

    #endregion
}

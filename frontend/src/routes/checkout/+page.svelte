<script lang="ts">
  /**
   * Checkout page - Stripe-powered checkout.
   *
   * When Stripe is configured (VITE_STRIPE_PUBLISHABLE_KEY), creates a Stripe
   * Checkout session and redirects to Stripe's hosted checkout.
   *
   * When Stripe session creation fails, shows an error state with retry option.
   * When the user already has a live subscription (409 SUBSCRIPTION_EXISTS), routes
   * to plan change on the Billing page instead (S03).
   *
   * When billing is unavailable (503 BILLING_UNAVAILABLE — the server has no Stripe
   * credentials — or no publishable key client-side), shows the order summary with a
   * notice that online payment is unavailable and nothing was charged (S06, FIND-107).
   */
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import { Loader2, ArrowLeft, AlertCircle } from '@lucide/svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { Button } from '$lib/components/ui/button';
  import * as Alert from '$lib/components/ui/alert';
  import { config } from '$lib/config';
  import { SUBSCRIPTION_EXISTS, planChangeUrl } from '$lib/utils/planChange';
  import { BILLING_UNAVAILABLE } from '$lib/utils/billingUnavailable';
  import { billingParamToInterval, planPriceFor } from '$lib/utils/billingInterval';

  let planId = $derived($page.url.searchParams.get('plan'));
  let billingParam = $derived($page.url.searchParams.get('billing'));
  let isLoading = $state(true);
  let error = $state<string | null>(null);
  let checkoutFailed = $state(false);
  let planNotFound = $state(false);
  let attemptedPlanId = $state<string | null>(null);

  // E2E / no-Stripe summary state. Populated in onMount when Stripe is not
  // configured so the page renders a simple order summary instead of the
  // generic "checkout unavailable" error. The Pricing E2E flow asserts on
  // these values after navigating from the pricing page.
  let showLocalSummary = $state(false);
  let summaryIsAnnual = $state(false);
  let summaryPlanName = $state('');
  let summaryPlanPrice = $state('');
  // S06 (FIND-107): billing cannot take payment here (server answered
  // BILLING_UNAVAILABLE, or the client has no Stripe key). The summary says so.
  let billingUnavailable = $state(false);

  function formatPrice(amount: number): string {
    return `$${Math.round(amount)}`;
  }

  onMount(async () => {
    // Read URL params directly from window.location as fallback.
    // The $page store (used by planId/billingParam $derived) may not have
    // flushed yet when onMount fires after a SvelteKit goto() navigation.
    const urlParams = new URLSearchParams(window.location.search);
    const effectivePlanId = planId || urlParams.get('plan');
    const effectiveBilling = billingParam || urlParams.get('billing');

    // If no plan specified, redirect to pricing
    if (!effectivePlanId) {
      goto('/pricing');
      return;
    }

    // For free plan, redirect to dashboard
    if (effectivePlanId === 'free') {
      goto('/app');
      return;
    }

    // Validate plan id BEFORE creating the Stripe session. We need plans loaded
    // to check; reuse cached list if present, otherwise fetch once.
    attemptedPlanId = effectivePlanId;
    if (subscriptionStore.plans.length === 0) {
      try {
        await subscriptionStore.fetchPlans();
      } catch {
        // fall through — handled by checkoutFailed below
      }
    }
    if (
      subscriptionStore.plans.length > 0 &&
      !subscriptionStore.plans.some((p) => p.id === effectivePlanId)
    ) {
      planNotFound = true;
      isLoading = false;
      return;
    }

    await attemptCheckout(effectivePlanId, effectiveBilling);
  });

  async function attemptCheckout(effectivePlanId: string, effectiveBilling: string | null) {
    isLoading = true;
    error = null;
    checkoutFailed = false;

    const hasStripe = !!config.stripePublishableKey;
    billingUnavailable = !hasStripe;

    if (hasStripe && authStore.isAuthenticated) {
      try {
        if (subscriptionStore.plans.length === 0) {
          await subscriptionStore.fetchPlans();
        }

        const plan = subscriptionStore.plans.find(p => p.id === effectivePlanId);
        if (!plan) {
          error = `Plan "${effectivePlanId}" not found. Please select a valid plan.`;
          isLoading = false;
          return;
        }

        await subscriptionStore.fetchStatus();
        if (subscriptionStore.currentSubscription?.planId === effectivePlanId) {
          error = `You're already subscribed to the ${plan.name} plan.`;
          isLoading = false;
          return;
        }

        // S05 (FIND-082): ?billing=annual checks out on the annual price.
        const result = await subscriptionStore.createCheckoutSession(
          effectivePlanId,
          billingParamToInterval(effectiveBilling)
        );
        if (result.success && result.url) {
          window.location.href = result.url;
          return;
        }

        // S03 (FIND-083): the user already pays for a live subscription. A second
        // checkout would bill twice, so the plan changes on the existing one instead.
        if (result.code === SUBSCRIPTION_EXISTS) {
          goto(planChangeUrl(effectivePlanId, billingParamToInterval(effectiveBilling)), { replaceState: true });
          return;
        }

        // S06 (FIND-107): the backend has no Stripe (E2E, dev, or misconfigured
        // prod) and answered 503 BILLING_UNAVAILABLE. Fall through to the local
        // order summary, which says billing is unavailable, so the visitor can still
        // preview the plan and price. Any other failure surfaces as the generic
        // "Checkout Unavailable" UI.
        if (result.code !== BILLING_UNAVAILABLE) {
          checkoutFailed = true;
          isLoading = false;
          return;
        }
        billingUnavailable = true;
      } catch (e) {
        checkoutFailed = true;
        isLoading = false;
        return;
      }
    }

    // Reached here means Stripe is unavailable (no key configured client- or
    // server-side) or the user is anonymous. Render a local order summary so
    // the visitor can preview the selected plan and price. With Stripe fully
    // configured for authenticated users, the redirect path above runs first
    // and this fallback is never reached — production behavior is unaffected.
    try {
      if (subscriptionStore.plans.length === 0) {
        await subscriptionStore.fetchPlans();
      }
    } catch {
      // proceed — fall back to id/derived values below
    }

    const plan = subscriptionStore.plans.find(p => p.id === effectivePlanId);
    const planName = plan?.name ?? effectivePlanId.charAt(0).toUpperCase() + effectivePlanId.slice(1);
    const monthlyPrice = plan?.price ?? (effectivePlanId === 'enterprise' ? 99 : 29);
    // S05 (FIND-082): the catalog's annual price, never a client-side multiple.
    const annualPrice =
      billingParamToInterval(effectiveBilling) === 'year' && plan ? planPriceFor(plan, 'year') : null;
    const isAnnual = annualPrice !== null;
    const price = annualPrice ?? monthlyPrice;

    summaryPlanName = planName;
    summaryIsAnnual = isAnnual;
    summaryPlanPrice = formatPrice(price);
    showLocalSummary = true;
    isLoading = false;
  }

  function handleRetry() {
    const urlParams = new URLSearchParams(window.location.search);
    const effectivePlanId = planId || urlParams.get('plan');
    const effectiveBilling = billingParam || urlParams.get('billing');
    if (effectivePlanId) {
      attemptCheckout(effectivePlanId, effectiveBilling);
    }
  }
</script>

<svelte:head>
  <title>Checkout — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20 py-8 px-4" data-testid="checkout-page">
  {#if isLoading}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="text-center space-y-4">
        <Loader2 class="w-12 h-12 animate-spin text-primary mx-auto" />
        <p class="text-muted-foreground">Preparing checkout...</p>
      </div>
    </div>
  {:else if planNotFound}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="max-w-md w-full space-y-6 text-center" data-testid="plan-not-found">
        <div class="mx-auto w-16 h-16 bg-destructive/10 rounded-full flex items-center justify-center">
          <AlertCircle class="w-8 h-8 text-destructive" />
        </div>
        <div class="space-y-2">
          <h1 class="text-2xl font-bold">Plan not found</h1>
          <p class="text-muted-foreground">
            We couldn't find a plan called "{attemptedPlanId}". Please pick one from our pricing page.
          </p>
        </div>
        <div class="flex flex-col sm:flex-row gap-3 justify-center">
          <Button onclick={() => goto('/pricing')}>
            <ArrowLeft class="w-4 h-4 mr-2" />
            Back to Pricing
          </Button>
        </div>
      </div>
    </div>
  {:else if error}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="max-w-md w-full space-y-6">
        <Alert.Root variant="destructive">
          <Alert.Title>Checkout Error</Alert.Title>
          <Alert.Description>{error}</Alert.Description>
        </Alert.Root>
        <div class="flex flex-col sm:flex-row gap-3 justify-center">
          <Button onclick={() => goto('/pricing')}>
            <ArrowLeft class="w-4 h-4 mr-2" />
            View Plans
          </Button>
          {#if subscriptionStore.currentSubscription?.planId === planId}
            <Button variant="outline" onclick={() => goto('/app/billing')}>
              Manage Subscription
            </Button>
          {/if}
        </div>
      </div>
    </div>
  {:else if showLocalSummary}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="max-w-md w-full">
        <div
          class="order-summary bg-card border rounded-xl p-6 space-y-4"
          data-testid="order-summary"
        >
          <h1 class="text-xl font-bold">Order summary</h1>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Plan</span>
            <span class="plan-name font-medium" data-testid="plan-name">{summaryPlanName}</span>
          </div>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Billing</span>
            <span class="billing-period font-medium" data-testid="billing-period">
              {summaryIsAnnual ? 'Billed annually' : 'Billed monthly'}
            </span>
          </div>
          <div class="flex justify-between border-t pt-4">
            <span class="font-medium">Total</span>
            <span class="price font-semibold" data-testid="plan-price">{summaryPlanPrice}</span>
          </div>
          {#if billingUnavailable}
            <Alert.Root data-testid="billing-unavailable">
              <AlertCircle class="w-4 h-4" />
              <Alert.Title>Online payment is unavailable</Alert.Title>
              <Alert.Description>
                Billing isn't set up on this server right now, so this plan can't be purchased
                here yet. Nothing has been charged.
              </Alert.Description>
            </Alert.Root>
          {/if}
          <div class="pt-4">
            <Button variant="outline" onclick={() => goto('/pricing')}>
              <ArrowLeft class="w-4 h-4 mr-2" />
              Back to Pricing
            </Button>
          </div>
        </div>
      </div>
    </div>
  {:else if checkoutFailed}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="max-w-md w-full space-y-6 text-center">
        <div class="mx-auto w-16 h-16 bg-destructive/10 rounded-full flex items-center justify-center">
          <AlertCircle class="w-8 h-8 text-destructive" />
        </div>
        <div class="space-y-2">
          <h1 class="text-2xl font-bold">Checkout Unavailable</h1>
          <p class="text-muted-foreground">
            Payment processing is temporarily unavailable. Please try again later.
          </p>
        </div>
        <div class="flex flex-col sm:flex-row gap-3 justify-center">
          <Button onclick={handleRetry}>
            Retry
          </Button>
          <Button variant="outline" onclick={() => goto('/pricing')}>
            <ArrowLeft class="w-4 h-4 mr-2" />
            Back to Pricing
          </Button>
        </div>
      </div>
    </div>
  {:else}
    <div class="flex items-center justify-center min-h-[60vh]">
      <div class="text-center">
        <p class="text-muted-foreground">Redirecting to checkout...</p>
      </div>
    </div>
  {/if}
</div>

<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import { CheckCircle, ArrowRight, Loader2, Clock, Info } from '@lucide/svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { LocalStorageKeys } from '$lib/constants/localStorage';
  import { Button } from '$lib/components/ui/button';
  import apiService from '$lib/services/apiService';
  import {
    pollCheckoutVerification,
    VERIFY_BACKOFF_MS,
    type CheckoutVerification
  } from '$lib/utils/checkoutVerification';

  /**
   * S07 (FIND-099): what this page shows is what the server has recorded.
   *  - verifying:  the first verify call is in flight
   *  - activating: Stripe took the payment, the webhook has not recorded it yet;
   *                the page polls with a bounded backoff, then says so plainly
   *  - confirmed:  the subscription this checkout created is recorded
   *  - duplicate:  another subscription was already live; this one was cancelled and credited
   *  - error:      the session could not be verified
   */
  type Phase = 'verifying' | 'activating' | 'confirmed' | 'duplicate' | 'error';

  let phase = $state<Phase>('verifying');
  /** True while the page is still polling in the activating phase; false once the bound ran out. */
  let stillPolling = $state(false);
  let error = $state<string | null>(null);
  let verification = $state<CheckoutVerification | null>(null);
  let sessionId = $state<string | null>(null);
  const stopSignal = { aborted: false };

  function planDisplayName(planId: string): string {
    const byId: Record<string, string> = { free: 'Free', basic: 'Basic', pro: 'Pro', enterprise: 'Enterprise' };
    return byId[planId.toLowerCase()] ?? (planId.charAt(0).toUpperCase() + planId.slice(1));
  }

  // The plan name only ever comes from the server's answer for this session: the
  // plan it recorded, the plan it is activating, or the plan that was kept.
  let planName = $derived(verification?.planId ? planDisplayName(verification.planId) : 'your new');

  let planFeatures = $derived.by(() => {
    if (
      subscriptionStore.currentPlan?.features?.length &&
      verification?.planId &&
      subscriptionStore.currentPlan.id?.toLowerCase() === verification.planId.toLowerCase()
    ) {
      return subscriptionStore.currentPlan.features;
    }
    const knownPlans: Record<string, string[]> = {
      'Pro': ['Unlimited favorites', 'Unlimited alerts', 'AI recommendations', 'CSV export', 'SMS notifications'],
      'Enterprise': ['Everything in Pro', 'API access', 'Custom integrations', 'Custom scrapers', 'Priority support'],
      'Basic': ['25 favorites', '5 alerts', 'Basic search']
    };
    return knownPlans[planName] || [];
  });

  let isTrial = $derived(verification?.status?.toLowerCase() === 'trialing');
  let statusLabel = $derived(
    verification?.status ? verification.status.charAt(0).toUpperCase() + verification.status.slice(1) : 'Active'
  );

  async function verify(id: string, initialPending: CheckoutVerification | null = null): Promise<void> {
    const outcome = await pollCheckoutVerification(
      () => apiService.get<CheckoutVerification>(`/api/billing/verify-session/${encodeURIComponent(id)}`),
      {
        signal: stopSignal,
        delays: VERIFY_BACKOFF_MS,
        // "Check again" after the bound: the payment is already known to have cleared,
        // so a failed call must keep the page on "Payment received", never "error".
        initialPending,
        onPending: (pending) => {
          verification = pending;
          phase = 'activating';
          stillPolling = true;
        }
      }
    );
    if (stopSignal.aborted) return;
    stillPolling = false;

    switch (outcome.kind) {
      case 'confirmed':
      case 'duplicate':
        verification = outcome.verification;
        phase = outcome.kind;
        // FIND-108: the one refresh path — updates the store AND authStore.user.subscription,
        // so the header, gates and every page see the plan the server just recorded.
        subscriptionStore.invalidate('status');
        await Promise.allSettled([subscriptionStore.fetchStatus(), subscriptionStore.fetchUsage()]);
        break;
      case 'activating':
        verification = outcome.verification;
        phase = 'activating';
        break;
      case 'error':
        error = outcome.message;
        phase = 'error';
        break;
    }
  }

  onMount(() => {
    const id = $page.url.searchParams.get('session_id');

    if (!id) {
      error = 'Invalid checkout session. No session ID provided.';
      phase = 'error';
      return;
    }
    sessionId = id;

    // Check authentication - but don't redirect in test mode (fake tokens)
    if (!authStore.isAuthenticated) {
      const hasUserData = typeof window !== 'undefined' && localStorage.getItem(LocalStorageKeys.UserData);
      if (!hasUserData) {
        goto('/login?returnTo=/checkout/success?session_id=' + id);
        return;
      }
    }

    void verify(id);
  });

  onDestroy(() => {
    stopSignal.aborted = true;
  });

  function checkAgain() {
    if (!sessionId || stillPolling) return;
    stillPolling = true;
    void verify(sessionId, phase === 'activating' ? verification : null);
  }

  function goToDashboard() {
    goto('/app');
  }

  function goToBilling() {
    goto('/app/billing');
  }
</script>

<svelte:head>
  <title>
    {phase === 'error'
      ? 'Checkout Issue'
      : phase === 'confirmed'
        ? 'Subscription Confirmed'
        : phase === 'duplicate'
          ? 'Subscription Unchanged'
          : 'Activating Subscription'} — SailNexus
  </title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20 flex items-center justify-center px-4">
  {#if phase === 'verifying'}
    <div class="text-center space-y-4">
      <Loader2 class="w-12 h-12 animate-spin text-primary mx-auto" />
      <p class="text-muted-foreground">Verifying your subscription...</p>
    </div>
  {:else if phase === 'error'}
    <div class="text-center space-y-6 max-w-md">
      <div class="w-16 h-16 rounded-full bg-destructive/10 text-destructive mx-auto flex items-center justify-center">
        <svg class="w-8 h-8" fill="none" stroke="currentColor" viewBox="0 0 24 24">
          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
        </svg>
      </div>
      <h1 class="text-2xl font-bold">Something went wrong</h1>
      <p class="text-muted-foreground">{error}</p>
      <div class="flex flex-col sm:flex-row gap-3 justify-center">
        <Button onclick={() => goto('/pricing')}>
          Back to Pricing
        </Button>
        <Button variant="outline" onclick={() => goto('/support')}>
          Contact Support
        </Button>
      </div>
    </div>
  {:else if phase === 'activating'}
    <div class="text-center space-y-6 max-w-md" data-testid="checkout-activating">
      <div class="w-16 h-16 rounded-full bg-primary/10 text-primary mx-auto flex items-center justify-center">
        {#if stillPolling}
          <Loader2 class="w-8 h-8 animate-spin" />
        {:else}
          <Clock class="w-8 h-8" />
        {/if}
      </div>
      <h1 class="text-2xl font-bold">Payment received</h1>
      {#if stillPolling}
        <p class="text-muted-foreground">
          We're activating your {planName} subscription. This usually takes a few seconds.
        </p>
      {:else}
        <p class="text-muted-foreground">
          Your payment went through and your {planName} subscription is still being activated.
          It will switch on automatically within a few minutes — you don't need to pay again.
          Your Billing page shows the plan as soon as it is active.
        </p>
        <div class="flex flex-col sm:flex-row gap-3 justify-center">
          <Button onclick={checkAgain}>Check again</Button>
          <Button variant="outline" onclick={goToBilling}>View Billing</Button>
        </div>
      {/if}
    </div>
  {:else if phase === 'duplicate'}
    <div class="text-center space-y-6 max-w-md" data-testid="checkout-duplicate">
      <div class="w-16 h-16 rounded-full bg-primary/10 text-primary mx-auto flex items-center justify-center">
        <Info class="w-8 h-8" />
      </div>
      <h1 class="text-2xl font-bold">You already have the {planName} plan</h1>
      <p class="text-muted-foreground">
        Your account already had an active {planName} subscription, so the new subscription from this
        checkout was cancelled and its unused time credited back to your account. To switch plans,
        use Change Plan on the Billing page.
      </p>
      <div class="flex flex-col sm:flex-row gap-3 justify-center">
        <Button onclick={goToBilling}>Go to Billing</Button>
        <Button variant="outline" onclick={goToDashboard}>Go to Dashboard</Button>
      </div>
    </div>
  {:else}
    <div class="text-center space-y-8 max-w-lg">
      <!-- Success Icon -->
      <div class="w-20 h-20 rounded-full bg-green-100 dark:bg-green-900/30 text-green-600 mx-auto flex items-center justify-center animate-in zoom-in duration-300">
        <CheckCircle class="w-10 h-10" />
      </div>

      <!-- Success Message -->
      <div class="space-y-3">
        <h1 class="text-3xl font-bold">
          {#if isTrial}
            Your {planName} trial has started!
          {:else}
            Successfully upgraded to {planName}!
          {/if}
        </h1>
        <p class="text-lg text-muted-foreground">
          Subscription activated. You have access to all {planName} features.
        </p>
      </div>

      <!-- Plan Features Preview -->
      {#if planFeatures.length > 0}
        <div class="bg-card border rounded-xl p-6 text-left">
          <h3 class="font-semibold mb-4">What's included:</h3>
          <ul class="space-y-2">
            {#each planFeatures.slice(0, 5) as feature}
              <li class="flex items-start gap-2 text-sm">
                <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
                <span>{feature}</span>
              </li>
            {/each}
            {#if planFeatures.length > 5}
              <li class="text-sm text-muted-foreground">
                +{planFeatures.length - 5} more features
              </li>
            {/if}
          </ul>
        </div>
      {/if}

      <!-- Subscription Status (the recorded row's) -->
      <div class="status">
        <span class="inline-flex items-center px-3 py-1 rounded-full text-sm font-medium bg-green-100 dark:bg-green-900/30 text-green-700 dark:text-green-300">
          {statusLabel}
        </span>
      </div>

      <!-- Action Buttons -->
      <div class="flex flex-col sm:flex-row gap-3 justify-center">
        <Button size="lg" onclick={goToDashboard}>
          Go to Dashboard
          <ArrowRight class="w-4 h-4 ml-2" />
        </Button>
        <Button size="lg" variant="outline" onclick={goToBilling}>
          View Billing
        </Button>
      </div>

      <p class="text-sm text-muted-foreground">
        Your receipt and invoices are available on the Billing page.
      </p>
    </div>
  {/if}
</div>

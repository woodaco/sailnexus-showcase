<script lang="ts">
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { replaceState } from '$app/navigation';
  import { CreditCard, RefreshCw, X, AlertCircle, Check, ExternalLink, Loader2 } from '@lucide/svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import { buildKnownPlans } from '$lib/utils/billingTestMode';
  import { hydrateBillingFromTestStorage } from '$lib/utils/testDataHydration';
  import apiService from '$lib/services/apiService';
  import type { SubscriptionResult } from '$lib/types/subscription';
  import { billingParamToInterval, planPriceFor } from '$lib/utils/billingInterval';
  import type { BillingInterval } from '$lib/types/subscription';
  import CurrentPlanCard from '$lib/components/billing/CurrentPlanCard.svelte';
  import UsageProgressBar from '$lib/components/billing/UsageProgressBar.svelte';
  import InvoiceTable from '$lib/components/billing/InvoiceTable.svelte';
  import { Button } from '$lib/components/ui/button';
  import * as Card from '$lib/components/ui/card';
  import * as Alert from '$lib/components/ui/alert';
  import CancelSubscriptionDialog from './_dialogs/CancelSubscriptionDialog.svelte';
  import ChangePlanDialog from './_dialogs/ChangePlanDialog.svelte';
  import DowngradeDialog from './_dialogs/DowngradeDialog.svelte';
  import UpgradeDialog from './_dialogs/UpgradeDialog.svelte';
  import { SUBSCRIPTION_EXISTS } from '$lib/utils/planChange';
  import { BILLING_UNAVAILABLE, NO_BILLING_ACCOUNT } from '$lib/utils/billingUnavailable';
  import InvoicePdfDownloads from './_dialogs/InvoicePdfDownloads.svelte';

  let showCancelDialog = $state(false);
  let cancelReason = $state('');
  let isCanceling = $state(false);
  let showChangePlanDialog = $state(false);
  let showDowngradeDialog = $state(false);
  let showUpgradeDialog = $state(false);
  let isChangingPlan = $state(false);
  let selectedNewPlan = $state<string | null>(null);
  // S05 review: interval chosen on pricing/checkout (?billing=) for a ?change_plan
  // hand-off. Null means "keep the subscription's interval" (the dialog path).
  let requestedInterval = $state<BillingInterval | null>(null);

  let showSuccessMessage = $derived($page.url.searchParams.get('success') === 'true');

  // Known plans for plan change dialog. Sourced from the test-mode util
  // so the page and the E2E hydration path agree on a single descriptor list.
  const KNOWN_PLANS = buildKnownPlans();

  // S05 (FIND-082): a plan change keeps the subscription's interval, so the dialogs
  // quote each plan at that interval — an annual subscriber sees annual prices.
  let billingInterval = $derived(subscriptionStore.currentSubscription?.interval ?? 'month');
  let planOptions = $derived(
    KNOWN_PLANS.map((known) => {
      const catalog = subscriptionStore.plans.find((p) => p.id === known.id);
      const price = billingInterval === 'year' && catalog ? planPriceFor(catalog, 'year') : null;
      return { ...known, price: price ?? known.price, interval: price !== null ? billingInterval : 'month' };
    })
  );

  /**
   * The interval a change to `planId` bills on: the requested one when the plan is sold
   * on it, else the subscription's, else monthly — mirroring the backend's fallback.
   */
  function changeIntervalFor(planId: string | null): BillingInterval {
    const catalog = subscriptionStore.plans.find((p) => p.id === planId);
    for (const interval of [requestedInterval, billingInterval as BillingInterval]) {
      if (interval === 'month') return 'month';
      if (interval === 'year' && catalog && planPriceFor(catalog, 'year') !== null) return 'year';
    }
    return 'month';
  }

  let selectedQuote = $derived.by(() => {
    if (!selectedNewPlan) return { price: undefined, interval: 'month' as BillingInterval };
    const interval = changeIntervalFor(selectedNewPlan);
    const catalog = subscriptionStore.plans.find((p) => p.id === selectedNewPlan);
    const known = KNOWN_PLANS.find((p) => p.id === selectedNewPlan);
    const price = catalog ? planPriceFor(catalog, interval) : null;
    return price !== null
      ? { price, interval }
      : { price: known?.price, interval: 'month' as BillingInterval };
  });

  // Snapshots of localStorage-hydrated data.
  // These are set during onMount and used by $effect guards to protect
  // against concurrent API calls (e.g., from app layout's initialize())
  // that might wipe the store data after onMount completes.
  let hydratedSubscription = $state<typeof subscriptionStore.currentSubscription>(null);
  let hydratedPlans = $state<typeof subscriptionStore.plans | null>(null);
  let hydratedBillingHistory = $state<typeof subscriptionStore.billingHistory | null>(null);

  // Reactive guard: restore subscription data if a concurrent API call wipes it
  // or overwrites critical fields (e.g., cancelAtPeriodEnd, planId).
  // The app layout's subscriptionStore.initialize() can call fetchStatus() which
  // either sets currentSubscription to null when the API returns plan:'free' for
  // unknown E2E test users, or overwrites the hydrated data with a version that
  // has incorrect cancelAtPeriodEnd (e.g., fetchStatus only recognizes 'canceled'
  // not 'cancelled') or incorrect planId (e.g., API mock returns 'pro' when
  // localStorage was updated to 'enterprise' after checkout). This $effect fires
  // whenever the store value changes and restores the hydrated data.
  $effect(() => {
    if (hydratedSubscription && !subscriptionStore.currentSubscription) {
      subscriptionStore.currentSubscription = hydratedSubscription;
    }
    // Also protect against fetchStatus() overwriting cancelAtPeriodEnd
    if (hydratedSubscription?.cancelAtPeriodEnd &&
        subscriptionStore.currentSubscription &&
        !subscriptionStore.currentSubscription.cancelAtPeriodEnd) {
      subscriptionStore.currentSubscription = hydratedSubscription;
    }
    // Also protect against fetchStatus() overwriting planId with stale data
    // (e.g., API mock returns 'pro' but localStorage was updated to 'enterprise'
    // after checkout). The hydrated data from localStorage is the source of truth
    // for the billing page since it reflects the user's most recent action.
    if (hydratedSubscription &&
        subscriptionStore.currentSubscription &&
        subscriptionStore.currentSubscription.planId !== hydratedSubscription.planId) {
      subscriptionStore.currentSubscription = hydratedSubscription;
    }
  });

  $effect(() => {
    if (hydratedPlans && subscriptionStore.plans.length === 0) {
      subscriptionStore.plans = hydratedPlans;
    }
  });

  $effect(() => {
    if (hydratedBillingHistory && subscriptionStore.billingHistory.length === 0) {
      subscriptionStore.billingHistory = hydratedBillingHistory;
    }
  });

  onMount(async () => {
    // Hydrate test-mode state from localStorage (no-op in production builds —
    // see testDataHydration.ts). The util both populates the store for
    // immediate render and returns snapshots for the $effect guards above.
    const { snapshots, skipFetch } = hydrateBillingFromTestStorage(subscriptionStore);
    hydratedSubscription = snapshots.subscription;
    hydratedPlans = snapshots.plans;
    hydratedBillingHistory = snapshots.billingHistory;

    // Build list of API calls, skipping any that already have data from
    // localStorage hydration. This avoids setting loading/error states that
    // would temporarily hide the hydrated data (critical for E2E tests
    // where the API is not available).
    const apiCalls: Promise<unknown>[] = [];
    if (!skipFetch.plans) {
      apiCalls.push(subscriptionStore.fetchPlans());
    }
    if (!skipFetch.subscription) {
      apiCalls.push(subscriptionStore.fetchStatus());
    }
    apiCalls.push(subscriptionStore.fetchUsage()); // usage always refreshes
    if (!skipFetch.billingHistory) {
      apiCalls.push(subscriptionStore.fetchBillingHistory());
    }

    // Try to load real data from API (will override localStorage data if successful)
    await Promise.allSettled(apiCalls);

    // S03 (FIND-083): checkout/pricing route here with ?change_plan=<id> when the
    // server answered SUBSCRIPTION_EXISTS — the user already pays for a live
    // subscription, so the plan changes on it instead of through a second checkout.
    const requestedPlan = $page.url.searchParams.get('change_plan')
      || new URLSearchParams(window.location.search).get('change_plan');
    if (requestedPlan) {
      const requestedBilling = $page.url.searchParams.get('billing')
        ?? new URLSearchParams(window.location.search).get('billing');
      const url = new URL(window.location.href);
      url.searchParams.delete('change_plan');
      url.searchParams.delete('billing');
      replaceState(url.toString(), {});
      openPlanChangeFor(requestedPlan, requestedBilling ? billingParamToInterval(requestedBilling) : null);
    }

    // Show success notification if coming from checkout
    if (showSuccessMessage) {
      notifications.add({
        type: 'success',
        title: 'Welcome!',
        message: `You're now subscribed to ${subscriptionStore.currentPlan?.name || 'your new plan'}!`,
        duration: 5000
      });

      // Remove the query param from URL
      const url = new URL(window.location.href);
      url.searchParams.delete('success');
      replaceState(url.toString(), {});
    }
  });

  async function handleRefresh() {
    await subscriptionStore.refresh();
    notifications.add({
      type: 'success',
      title: 'Refreshed',
      message: 'Billing data has been refreshed.',
      duration: 3000
    });
  }

  async function handleCancelSubscription() {
    if (isCanceling) return;
    isCanceling = true;
    try {
      // S11 (FIND-100): the page never invents an outcome. subscriptionStore.cancel
      // owns the one toast either way (success or error) and, on success, the
      // server-confirmed subscription state. A failure leaves the dialog open and
      // the plan card untouched so the user can retry or keep the subscription.
      const result = await subscriptionStore.cancel({
        reason: cancelReason,
        cancelImmediately: false
      });
      if (!result.success) return;

      // Keep the test-hydration snapshot in step with the confirmed state so the
      // $effect guards above do not restore the pre-cancel subscription.
      if (hydratedSubscription) {
        hydratedSubscription = subscriptionStore.currentSubscription;
      }
      showCancelDialog = false;
      cancelReason = '';
    } finally {
      isCanceling = false;
    }
  }

  async function handleReactivate() {
    // Reactivation = clear the pending end-of-period cancellation. This is the
    // canonical PUT /update endpoint (the dedicated /reactivate path never existed).
    // No optimistic mutation: update the UI only from the server's response so a
    // failure can never look like success.
    try {
      const r = await apiService.put<SubscriptionResult>('/api/subscription/update', { cancelAtPeriodEnd: false });
      if (!r.success || !r.data?.success) {
        notifications.add({
          type: 'error',
          title: 'Reactivation Failed',
          message: r.data?.errorMessage || r.error || 'Failed to reactivate subscription. Please try again.',
          duration: 6000
        });
        return;
      }
      await subscriptionStore.fetchStatus();
      hydratedSubscription = subscriptionStore.currentSubscription;
      notifications.add({
        type: 'success',
        title: 'Subscription Reactivated',
        message: 'Your subscription will continue and will no longer be cancelled.',
        duration: 5000
      });
    } catch (e) {
      notifications.add({
        type: 'error',
        title: 'Reactivation Failed',
        message: e instanceof Error ? e.message : 'Failed to reactivate subscription. Please try again.',
        duration: 6000
      });
    }
  }

  /**
   * S10 (FIND-103): mirrors the server's rule (SubscriptionPlanCatalog.IsDowngrade) — a
   * lower tier is a downgrade; on the same tier, annual → monthly is. A downgrade waits
   * for the end of the paid period; an upgrade applies now.
   */
  function isDowngrade(planId: string, interval: BillingInterval | null = null): boolean {
    const currentTier = tierOf(subscriptionStore.currentSubscription?.planId || 'free');
    const newTier = tierOf(planId);
    if (newTier !== currentTier) return newTier < currentTier;
    return billingInterval === 'year' && interval === 'month';
  }

  /**
   * A plan's tier: its monthly catalog price (the server's catalog orders its tiers by
   * price — Free < Basic < Pro < Enterprise), else the page's built-in list; -1 unknown.
   */
  function tierOf(planId: string): number {
    const catalog = subscriptionStore.plans.find(p => p.id === planId);
    if (catalog) return catalog.price;
    return KNOWN_PLANS.find(p => p.id === planId)?.price ?? -1;
  }

  function planName(planId: string | null | undefined): string {
    if (!planId) return 'your plan';
    return subscriptionStore.plans.find(p => p.id === planId)?.name
      || KNOWN_PLANS.find(p => p.id === planId)?.name
      || planId.charAt(0).toUpperCase() + planId.slice(1);
  }

  function longDate(value: string | null | undefined): string | null {
    if (!value) return null;
    const date = new Date(value);
    return Number.isNaN(date.getTime())
      ? null
      : date.toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' });
  }

  /** Opens the confirm step for a plan the server says must change on the live subscription. */
  function openPlanChangeFor(planId: string, interval: BillingInterval | null = null) {
    // A plan the server's catalog sells (e.g. Basic) counts, not only the page's built-in list.
    const known = tierOf(planId) >= 0;
    requestedInterval = interval;
    const samePlan = planId === subscriptionStore.currentSubscription?.planId;
    // Same plan on another interval (Pro monthly -> Pro annual) is still a change.
    const intervalChange = samePlan && interval !== null && changeIntervalFor(planId) !== billingInterval;
    if (!known || (samePlan && !intervalChange)) {
      requestedInterval = null;
      showChangePlanDialog = true;
      return;
    }
    selectedNewPlan = planId;
    if (intervalChange) {
      // Annual -> monthly on the same plan waits for the paid year to end (S10).
      if (isDowngrade(planId, changeIntervalFor(planId))) {
        showDowngradeDialog = true;
      } else {
        showUpgradeDialog = true;
      }
      return;
    }
    if (isDowngrade(planId)) {
      showDowngradeDialog = true;
    } else {
      showUpgradeDialog = true;
    }
  }

  async function handleChangePlan(planId: string) {
    selectedNewPlan = planId;
    requestedInterval = null;

    if (isDowngrade(planId)) {
      showDowngradeDialog = true;
      showChangePlanDialog = false;
      return;
    }

    // Upgrade. A user with no paid subscription goes through Stripe Checkout; one who
    // already pays is answered SUBSCRIPTION_EXISTS (S03) and changes plan on the
    // existing subscription instead — a second checkout would bill twice.
    showChangePlanDialog = false;
    const result = await subscriptionStore.createCheckoutSession(planId);
    if (result.success && result.url) {
      window.location.href = result.url;
      return;
    }
    if (result.code === SUBSCRIPTION_EXISTS) {
      showUpgradeDialog = true;
      return;
    }
    // Stripe unavailable: the checkout page renders its own summary / error state.
    window.location.href = `/checkout?plan=${planId}`;
  }

  /**
   * Plan change goes through the canonical PUT /update endpoint (NewPlanId). An upgrade
   * swaps the price on the user's existing Stripe subscription now; a downgrade is
   * scheduled for the end of the paid period (S10) and the server answers with the
   * pending plan and date. No optimistic mutation — reflect only what the server confirms.
   */
  async function applyPlanChange(planId: string, kind: 'upgrade' | 'downgrade') {
    const newPlanName = planName(planId);
    const failureTitle = kind === 'downgrade' ? 'Downgrade Failed' : 'Plan Change Failed';
    isChangingPlan = true;
    try {
      // S05 review: a pricing/checkout hand-off carries its interval; without one the
      // backend keeps the subscription's interval (falling back to monthly for a plan
      // not sold on it, e.g. Free). Only an interval the plan is sold on is sent.
      const body: { newPlanId: string; annualBilling?: boolean } = { newPlanId: planId };
      if (requestedInterval) body.annualBilling = changeIntervalFor(planId) === 'year';
      const r = await apiService.put<SubscriptionResult>('/api/subscription/update', body);
      if (!r.success || !r.data?.success) {
        notifications.add({
          type: 'error',
          title: failureTitle,
          message: r.data?.errorMessage || r.error || 'Failed to change plan. Please try again.',
          duration: 6000
        });
        return;
      }
      await subscriptionStore.fetchStatus();
      hydratedSubscription = subscriptionStore.currentSubscription;
      const current = subscriptionStore.currentSubscription;
      // S10 (FIND-103): the server decides. A scheduled downgrade comes back as a pending
      // plan and date — name them, and the plan kept until then; otherwise the change
      // applied now.
      const pendingDate = current?.pendingPlanId ? longDate(current.pendingChangeAt) : null;
      if (pendingDate) {
        notifications.add({
          type: 'success',
          title: 'Downgrade Scheduled',
          message: `Your plan changes to ${planName(current?.pendingPlanId)} on ${pendingDate}. You keep ${planName(current?.planId)} until then.`,
          duration: 6000
        });
      } else {
        notifications.add({
          type: 'success',
          title: 'Plan Changed',
          message: kind === 'downgrade'
            ? `Your plan will change to ${newPlanName} at the end of your billing period.`
            : `You're now on the ${newPlanName} plan. The prorated difference has been invoiced.`,
          duration: 5000
        });
      }
    } catch (e) {
      notifications.add({
        type: 'error',
        title: failureTitle,
        message: e instanceof Error ? e.message : 'Failed to change plan. Please try again.',
        duration: 6000
      });
    } finally {
      isChangingPlan = false;
      requestedInterval = null;
    }
  }

  /** S10: keeps the current plan — the pending downgrade is undone (PUT /update with the current plan). */
  async function handleKeepCurrentPlan() {
    const current = subscriptionStore.currentSubscription;
    if (!current?.pendingPlanId) return;
    isChangingPlan = true;
    try {
      const r = await apiService.put<SubscriptionResult>('/api/subscription/update', { newPlanId: current.planId });
      if (!r.success || !r.data?.success) {
        notifications.add({
          type: 'error',
          title: 'Could Not Keep Plan',
          message: r.data?.errorMessage || r.error || 'Failed to cancel the scheduled change. Please try again.',
          duration: 6000
        });
        return;
      }
      await subscriptionStore.fetchStatus();
      hydratedSubscription = subscriptionStore.currentSubscription;
      notifications.add({
        type: 'success',
        title: 'Plan Kept',
        message: `You stay on the ${planName(current.planId)} plan. The change to ${planName(current.pendingPlanId)} is canceled.`,
        duration: 5000
      });
    } catch (e) {
      notifications.add({
        type: 'error',
        title: 'Could Not Keep Plan',
        message: e instanceof Error ? e.message : 'Failed to cancel the scheduled change. Please try again.',
        duration: 6000
      });
    } finally {
      isChangingPlan = false;
    }
  }

  async function confirmDowngrade() {
    const planId = selectedNewPlan;
    showDowngradeDialog = false;
    selectedNewPlan = null;
    if (!planId) return;
    await applyPlanChange(planId, 'downgrade');
  }

  async function confirmUpgrade() {
    const planId = selectedNewPlan;
    showUpgradeDialog = false;
    selectedNewPlan = null;
    if (!planId) return;
    await applyPlanChange(planId, 'upgrade');
  }

  // S09 (FIND-102, FIND-022): cards are managed on the Stripe-hosted Customer Portal. The
  // page renders no card inputs of its own; the button asks the server for a portal session
  // and the browser leaves for Stripe, which sends it back here.
  let portalError = $state<{ code?: string; message: string } | null>(null);
  let paymentOwed = $derived(Boolean(subscriptionStore.pastDue));
  // S12 (FIND-105): an admin-granted plan has no Stripe subscription — the card, the
  // prorated note and Cancel do not apply (the server refuses them with 409 COMPLIMENTARY_PLAN).
  let complimentary = $derived(subscriptionStore.currentSubscription?.complimentary === true);

  async function handleOpenBillingPortal() {
    if (subscriptionStore.loading.portal) return;
    portalError = null;
    const result = await subscriptionStore.openBillingPortal();
    if (result.success) return;
    portalError = {
      code: result.code,
      message:
        result.code === NO_BILLING_ACCOUNT
          ? "You don't have a billing account yet. Choose a paid plan to add a payment method."
          : result.code === BILLING_UNAVAILABLE
            ? 'Billing is unavailable right now, so payment methods cannot be changed. Nothing has been charged.'
            : result.error || "We couldn't open the secure billing portal. Please try again shortly."
    };
  }

  let invoices = $derived(subscriptionStore.billingHistory);
  let downloadingInvoiceId = $state<string | null>(null);

  /**
   * Download an invoice PDF via the authenticated backend proxy at
   * /api/billing/invoices/{invoiceId}/pdf. Streams the PDF from Stripe
   * server-side so the user-agent never sees the raw Stripe URL.
   */
  async function handleDownloadInvoicePdf(invoiceId: string): Promise<void> {
    downloadingInvoiceId = invoiceId;
    try {
      const response = await apiService.downloadFile(
        `/api/billing/invoices/${encodeURIComponent(invoiceId)}/pdf`
      );

      if (!response.success || !response.data) {
        notifications.add({
          type: 'error',
          title: 'Download Failed',
          message: response.error || 'Could not download invoice PDF.',
          duration: 5000
        });
        return;
      }

      const objectUrl = URL.createObjectURL(response.data);
      const anchor = document.createElement('a');
      anchor.href = objectUrl;
      anchor.download = `invoice-${invoiceId}.pdf`;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(objectUrl);
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Download Failed',
        message: err instanceof Error ? err.message : 'Could not download invoice PDF.',
        duration: 5000
      });
    } finally {
      downloadingInvoiceId = null;
    }
  }
</script>

<svelte:head>
  <title>Billing — SailNexus</title>
</svelte:head>

<div class="container-content py-8" data-testid="subscription-management-page">
  <!-- Header -->
  <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 mb-8">
    <div>
      <h1 class="text-3xl font-bold">Billing & Subscription</h1>
      <p class="text-muted-foreground">Manage your subscription, usage, and payment methods</p>
    </div>
    <Button variant="outline" onclick={handleRefresh}>
      <RefreshCw class="w-4 h-4 mr-2" />
      Refresh
    </Button>
  </div>

  {#if showSuccessMessage}
    <Alert.Root class="mb-6 border-green-500 bg-green-500/10" data-testid="success-message">
      <Check class="h-4 w-4 text-green-600" />
      <Alert.Title class="text-green-600">Subscription Active!</Alert.Title>
      <Alert.Description>
        Thank you for subscribing! Your new features are now available.
      </Alert.Description>
    </Alert.Root>
  {/if}

  {#if subscriptionStore.errors.subscription}
    <Alert.Root variant="destructive" class="mb-6" data-testid="error-message">
      <AlertCircle class="h-4 w-4" />
      <Alert.Title>Error</Alert.Title>
      <Alert.Description>
        {subscriptionStore.errors.subscription}
      </Alert.Description>
    </Alert.Root>
  {/if}

  {#if subscriptionStore.currentSubscription && subscriptionStore.currentSubscription.planId !== 'free' && subscriptionStore.currentSubscription.isActive && !complimentary}
    <div class="text-sm text-muted-foreground bg-muted/50 rounded-lg p-3 space-y-1 mb-6" data-testid="prorated-info">
      <p class="font-medium">Prorated billing applied</p>
      <p>Your billing is prorated for the current period. Any credit from a previous plan has been applied to this subscription.</p>
    </div>
  {/if}

  <div class="grid gap-6 lg:grid-cols-3">
    <!-- Main Content (Left 2 columns) -->
    <div class="lg:col-span-2 space-y-6">
      <!-- Current Plan -->
      <CurrentPlanCard
        onChangePlan={() => showChangePlanDialog = true}
        onReactivate={handleReactivate}
        onKeepPlan={handleKeepCurrentPlan}
        pendingPlanName={planName(subscriptionStore.currentSubscription?.pendingPlanId)}
        keepingPlan={isChangingPlan}
      />

      <!-- Usage -->
      <UsageProgressBar />

      <!-- Billing History -->
      <InvoiceTable />

      <!-- Invoice PDF Downloads (proxied via backend, never exposes raw Stripe URL) -->
      {#if invoices.length > 0}
        <InvoicePdfDownloads {invoices} {downloadingInvoiceId} onDownload={handleDownloadInvoicePdf} />
      {/if}
    </div>

    <!-- Sidebar (Right column) -->
    <div class="space-y-6">
      <!-- Payment Method -->
      <Card.Root id="payment-method" class="scroll-mt-20" data-testid="payment-method">
        <Card.Header class="flex flex-row items-center justify-between space-y-0 pb-2">
          <div class="flex items-center gap-2">
            <CreditCard class="w-5 h-5 text-muted-foreground" />
            <Card.Title class="text-lg">Payment Method</Card.Title>
          </div>
        </Card.Header>
        <Card.Content class="space-y-3">
          {#if complimentary}
          <p class="text-sm text-muted-foreground" data-testid="payment-method-complimentary-note">
            Your plan is complimentary, so there is no card on file and nothing to manage here.
          </p>
          {:else}
          <p class="text-sm text-muted-foreground" data-testid="payment-method-portal-note">
            {#if paymentOwed}
              Your last payment failed. Update your card on Stripe's secure page and we'll retry the charge.
            {:else}
              Your cards and invoices are managed on Stripe's secure billing page. Card details never pass through SailNexus.
            {/if}
          </p>
          {#if portalError}
            <Alert.Root variant={portalError.code === NO_BILLING_ACCOUNT ? 'default' : 'destructive'} data-testid="billing-portal-error">
              <AlertCircle class="h-4 w-4" />
              <Alert.Description>{portalError.message}</Alert.Description>
            </Alert.Root>
          {/if}
          {/if}
        </Card.Content>
        {#if !complimentary}
        <Card.Footer>
          <Button
            variant={paymentOwed ? 'default' : 'outline'}
            size="sm"
            class="w-full"
            onclick={handleOpenBillingPortal}
            disabled={subscriptionStore.loading.portal}
            aria-busy={subscriptionStore.loading.portal}
            data-testid="manage-billing-portal"
          >
            {#if subscriptionStore.loading.portal}
              <Loader2 class="w-4 h-4 mr-2 animate-spin" />
              Opening Stripe…
            {:else}
              <ExternalLink class="w-4 h-4 mr-2" />
              {paymentOwed ? 'Update card on Stripe' : 'Manage payment methods'}
            {/if}
          </Button>
        </Card.Footer>
        {/if}
      </Card.Root>

      <!-- Quick Actions -->
      <Card.Root>
        <Card.Header>
          <Card.Title class="text-lg">Quick Actions</Card.Title>
        </Card.Header>
        <Card.Content class="space-y-2">
          <Button variant="outline" class="w-full justify-start" onclick={() => window.location.href = '/pricing'}>
            View Available Plans
          </Button>

          {#if subscriptionStore.currentSubscription && !subscriptionStore.isCanceling && !complimentary}
            <Button
              variant="outline"
              class="w-full justify-start text-destructive hover:text-destructive"
              onclick={() => showCancelDialog = true}
              data-testid="cancel-subscription"
            >
              <X class="w-4 h-4 mr-2" />
              Cancel Subscription
            </Button>
          {/if}
        </Card.Content>
      </Card.Root>

      <!-- Help Card -->
      <Card.Root>
        <Card.Header>
          <Card.Title class="text-lg">Need Help?</Card.Title>
        </Card.Header>
        <Card.Content class="text-sm text-muted-foreground space-y-2">
          <p>Have questions about your subscription or billing?</p>
          <p>Contact us at <a href="mailto:support@sailnexus.com" class="text-primary hover:underline">support@sailnexus.com</a></p>
        </Card.Content>
      </Card.Root>
    </div>
  </div>
</div>

<CancelSubscriptionDialog
  bind:open={showCancelDialog}
  bind:cancelReason
  {isCanceling}
  onAcceptOffer={() => { showCancelDialog = false; }}
  onConfirm={handleCancelSubscription}
/>

<ChangePlanDialog
  bind:open={showChangePlanDialog}
  plans={planOptions}
  currentPlanId={subscriptionStore.currentSubscription?.planId}
  onSelectPlan={handleChangePlan}
/>

<DowngradeDialog
  bind:open={showDowngradeDialog}
  currentPlanId={subscriptionStore.currentSubscription?.planId}
  periodEnd={subscriptionStore.currentSubscription?.currentPeriodEnd}
  onCancel={() => { showDowngradeDialog = false; selectedNewPlan = null; requestedInterval = null; }}
  onConfirm={confirmDowngrade}
/>

<UpgradeDialog
  bind:open={showUpgradeDialog}
  currentPlanName={subscriptionStore.currentSubscription?.planId ? planName(subscriptionStore.currentSubscription.planId) : 'current'}
  newPlanName={selectedNewPlan ? planName(selectedNewPlan) : ''}
  newPlanPrice={selectedQuote.price}
  newPlanInterval={selectedQuote.interval}
  isSubmitting={isChangingPlan}
  onCancel={() => { showUpgradeDialog = false; selectedNewPlan = null; requestedInterval = null; }}
  onConfirm={confirmUpgrade}
/>

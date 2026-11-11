<script lang="ts">
  import { CreditCard, Calendar, ArrowUpRight, AlertTriangle } from '@lucide/svelte';
  import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
  import { goto } from '$app/navigation';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { formatPrice } from '$lib/types/subscription';

  // S05 (FIND-082): a paying subscriber sees what their subscription is billed —
  // its amount per its interval (e.g. $290/year) — not the catalog's monthly price.

  interface Props {
    onChangePlan?: () => void;
    onReactivate?: () => void;
    /** S10: undo a downgrade scheduled for the period end. */
    onKeepPlan?: () => void;
    /** S10: display name of the plan a scheduled downgrade moves to. */
    pendingPlanName?: string;
    keepingPlan?: boolean;
  }

  let { onChangePlan, onReactivate, onKeepPlan, pendingPlanName, keepingPlan = false }: Props = $props();

  let plan = $derived(subscriptionStore.currentPlan);
  let subscription = $derived(subscriptionStore.currentSubscription);
  let daysUntilRenewal = $derived(subscriptionStore.daysUntilRenewal);
  // S12 (FIND-105): an admin-granted plan is complimentary — nothing is billed, and there is
  // no Stripe subscription to change or cancel. It is shown as such, without Stripe actions.
  let complimentary = $derived(subscription?.complimentary === true);

  function handleChangePlan() {
    if (onChangePlan) {
      onChangePlan();
    } else {
      goto('/pricing');
    }
  }

  function handleReactivate() {
    if (onReactivate) {
      onReactivate();
    } else {
      goto('/pricing');
    }
  }

  // Subscription status → badge color. Single source of truth keeps the
  // status palette consistent across CurrentPlanCard and any future surface
  // that needs to render a subscription state.
  const STATUS_COLORS: Record<string, string> = {
    active: 'bg-green-500/10 text-green-600 border-green-500',
    trialing: 'bg-blue-500/10 text-blue-600 border-blue-500',
    past_due: 'bg-yellow-500/10 text-yellow-600 border-yellow-500',
    canceled: 'bg-red-500/10 text-red-600 border-red-500',
    cancelling: 'bg-orange-500/10 text-orange-600 border-orange-500'
  };
  const DEFAULT_STATUS_COLOR = 'bg-muted text-muted-foreground';

  function getStatusColor(status: string): string {
    return STATUS_COLORS[status] ?? DEFAULT_STATUS_COLOR;
  }

  const formatDate = (dateString: string | undefined) => formatDateUtil(dateString, { month: 'long', day: 'numeric', year: 'numeric' });
</script>

<Card.Root data-testid="current-subscription">
  <Card.Header class="flex flex-row items-center justify-between space-y-0 pb-2">
    <div class="flex items-center gap-2">
      <CreditCard class="w-5 h-5 text-muted-foreground" />
      <Card.Title class="text-xl">Current Plan</Card.Title>
    </div>
    {#if subscription && complimentary}
      <Badge variant="outline" class="bg-purple-500/10 text-purple-600 border-purple-500" data-testid="subscription-status">
        Complimentary
      </Badge>
    {:else if subscription}
      <Badge variant="outline" class={getStatusColor(subscription.status)} data-testid="subscription-status">
        {subscription.status === 'trialing' ? 'Trial' : subscription.status.charAt(0).toUpperCase() + subscription.status.slice(1)}
      </Badge>
    {:else}
      <Badge variant="outline" data-testid="subscription-status">Free</Badge>
    {/if}
  </Card.Header>

  <Card.Content class="space-y-4">
    <!-- Plan Info -->
    <div class="flex items-center justify-between">
      <div>
        <h3 class="text-2xl font-bold" data-testid="current-plan-name">{plan?.name || 'Free'}</h3>
        <p class="text-sm text-muted-foreground">{plan?.description || 'Basic features'}</p>
      </div>
      {#if complimentary}
        <div class="text-right">
          <span class="text-3xl font-bold" data-testid="current-plan-price">$0</span>
          <span class="text-muted-foreground" data-testid="billing-period">complimentary</span>
        </div>
      {:else if subscription && subscription.amount > 0}
        <div class="text-right">
          <span class="text-3xl font-bold" data-testid="current-plan-price">{formatPrice(subscription.amount, subscription.currency || plan?.currency)}</span>
          <span class="text-muted-foreground" data-testid="billing-period">/{subscription.interval ?? plan?.interval ?? 'month'}</span>
        </div>
      {:else if plan && plan.price > 0}
        <div class="text-right">
          <span class="text-3xl font-bold" data-testid="current-plan-price">{formatPrice(plan.price, plan.currency)}</span>
          <span class="text-muted-foreground" data-testid="billing-period">/{plan.interval}</span>
        </div>
      {:else}
        <span class="text-3xl font-bold" data-testid="current-plan-price">$0</span>
      {/if}
    </div>

    <!-- Plan Features -->
    {#if plan?.features && plan.features.length > 0}
      <ul data-testid="plan-features" class="space-y-1 text-sm text-muted-foreground">
        {#each plan.features as feature}
          <li class="flex items-center gap-2">
            <span class="text-green-500">✓</span>
            {feature}
          </li>
        {/each}
      </ul>
    {/if}

    <!-- Billing Info -->
    {#if subscription && complimentary}
      <div class="bg-muted/50 rounded-lg p-4 space-y-3" data-testid="complimentary-plan-note">
        <p class="text-sm">
          Your {plan?.name || 'plan'} plan is complimentary. Nothing is billed, and there is no payment method to manage.
        </p>
        <div class="flex items-center justify-between text-sm">
          <span class="text-muted-foreground flex items-center gap-2">
            <Calendar class="w-4 h-4" />
            Current period ends
          </span>
          <span class="font-medium">{formatDate(subscription.currentPeriodEnd)}</span>
        </div>
        <p class="text-xs text-muted-foreground">To change it, contact support. You can also choose a paid plan at any time.</p>
      </div>
    {:else if subscription}
      <div class="bg-muted/50 rounded-lg p-4 space-y-3">
        <div class="flex items-center justify-between text-sm">
          <span class="text-muted-foreground flex items-center gap-2">
            <Calendar class="w-4 h-4" />
            {subscription.cancelAtPeriodEnd ? 'Ends on' : 'Renews on'}
          </span>
          <span class="font-medium">{formatDate(subscription.currentPeriodEnd)}</span>
        </div>

        {#if daysUntilRenewal > 0 && daysUntilRenewal <= 7}
          <div class="flex items-center gap-2 text-sm text-yellow-600">
            <AlertTriangle class="w-4 h-4" />
            <span>Renewal in {daysUntilRenewal} {daysUntilRenewal === 1 ? 'day' : 'days'}</span>
          </div>
        {/if}

        {#if subscription.pendingPlanId && !subscription.cancelAtPeriodEnd}
          <!-- S10 (FIND-103): a downgrade waits for the end of the paid period. -->
          <div class="flex flex-col gap-2 text-sm sm:flex-row sm:items-center sm:justify-between" data-testid="pending-plan-change">
            <span class="flex items-center gap-2 text-amber-700 dark:text-amber-300">
              <Calendar class="w-4 h-4" />
              <span>
                Changes to <strong>{pendingPlanName || subscription.pendingPlanId}</strong>{subscription.pendingInterval === 'year' ? ' (billed yearly)' : ''}
                on {formatDate(subscription.pendingChangeAt ?? subscription.currentPeriodEnd)}. You keep {plan?.name || 'your plan'} until then.
              </span>
            </span>
            {#if onKeepPlan}
              <Button variant="outline" size="sm" onclick={onKeepPlan} disabled={keepingPlan} data-testid="keep-plan-button">
                Keep {plan?.name || 'current plan'}
              </Button>
            {/if}
          </div>
        {/if}

        {#if subscription.cancelAtPeriodEnd}
          <div class="flex items-center gap-2 text-sm text-destructive">
            <AlertTriangle class="w-4 h-4" />
            <span>Your subscription will end on {formatDate(subscription.currentPeriodEnd)}</span>
          </div>
        {/if}

        {#if subscription.trialEnd && new Date(subscription.trialEnd) > new Date()}
          <div class="flex items-center gap-2 text-sm text-blue-600">
            <span>Trial ends: {formatDate(subscription.trialEnd)}</span>
          </div>
        {/if}
      </div>
    {/if}
  </Card.Content>

  <Card.Footer class="flex flex-col sm:flex-row gap-2">
    {#if complimentary}
      <Button variant="outline" class="flex-1" onclick={() => goto('/pricing')} data-testid="view-paid-plans-button">
        <ArrowUpRight class="w-4 h-4 mr-2" />
        View paid plans
      </Button>
    {:else if !subscription || plan?.id === 'free'}
      <Button class="flex-1" onclick={handleChangePlan} data-testid="change-plan-button">
        <ArrowUpRight class="w-4 h-4 mr-2" />
        Upgrade Plan
      </Button>
    {:else if subscription.cancelAtPeriodEnd}
      <Button variant="outline" class="flex-1" onclick={handleReactivate} data-testid="reactivate-button">
        Reactivate Subscription
      </Button>
    {:else}
      <Button variant="outline" class="flex-1" onclick={handleChangePlan} data-testid="change-plan-button">
        Change Plan
      </Button>
    {/if}
  </Card.Footer>
</Card.Root>

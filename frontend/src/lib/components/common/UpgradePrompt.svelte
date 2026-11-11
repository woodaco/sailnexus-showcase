<script lang="ts">
  /**
   * Modal component shown when a user hits their subscription limit.
   * Displays current usage vs limit and suggests upgrading.
   */
  import { goto } from '$app/navigation';
  import { AlertTriangle, ArrowUpRight } from '@lucide/svelte';
  import * as Dialog from '$lib/components/ui/dialog';
  import { Button } from '$lib/components/ui/button';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { formatLimit, isUnlimited } from '$lib/types/subscription';

  // Bind to the store's limitError state
  let open = $derived(subscriptionStore.limitError.visible);
  let feature = $derived(subscriptionStore.limitError.feature);
  let currentUsage = $derived(subscriptionStore.limitError.currentUsage);
  let limit = $derived(subscriptionStore.limitError.limit);
  let suggestedPlan = $derived(subscriptionStore.limitError.suggestedPlan);
  let suggestedPlanName = $derived(subscriptionStore.limitError.suggestedPlanName);

  // Feature display names - matches backend feature identifiers
  const featureNames: Record<string, string> = {
    // Numeric limits
    alerts: 'Price Alerts',
    favorites: 'Saved Favorites',
    saved_searches: 'Saved Searches',
    // Feature flags
    ai_features: 'AI-Powered Features',
    sms: 'SMS Notifications',
    export_csv: 'CSV Export',
    export_full: 'Excel/PDF Export',
    scrapers: 'Custom Scrapers',
    api_access: 'API Access'
  };

  let featureDisplayName = $derived(featureNames[feature] || feature);

  function handleUpgrade() {
    subscriptionStore.dismissLimitError();
    goto('/pricing');
  }

  function handleClose() {
    subscriptionStore.dismissLimitError();
  }

  function handleOpenChange(isOpen: boolean) {
    if (!isOpen) {
      subscriptionStore.dismissLimitError();
    }
  }
</script>

<Dialog.Root {open} onOpenChange={handleOpenChange}>
  <Dialog.Content class="sm:max-w-md" data-testid="upgrade-prompt-dialog">
    <Dialog.Header>
      <div class="flex items-center gap-3">
        <div class="w-10 h-10 rounded-full bg-yellow-500/10 text-yellow-600 flex items-center justify-center">
          <AlertTriangle class="w-5 h-5" />
        </div>
        <div>
          <Dialog.Title>Limit Reached</Dialog.Title>
          <Dialog.Description>
            You've reached your {featureDisplayName} limit
          </Dialog.Description>
        </div>
      </div>
    </Dialog.Header>

    <div class="py-6">
      <!-- Usage Display -->
      <div class="bg-muted/50 rounded-lg p-4 mb-4">
        <div class="flex items-center justify-between mb-2">
          <span class="text-sm text-muted-foreground">{featureDisplayName} Used</span>
          <span class="font-semibold">
            {currentUsage} / {isUnlimited(limit) ? 'Unlimited' : formatLimit(limit)}
          </span>
        </div>
        <div class="h-2 bg-muted rounded-full overflow-hidden">
          <div class="h-full bg-yellow-500 rounded-full w-full"></div>
        </div>
      </div>

      <!-- Upgrade Message -->
      <div class="space-y-3">
        <p class="text-sm text-muted-foreground">
          Your current plan allows {formatLimit(limit)} {featureDisplayName.toLowerCase()}.
          Upgrade to <span class="font-semibold text-foreground">{suggestedPlanName}</span> for
          {#if suggestedPlan === 'pro' || suggestedPlan === 'enterprise'}
            <span class="font-semibold text-green-600">unlimited</span>
          {:else}
            more
          {/if}
          {featureDisplayName.toLowerCase()}.
        </p>

        <div class="flex items-center gap-2 text-sm">
          <span class="text-muted-foreground">Upgrade includes:</span>
        </div>
        <ul class="text-sm space-y-1 text-muted-foreground">
          {#if suggestedPlan === 'basic'}
            <li class="hover:translate-x-1 transition-transform duration-200">- Unlimited favorites</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- 10 price alerts</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- 5 saved searches</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- CSV export</li>
          {:else if suggestedPlan === 'pro'}
            <li class="hover:translate-x-1 transition-transform duration-200">- AI-powered recommendations</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- Market intelligence & insights</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- SMS notifications</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- Unlimited alerts & searches</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- Excel/PDF export</li>
          {:else if suggestedPlan === 'enterprise'}
            <li class="hover:translate-x-1 transition-transform duration-200">- Everything in Pro</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- Custom scrapers</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- API access</li>
            <li class="hover:translate-x-1 transition-transform duration-200">- Priority support</li>
          {/if}
        </ul>
      </div>
    </div>

    <Dialog.Footer class="flex-col sm:flex-row gap-2">
      <Button variant="outline" onclick={handleClose} class="active:scale-[0.97] transition-transform duration-150">
        Maybe Later
      </Button>
      <Button onclick={handleUpgrade} class="active:scale-[0.97] transition-transform duration-150">
        <ArrowUpRight class="w-4 h-4 mr-2" />
        Upgrade to {suggestedPlanName}
      </Button>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>

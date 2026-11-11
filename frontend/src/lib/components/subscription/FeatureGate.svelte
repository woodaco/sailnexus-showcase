<script lang="ts">
  import type { Snippet } from 'svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import LockedFeatureCard from './LockedFeatureCard.svelte';

  interface Props {
    feature: 'ai' | 'sms' | 'export_csv' | 'export_excel' | 'scrapers' | 'api';
    fallback?: 'blur' | 'lock' | 'hide';
    children: Snippet;
  }

  let { feature, fallback = 'lock', children }: Props = $props();

  // Map feature names to usage property names
  const featureAccessMap: Record<string, string> = {
    ai: 'canUseAI',
    sms: 'canUseSMS',
    export_csv: 'canExportCSV',
    export_excel: 'canExportExcelPdf',
    scrapers: 'canCreateScrapers',
    api: 'canAccessAPI'
  };

  let hasAccess = $derived.by(() => {
    const usage = subscriptionStore.usage;
    if (!usage) return false;
    const propName = featureAccessMap[feature];
    return propName ? (usage as unknown as Record<string, unknown>)[propName] === true : false;
  });
</script>

{#if hasAccess}
  {@render children()}
{:else if fallback === 'blur'}
  <div class="relative" data-testid="feature-gate-locked-{feature}">
    <div class="blur-sm pointer-events-none opacity-50">
      {@render children()}
    </div>
    <div class="absolute inset-0 flex items-center justify-center bg-background/50 backdrop-blur-[2px]">
      <LockedFeatureCard {feature} compact />
    </div>
  </div>
{:else if fallback === 'lock'}
  <div data-testid="feature-gate-locked-{feature}">
    <LockedFeatureCard {feature} />
  </div>
{:else}
  <!-- hide: render nothing -->
{/if}

<script lang="ts">
  import { goto } from '$app/navigation';
  import { Lock, Crown, Zap, Rocket } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';

  type Tier = 'basic' | 'pro' | 'enterprise';

  interface Props {
    feature: string;
    compact?: boolean;
  }

  let { feature, compact = false }: Props = $props();

  const capitalize = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

  const featureInfo: Record<string, { name: string; description: string; tier: Tier; icon: typeof Zap }> = {
    ai: {
      name: 'AI Features',
      description: 'AI-powered recommendations, market intelligence, and semantic clustering',
      tier: 'pro',
      icon: Zap
    },
    sms: {
      name: 'SMS Notifications',
      description: 'Get instant SMS alerts when prices drop',
      tier: 'pro',
      icon: Zap
    },
    export_csv: {
      name: 'CSV Export',
      description: 'Export your data to CSV format',
      tier: 'basic',
      icon: Crown
    },
    export_excel: {
      name: 'Excel/PDF Export',
      description: 'Export to Excel and PDF formats',
      tier: 'pro',
      icon: Zap
    },
    scrapers: {
      name: 'Custom Scrapers',
      description: 'Create your own custom boat scrapers',
      tier: 'enterprise',
      icon: Rocket
    },
    api: {
      name: 'API Access',
      description: 'Full API access for integrations',
      tier: 'enterprise',
      icon: Rocket
    }
  };

  let info = $derived(featureInfo[feature] || { name: feature, description: '', tier: 'pro' as Tier, icon: Zap });
  let IconComponent = $derived(info.icon);

  function handleUpgrade() {
    goto(`/checkout?plan=${info.tier}`);
  }
</script>

<Card.Root class="group border-dashed border-purple-200 dark:border-purple-800 hover:shadow-lg hover:-translate-y-1 transition-all duration-300 {compact ? 'max-w-sm' : ''}">
  <Card.Content class="{compact ? 'p-4' : 'p-6'} text-center">
    <div class="w-12 h-12 mx-auto mb-4 rounded-full bg-purple-100 dark:bg-purple-900/30 flex items-center justify-center group-hover:scale-110 transition-transform duration-300">
      <Lock class="w-6 h-6 text-purple-600 dark:text-purple-400" />
    </div>
    <h3 class="font-semibold text-lg mb-2">{info.name}</h3>
    {#if !compact}
      <p class="text-muted-foreground mb-4">{info.description}</p>
    {/if}
    <div class="flex items-center justify-center gap-2 mb-4">
      <IconComponent class="w-4 h-4 text-purple-500" />
      <span class="text-sm font-medium text-purple-600 dark:text-purple-400 capitalize">{info.tier} Plan Required</span>
    </div>
    <Button onclick={handleUpgrade} class="bg-gradient-to-r from-purple-600 to-indigo-600 hover:from-purple-700 hover:to-indigo-700">
      Upgrade to {capitalize(info.tier)}
    </Button>
  </Card.Content>
</Card.Root>

<script lang="ts">
  import * as Card from '$lib/components/ui/card';
  import { Target, Heart, Search, Eye, Settings, Circle, CheckCircle2 } from '@lucide/svelte';
  import { cn } from '$lib/utils';

  interface Props {
    favoritesCount?: number;
    searchesCount?: number;
    viewedCount?: number;
    preferencesSet?: boolean;
    dataPoints?: number;
  }

  let {
    favoritesCount = 0,
    searchesCount = 0,
    viewedCount = 0,
    preferencesSet = false,
    dataPoints
  }: Props = $props();

  const checklist = $derived([
    {
      key: 'favorites',
      label: 'Favorite a few boats',
      hint: 'Tap the heart on listings you like',
      icon: Heart,
      complete: favoritesCount > 0
    },
    {
      key: 'searches',
      label: 'Run a search or two',
      hint: 'Filter by length, price, or location',
      icon: Search,
      complete: searchesCount > 0
    },
    {
      key: 'viewed',
      label: 'Open a few listings',
      hint: 'Detailed views teach the model your taste',
      icon: Eye,
      complete: viewedCount > 0
    },
    {
      key: 'preferences',
      label: 'Set your preferences',
      hint: 'Tell us what you sail for',
      icon: Settings,
      complete: preferencesSet
    }
  ]);
</script>

<Card.Root
  data-testid="personalization-onboarding"
  class="mt-4 bg-gradient-to-r from-purple-50 to-indigo-50 dark:from-purple-950/30 dark:to-indigo-950/30 border-purple-200 dark:border-purple-800"
>
  <Card.Content class="p-4">
    <div class="flex items-start gap-3">
      <Target class="w-5 h-5 mt-0.5 text-purple-600 dark:text-purple-400 flex-shrink-0" />
      <div class="flex-1">
        <h3 class="font-semibold text-purple-700 dark:text-purple-300">
          Personalization just getting started
        </h3>
        <p class="text-sm text-purple-600 dark:text-purple-400 mt-0.5">
          Add a few favorites to make these recommendations yours.
        </p>
        {#if dataPoints !== undefined && dataPoints > 0}
          <p class="text-xs text-muted-foreground mt-1">
            Based on {dataPoints} data point{dataPoints === 1 ? '' : 's'} so far
          </p>
        {/if}

        <ul class="mt-4 grid grid-cols-1 sm:grid-cols-2 gap-2.5">
          {#each checklist as item (item.key)}
            <li
              data-testid="personalization-onboarding-item-{item.key}"
              data-complete={item.complete}
              class={cn(
                'flex items-start gap-2 rounded-md p-2 text-sm transition-colors',
                item.complete
                  ? 'bg-green-50 dark:bg-green-950/30 text-green-800 dark:text-green-200'
                  : 'bg-white/60 dark:bg-neutral-900/40 text-neutral-700 dark:text-neutral-300'
              )}
            >
              {#if item.complete}
                <CheckCircle2 class="w-4 h-4 mt-0.5 text-green-600 dark:text-green-400 flex-shrink-0" />
              {:else}
                <Circle class="w-4 h-4 mt-0.5 text-purple-400 dark:text-purple-500 flex-shrink-0" />
              {/if}
              <div class="flex-1">
                <div class="flex items-center gap-1.5">
                  <item.icon class="w-3.5 h-3.5 opacity-70" />
                  <span class={cn('font-medium', item.complete && 'line-through opacity-80')}>
                    {item.label}
                  </span>
                </div>
                <div class="text-xs text-muted-foreground mt-0.5">
                  {item.hint}
                </div>
              </div>
            </li>
          {/each}
        </ul>
      </div>
    </div>
  </Card.Content>
</Card.Root>

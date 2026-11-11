<script lang="ts">
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import JourneyCommendationCard from './JourneyCommendationCard.svelte';
  import { Award, Trophy } from '@lucide/svelte';
  import { fly } from 'svelte/transition';

  const milestones = $derived(journeyStore.milestones);

  const grouped = $derived.by(() => {
    // Split into earned (sorted by unlock date desc) and locked (sorted by
    // progress percent desc so the nearest unlocks surface first).
    const earned = milestones
      .filter((m) => m.isUnlocked)
      .sort((a, b) => {
        const ta = a.unlockedAt ? new Date(a.unlockedAt).getTime() : 0;
        const tb = b.unlockedAt ? new Date(b.unlockedAt).getTime() : 0;
        return tb - ta;
      });
    const locked = milestones
      .filter((m) => !m.isUnlocked)
      .sort((a, b) => {
        const pa = a.target === 0 ? 0 : a.progress / a.target;
        const pb = b.target === 0 ? 0 : b.progress / b.target;
        return pb - pa;
      });
    return { earned, locked };
  });
</script>

<div
  class="rounded-2xl border border-border/60 dark:border-neutral-700/50
    bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-2 p-4 md:p-5"
  data-testid="journey-commendations-panel"
>
  <div class="flex items-center justify-between mb-4">
    <div class="flex items-center gap-2">
      <div
        class="w-9 h-9 rounded-lg bg-gradient-to-br from-amber-400 to-yellow-500
          text-white flex items-center justify-center shadow-depth-1"
      >
        <Trophy class="w-5 h-5" />
      </div>
      <div>
        <div class="text-[10px] uppercase tracking-[0.15em] text-neutral-600 dark:text-neutral-400 font-semibold">
          Commendations
        </div>
        <h3 class="text-base font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
          {grouped.earned.length} earned <span class="text-neutral-600 dark:text-neutral-400">/ {milestones.length}</span>
        </h3>
      </div>
    </div>
  </div>

  {#if milestones.length === 0}
    <div class="text-center py-8 text-neutral-600 dark:text-neutral-400 text-sm">
      <Award class="w-8 h-8 mx-auto mb-2 opacity-40" />
      Your commendations will appear here as you sail.
    </div>
  {:else}
    <div
      class="space-y-2 max-h-[480px] overflow-y-auto pr-1"
      role="region"
      aria-label="Voyage commendations list"
    >
      {#if grouped.earned.length > 0}
        <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold mb-1">
          Earned
        </div>
        {#each grouped.earned as m, i (m.code)}
          <div in:fly={{ x: -10, duration: 300, delay: i * 30 }}>
            <JourneyCommendationCard milestone={m} />
          </div>
        {/each}
      {/if}

      {#if grouped.locked.length > 0}
        <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold mt-4 mb-1">
          Next to earn
        </div>
        {#each grouped.locked as m, i (m.code)}
          <div in:fly={{ x: -10, duration: 300, delay: (grouped.earned.length + i) * 20 }}>
            <JourneyCommendationCard milestone={m} />
          </div>
        {/each}
      {/if}
    </div>
  {/if}
</div>

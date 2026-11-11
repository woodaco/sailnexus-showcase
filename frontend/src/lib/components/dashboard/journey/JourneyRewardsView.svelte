<script lang="ts">
  /**
   * "Rewards" — the engagement-dashboard tab. Three stacked segments:
   *   1. Commendations (milestone grid by rarity)
   *   2. Progress insights (category mix, activity patterns, captain's log)
   *   3. Atlas — compact rank & recent unlocks card that deep-links to the
   *      dedicated /app/atlas knowledge base & learning hub
   *
   * The Sailing Atlas remains its own top-level tab; this card is the bridge
   * from the Voyage page into it so engagement can flow both directions.
   */

  import { fly } from 'svelte/transition';
  import {
    Trophy,
    Sparkles,
    BarChart3,
    GraduationCap,
    ArrowRight,
    Star,
    BookOpen
  } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import JourneyTrophyRoomView from './JourneyTrophyRoomView.svelte';
  import JourneyInsightsView from './JourneyInsightsView.svelte';

  type RewardsSubtab = 'commendations' | 'insights' | 'atlas';

  let subtab = $state<RewardsSubtab>('commendations');

  const milestones = $derived(journeyStore.milestones);
  const unlockedCount = $derived(milestones.filter((m) => m.isUnlocked).length);
  const totalCount = $derived(milestones.length);

  const atlasProgress = $derived(atlasStore.progress);
  const atlasRankFraction = $derived(atlasStore.rankProgressFraction);

  const subtabs: Array<{ id: RewardsSubtab; label: string; icon: typeof Trophy; accent: string }> = [
    { id: 'commendations', label: 'Commendations', icon: Trophy, accent: 'amber' },
    { id: 'insights', label: 'Insights', icon: BarChart3, accent: 'ocean' },
    { id: 'atlas', label: 'Atlas', icon: GraduationCap, accent: 'sunset' }
  ];

  function openAtlas() {
    goto('/app/atlas');
  }
</script>

<div class="space-y-5" data-testid="journey-rewards-view">
  <!-- Subtab bar -->
  <div
    class="inline-flex items-center gap-1 p-1 rounded-xl
      bg-card/80 dark:bg-neutral-900/60 border border-border/60 dark:border-neutral-700/50
      shadow-depth-1"
    role="tablist"
  >
    {#each subtabs as tab}
      <button
        type="button"
        role="tab"
        aria-selected={subtab === tab.id}
        onclick={() => (subtab = tab.id)}
        class="flex items-center gap-2 px-3 py-1.5 rounded-lg text-xs font-semibold
          transition-colors
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none
          {subtab === tab.id
            ? `bg-gradient-to-r from-${tab.accent}-600 to-${tab.accent}-400 text-white shadow-ocean-lg`
            : 'text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
      >
        <tab.icon class="w-3.5 h-3.5" />
        <span>{tab.label}</span>
      </button>
    {/each}
  </div>

  <!-- Summary chips above subtab content -->
  <div class="grid grid-cols-1 md:grid-cols-3 gap-3">
    <div
      class="rounded-2xl border border-amber-200/60 dark:border-amber-800/40
        bg-gradient-to-br from-amber-50/60 to-yellow-50/40
        dark:from-amber-950/30 dark:to-yellow-950/20 p-4
        flex items-center gap-3"
    >
      <div class="shrink-0 w-10 h-10 rounded-xl bg-gradient-to-br from-amber-400 to-yellow-500 flex items-center justify-center text-white shadow-depth-1">
        <Trophy class="w-5 h-5" />
      </div>
      <div>
        <div class="text-[10px] uppercase tracking-wider text-amber-700 dark:text-amber-300 font-bold">
          Commendations
        </div>
        <div class="text-xl font-bold text-neutral-900 dark:text-white tabular-nums">
          {unlockedCount}<span class="text-sm text-neutral-600 dark:text-neutral-400 font-normal"> / {totalCount}</span>
        </div>
      </div>
    </div>

    <div
      class="rounded-2xl border border-ocean-200/60 dark:border-ocean-800/40
        bg-gradient-to-br from-ocean-50/60 to-aqua-50/40
        dark:from-ocean-950/30 dark:to-aqua-950/20 p-4
        flex items-center gap-3"
    >
      <div class="shrink-0 w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-500 flex items-center justify-center text-white shadow-depth-1">
        <Sparkles class="w-5 h-5" />
      </div>
      <div class="min-w-0">
        <div class="text-[10px] uppercase tracking-wider text-ocean-700 dark:text-ocean-300 font-bold">
          Callouts
        </div>
        <div class="text-xl font-bold text-neutral-900 dark:text-white tabular-nums">
          {journeyStore.callouts.length}
        </div>
      </div>
    </div>

    <button
      type="button"
      onclick={openAtlas}
      class="group rounded-2xl border border-sunset-200/60 dark:border-sunset-800/40
        bg-gradient-to-br from-sunset-50/60 to-amber-50/40
        dark:from-sunset-950/30 dark:to-amber-950/20 p-4
        flex items-center gap-3 text-left hover:shadow-depth-2 transition-all
        focus-visible:ring-2 focus-visible:ring-sunset-400 focus-visible:outline-none"
      aria-label="Open the Sailing Atlas"
    >
      <div class="shrink-0 w-10 h-10 rounded-xl bg-gradient-to-br from-sunset-500 to-amber-500 flex items-center justify-center text-white shadow-depth-1">
        <GraduationCap class="w-5 h-5" />
      </div>
      <div class="flex-1 min-w-0">
        <div class="text-[10px] uppercase tracking-wider text-sunset-700 dark:text-sunset-300 font-bold">
          Atlas rank
        </div>
        <div class="text-sm font-bold text-neutral-900 dark:text-white truncate">
          {atlasProgress.currentRankName}
        </div>
        <div class="flex items-center gap-2 mt-1">
          <div class="flex-1 h-1 rounded-full bg-sunset-900/20 dark:bg-sunset-900/40 overflow-hidden">
            <div
              class="h-full bg-gradient-to-r from-sunset-400 to-amber-300 transition-all duration-500"
              style="width: {Math.round(atlasRankFraction * 100)}%"
            ></div>
          </div>
          <span class="text-[10px] font-mono tabular-nums text-sunset-700 dark:text-sunset-300">
            {atlasProgress.xpTotal.toLocaleString()} XP
          </span>
        </div>
      </div>
      <ArrowRight class="w-4 h-4 text-sunset-500 transition-transform duration-200 group-hover:translate-x-0.5" />
    </button>
  </div>

  <!-- Subtab body -->
  <div in:fly={{ y: 8, duration: 220 }}>
    {#if subtab === 'commendations'}
      <JourneyTrophyRoomView />
    {:else if subtab === 'insights'}
      <JourneyInsightsView />
    {:else if subtab === 'atlas'}
      <div
        class="rounded-2xl border border-sunset-200/60 dark:border-sunset-800/40
          bg-gradient-to-br from-sunset-50/70 to-amber-50/50
          dark:from-sunset-950/30 dark:to-amber-950/20 p-6"
      >
        <div class="flex items-start gap-4 mb-4">
          <div class="shrink-0 w-14 h-14 rounded-2xl bg-gradient-to-br from-sunset-500 to-amber-500 flex items-center justify-center text-white shadow-depth-2">
            <GraduationCap class="w-7 h-7" />
          </div>
          <div class="flex-1 min-w-0">
            <h3 class="text-lg font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
              The Sailing Atlas
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              Your knowledge base, learning hub, and profile progression — the engine behind every badge
              you earn here. Your voyage and your atlas progress share one rank.
            </p>
          </div>
        </div>

        <div class="grid grid-cols-2 md:grid-cols-4 gap-3 mb-5">
          <div class="rounded-xl bg-white/60 dark:bg-neutral-900/60 p-3 border border-sunset-200/40 dark:border-sunset-800/40">
            <div class="text-[9px] uppercase tracking-wider text-sunset-700 dark:text-sunset-300 font-bold mb-0.5">Rank</div>
            <div class="text-base font-bold text-neutral-900 dark:text-white">{atlasProgress.currentRankName}</div>
          </div>
          <div class="rounded-xl bg-white/60 dark:bg-neutral-900/60 p-3 border border-sunset-200/40 dark:border-sunset-800/40">
            <div class="text-[9px] uppercase tracking-wider text-sunset-700 dark:text-sunset-300 font-bold mb-0.5">XP</div>
            <div class="text-base font-bold text-neutral-900 dark:text-white tabular-nums">{atlasProgress.xpTotal.toLocaleString()}</div>
          </div>
          <div class="rounded-xl bg-white/60 dark:bg-neutral-900/60 p-3 border border-sunset-200/40 dark:border-sunset-800/40">
            <div class="text-[9px] uppercase tracking-wider text-sunset-700 dark:text-sunset-300 font-bold mb-0.5">Entries read</div>
            <div class="text-base font-bold text-neutral-900 dark:text-white tabular-nums">
              {atlasProgress.entriesRead}
            </div>
          </div>
          <div class="rounded-xl bg-white/60 dark:bg-neutral-900/60 p-3 border border-sunset-200/40 dark:border-sunset-800/40">
            <div class="text-[9px] uppercase tracking-wider text-sunset-700 dark:text-sunset-300 font-bold mb-0.5">Mastered</div>
            <div class="text-base font-bold text-neutral-900 dark:text-white tabular-nums">
              {atlasProgress.entriesMastered}
            </div>
          </div>
        </div>

        <div class="flex flex-wrap items-center gap-3">
          <button
            type="button"
            onclick={openAtlas}
            class="inline-flex items-center gap-2 px-4 py-2 rounded-xl
              bg-gradient-to-r from-sunset-500 to-amber-500
              hover:from-sunset-600 hover:to-amber-600
              text-white font-semibold text-sm shadow-[0_4px_14px_rgba(251,146,60,0.4)]
              transition-all duration-300 hover:scale-[1.02] active:scale-[0.98]
              focus-visible:ring-2 focus-visible:ring-sunset-400 focus-visible:outline-none"
          >
            <BookOpen class="w-4 h-4" />
            <span>Open the Atlas</span>
            <ArrowRight class="w-4 h-4" />
          </button>
          <a
            href="/app/atlas#codex"
            class="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-semibold
              bg-white/60 dark:bg-neutral-900/60 hover:bg-white dark:hover:bg-neutral-800
              border border-sunset-300/60 dark:border-sunset-700/60
              text-sunset-700 dark:text-sunset-300
              transition-colors"
          >
            <Star class="w-3.5 h-3.5" />
            Browse chapters
          </a>
          <a
            href="/app/atlas#labs"
            class="inline-flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-semibold
              bg-white/60 dark:bg-neutral-900/60 hover:bg-white dark:hover:bg-neutral-800
              border border-sunset-300/60 dark:border-sunset-700/60
              text-sunset-700 dark:text-sunset-300
              transition-colors"
          >
            <Sparkles class="w-3.5 h-3.5" />
            Try an interactive lab
          </a>
        </div>
      </div>
    {/if}
  </div>
</div>

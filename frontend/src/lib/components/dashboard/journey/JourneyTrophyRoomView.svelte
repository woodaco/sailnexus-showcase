<script lang="ts">
  /**
   * Trophy Room — a celebratory full-grid showcase of the user's earned
   * commendations. Unlike the compact sidebar CommendationsPanel which
   * prioritizes density, this view gives each earned trophy breathing room
   * with rarity-tiered visual treatment and celebratory animations.
   *
   * Locked milestones are shown in a muted secondary section below the
   * earned grid so the user sees what's next without the focus being stolen
   * from their accomplishments.
   */

  import { fly, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import { Trophy, Award, Lock, Sparkles } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import type { JourneyMilestone } from '$lib/types/journey';

  type RarityFilter = 'all' | 'common' | 'uncommon' | 'rare' | 'epic' | 'legendary';
  let rarityFilter = $state<RarityFilter>('all');

  const milestonesAll = $derived(journeyStore.milestones);
  const milestones = $derived(
    rarityFilter === 'all'
      ? milestonesAll
      : milestonesAll.filter((m) => m.rarity === rarityFilter)
  );

  const grouped = $derived.by(() => {
    const earned = milestones
      .filter((m) => m.isUnlocked)
      .sort((a, b) => {
        // Sort by rarity (legendary first) then by unlock date desc
        const rarityOrder: Record<string, number> = {
          legendary: 0,
          epic: 1,
          rare: 2,
          uncommon: 3,
          common: 4
        };
        const ra = rarityOrder[a.rarity] ?? 5;
        const rb = rarityOrder[b.rarity] ?? 5;
        if (ra !== rb) return ra - rb;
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

  // Stats are computed against the UNFILTERED milestones list so the header
  // chips always show the user's true totals, regardless of the active
  // rarity filter.
  const stats = $derived.by(() => {
    const byRarity = {
      legendary: milestonesAll.filter((m) => m.rarity === 'legendary' && m.isUnlocked).length,
      epic: milestonesAll.filter((m) => m.rarity === 'epic' && m.isUnlocked).length,
      rare: milestonesAll.filter((m) => m.rarity === 'rare' && m.isUnlocked).length,
      uncommon: milestonesAll.filter((m) => m.rarity === 'uncommon' && m.isUnlocked).length,
      common: milestonesAll.filter((m) => m.rarity === 'common' && m.isUnlocked).length
    };
    const total = milestonesAll.length;
    const earned = milestonesAll.filter((m) => m.isUnlocked).length;
    return {
      byRarity,
      total,
      earned,
      percent: total > 0 ? Math.round((earned / total) * 100) : 0
    };
  });

  const rarityFilterPills: Array<{ id: RarityFilter; label: string; activeClass: string }> = [
    { id: 'all', label: 'All', activeClass: 'bg-neutral-800 dark:bg-neutral-200 text-white dark:text-neutral-900' },
    { id: 'legendary', label: 'Legendary', activeClass: 'bg-gradient-to-r from-amber-500 to-yellow-500 text-white' },
    { id: 'epic', label: 'Epic', activeClass: 'bg-gradient-to-r from-violet-500 to-purple-500 text-white' },
    { id: 'rare', label: 'Rare', activeClass: 'bg-gradient-to-r from-ocean-500 to-aqua-500 text-white' },
    { id: 'uncommon', label: 'Uncommon', activeClass: 'bg-gradient-to-r from-emerald-500 to-teal-500 text-white' },
    { id: 'common', label: 'Common', activeClass: 'bg-neutral-400 dark:bg-neutral-600 text-white' }
  ];

  function rarityTileClass(m: JourneyMilestone): string {
    if (!m.isUnlocked) {
      return 'ring-border/40 dark:ring-neutral-800/60 bg-neutral-50/50 dark:bg-neutral-900/40';
    }
    switch (m.rarity) {
      case 'legendary':
        return 'ring-amber-400 bg-gradient-to-br from-amber-50 via-yellow-50 to-orange-50 dark:from-amber-950/50 dark:via-yellow-950/50 dark:to-orange-950/50 shadow-[0_0_32px_rgba(251,191,36,0.45)]';
      case 'epic':
        return 'ring-violet-400 bg-gradient-to-br from-violet-50 via-purple-50 to-fuchsia-50 dark:from-violet-950/50 dark:via-purple-950/50 dark:to-fuchsia-950/50 shadow-[0_0_24px_rgba(167,139,250,0.4)]';
      case 'rare':
        return 'ring-ocean-400 bg-gradient-to-br from-ocean-50 via-sky-50 to-aqua-50 dark:from-ocean-950/50 dark:via-sky-950/50 dark:to-aqua-950/50 shadow-[0_0_20px_rgba(56,189,248,0.35)]';
      case 'uncommon':
        return 'ring-emerald-400 bg-gradient-to-br from-emerald-50 to-teal-50 dark:from-emerald-950/40 dark:to-teal-950/40 shadow-[0_0_14px_rgba(52,211,153,0.3)]';
      default:
        return 'ring-neutral-300 dark:ring-neutral-700 bg-white dark:bg-neutral-900/70';
    }
  }

  function rarityBadgeClass(rarity: string): string {
    switch (rarity) {
      case 'legendary':
        return 'bg-gradient-to-r from-amber-500 to-yellow-500 text-white';
      case 'epic':
        return 'bg-gradient-to-r from-violet-500 to-purple-500 text-white';
      case 'rare':
        return 'bg-gradient-to-r from-ocean-500 to-aqua-500 text-white';
      case 'uncommon':
        return 'bg-gradient-to-r from-emerald-500 to-teal-500 text-white';
      default:
        return 'bg-neutral-300 dark:bg-neutral-700 text-neutral-800 dark:text-neutral-200';
    }
  }

  function formatUnlockDate(iso: string | null | undefined): string {
    if (!iso) return '';
    return new Date(iso).toLocaleDateString(undefined, {
      month: 'short',
      day: 'numeric',
      year: 'numeric'
    });
  }
</script>

<div class="space-y-6" data-testid="journey-trophy-room-view">
  <!-- Header stats banner -->
  <div
    class="relative overflow-hidden rounded-2xl border border-border/60 dark:border-neutral-700/50
      bg-gradient-to-br from-amber-50/70 via-yellow-50/50 to-orange-50/70
      dark:from-amber-950/30 dark:via-yellow-950/20 dark:to-orange-950/30
      shadow-depth-2 p-5 md:p-6"
  >
    <div class="absolute -top-10 -right-10 w-40 h-40 rounded-full bg-amber-300/20 blur-3xl pointer-events-none"></div>
    <div class="absolute -bottom-10 -left-10 w-40 h-40 rounded-full bg-yellow-300/20 blur-3xl pointer-events-none"></div>

    <div class="relative flex items-start justify-between gap-4 flex-wrap">
      <div class="flex items-start gap-3">
        <div
          class="w-14 h-14 rounded-2xl bg-gradient-to-br from-amber-400 to-yellow-500
            text-white flex items-center justify-center shadow-[0_0_24px_rgba(251,191,36,0.5)]"
        >
          <Trophy class="w-7 h-7" />
        </div>
        <div>
          <div class="text-[10px] uppercase tracking-[0.15em] text-amber-700 dark:text-amber-400 font-bold mb-0.5">
            Trophy Room
          </div>
          <h2
            class="text-2xl md:text-3xl font-bold text-neutral-900 dark:text-white"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {stats.earned} of {stats.total} earned
          </h2>
          <p class="text-xs text-neutral-600 dark:text-neutral-400">
            Every commendation a moment you decided to push further.
          </p>
        </div>
      </div>

      <!-- Rarity breakdown chips -->
      <div class="flex flex-wrap items-center gap-2">
        {#if stats.byRarity.legendary > 0}
          <div class="px-3 py-1.5 rounded-full bg-gradient-to-r from-amber-500 to-yellow-500 text-white text-xs font-bold shadow-depth-1">
            <Sparkles class="inline w-3 h-3 mr-1" />
            {stats.byRarity.legendary} Legendary
          </div>
        {/if}
        {#if stats.byRarity.epic > 0}
          <div class="px-3 py-1.5 rounded-full bg-gradient-to-r from-violet-500 to-purple-500 text-white text-xs font-bold shadow-depth-1">
            {stats.byRarity.epic} Epic
          </div>
        {/if}
        {#if stats.byRarity.rare > 0}
          <div class="px-3 py-1.5 rounded-full bg-gradient-to-r from-ocean-500 to-aqua-500 text-white text-xs font-bold shadow-depth-1">
            {stats.byRarity.rare} Rare
          </div>
        {/if}
        {#if stats.byRarity.uncommon > 0}
          <div class="px-3 py-1.5 rounded-full bg-gradient-to-r from-emerald-500 to-teal-500 text-white text-xs font-bold shadow-depth-1">
            {stats.byRarity.uncommon} Uncommon
          </div>
        {/if}
        {#if stats.byRarity.common > 0}
          <div class="px-3 py-1.5 rounded-full bg-neutral-300 dark:bg-neutral-700 text-neutral-800 dark:text-neutral-200 text-xs font-bold">
            {stats.byRarity.common} Common
          </div>
        {/if}
      </div>
    </div>

    <!-- Progress bar -->
    <div class="relative mt-5">
      <div class="flex items-center justify-between text-xs text-amber-800 dark:text-amber-200 mb-1.5 font-mono font-semibold">
        <span>Collection progress</span>
        <span class="tabular-nums">{stats.percent}%</span>
      </div>
      <div class="h-2 rounded-full bg-amber-100/60 dark:bg-amber-950/40 overflow-hidden">
        <div
          class="h-full bg-gradient-to-r from-amber-400 via-yellow-400 to-orange-400 transition-all duration-700"
          style:width={`${stats.percent}%`}
        ></div>
      </div>
    </div>
  </div>

  <!-- Rarity filter pills — filter the earned/locked grids to a single tier. -->
  <div class="flex flex-wrap items-center gap-2" role="radiogroup" aria-label="Filter by rarity">
    {#each rarityFilterPills as pill}
      {@const active = rarityFilter === pill.id}
      <button
        type="button"
        role="radio"
        aria-checked={active}
        onclick={() => (rarityFilter = pill.id)}
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all
          {active
            ? pill.activeClass + ' shadow-depth-1'
            : 'bg-neutral-100 dark:bg-neutral-900 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-800'}"
      >
        {pill.label}
      </button>
    {/each}
  </div>

  <!-- Earned trophies grid -->
  {#if grouped.earned.length > 0}
    <div>
      <h3 class="text-sm font-bold text-neutral-700 dark:text-neutral-300 uppercase tracking-wider mb-3 flex items-center gap-2">
        <Award class="w-4 h-4 text-amber-500" />
        Earned
      </h3>
      <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4 gap-4">
        {#each grouped.earned as m, i (m.code)}
          <div
            class="relative rounded-2xl ring-2 p-5 transition-transform duration-300 hover:scale-[1.03] hover:-translate-y-1
              {rarityTileClass(m)}"
            in:scale={{ duration: 400, delay: Math.min(i * 60, 600), easing: cubicOut, start: 0.85 }}
            data-testid="trophy-tile"
            data-code={m.code}
          >
            <!-- Shimmer overlay for legendary/epic -->
            {#if m.rarity === 'legendary' || m.rarity === 'epic'}
              <div class="absolute inset-0 rounded-2xl overflow-hidden pointer-events-none">
                <div class="absolute inset-0 trophy-shimmer"></div>
              </div>
            {/if}

            <div class="relative flex flex-col items-center text-center">
              <div
                class="w-16 h-16 rounded-2xl mb-3 flex items-center justify-center shadow-depth-2
                  {m.rarity === 'legendary'
                    ? 'bg-gradient-to-br from-amber-400 to-yellow-500'
                    : m.rarity === 'epic'
                      ? 'bg-gradient-to-br from-violet-500 to-purple-500'
                      : m.rarity === 'rare'
                        ? 'bg-gradient-to-br from-ocean-500 to-aqua-500'
                        : m.rarity === 'uncommon'
                          ? 'bg-gradient-to-br from-emerald-500 to-teal-500'
                          : 'bg-gradient-to-br from-neutral-500 to-neutral-600'}"
              >
                <Trophy class="w-8 h-8 text-white" />
              </div>

              <div
                class="px-2 py-0.5 rounded-full text-[9px] uppercase tracking-wider font-bold mb-2 {rarityBadgeClass(m.rarity)}"
              >
                {m.rarity}
              </div>

              <h4
                class="text-sm font-bold text-neutral-900 dark:text-white leading-tight mb-1"
                style="font-family: 'Cal Sans', Inter, sans-serif;"
              >
                {m.name}
              </h4>
              <p class="text-[11px] text-neutral-600 dark:text-neutral-400 leading-snug line-clamp-3">
                {m.description}
              </p>
              {#if m.unlockedAt}
                <div class="mt-3 pt-3 border-t border-black/5 dark:border-white/5 w-full">
                  <span class="text-[10px] font-mono text-neutral-600 dark:text-neutral-400 uppercase tracking-wider">
                    Earned {formatUnlockDate(m.unlockedAt)}
                  </span>
                </div>
              {/if}
            </div>
          </div>
        {/each}
      </div>
    </div>
  {:else}
    <div class="rounded-2xl border border-border/60 dark:border-neutral-700/50 bg-card dark:bg-neutral-900/60 p-10 text-center">
      <Trophy class="w-12 h-12 mx-auto text-neutral-300 dark:text-neutral-700 mb-3" />
      <p class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        Your trophy case is empty — for now.
      </p>
      <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
        Drop your first anchor, hail a broker, or scout ten vessels to start collecting.
      </p>
    </div>
  {/if}

  <!-- Locked milestones -->
  {#if grouped.locked.length > 0}
    <div>
      <h3 class="text-sm font-bold text-neutral-700 dark:text-neutral-300 uppercase tracking-wider mb-3 flex items-center gap-2">
        <Lock class="w-4 h-4 text-neutral-400" />
        Next to earn
      </h3>
      <div class="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 gap-3">
        {#each grouped.locked as m, i (m.code)}
          {@const pct =
            m.target === 0 ? 0 : Math.min(100, Math.round((m.progress / m.target) * 100))}
          {@const remaining = Math.max(0, m.target - m.progress)}
          <div
            class="rounded-xl border border-border/50 dark:border-neutral-800/60
              bg-neutral-50/70 dark:bg-neutral-900/50 p-4 hover:border-neutral-400 dark:hover:border-neutral-600
              transition-colors group/locked relative"
            title="{remaining} to go"
            in:fly={{ y: 8, duration: 260, delay: Math.min(i * 30, 400) }}
          >
            {#if remaining > 0 && m.target > 1}
              <div
                class="absolute top-2 right-2 opacity-0 group-hover/locked:opacity-100 transition-opacity
                  px-2 py-0.5 rounded-full bg-ocean-500 text-white text-[9px] font-bold uppercase tracking-wider
                  shadow-depth-1 pointer-events-none"
              >
                {remaining} to go
              </div>
            {/if}
            <div class="flex items-start gap-3">
              <div class="shrink-0 w-10 h-10 rounded-lg bg-neutral-200 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 flex items-center justify-center">
                <Lock class="w-4 h-4" />
              </div>
              <div class="flex-1 min-w-0">
                <div class="flex items-center gap-2 mb-0.5">
                  <h5 class="text-xs font-bold text-neutral-700 dark:text-neutral-300 truncate">{m.name}</h5>
                  <span
                    class="text-[10px] uppercase tracking-wider font-semibold px-1 py-0.5 rounded bg-neutral-200 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300"
                  >
                    {m.rarity}
                  </span>
                </div>
                <p class="text-[10px] text-neutral-600 dark:text-neutral-400 leading-tight line-clamp-2 mb-2">
                  {m.description}
                </p>
                {#if m.target > 1}
                  <div class="flex items-center gap-2">
                    <div class="flex-1 h-1 rounded-full bg-neutral-200 dark:bg-neutral-800 overflow-hidden">
                      <div
                        class="h-full bg-gradient-to-r from-ocean-400 to-aqua-400 transition-all duration-500"
                        style:width={`${pct}%`}
                      ></div>
                    </div>
                    <span class="text-[11px] font-mono tabular-nums text-neutral-700 dark:text-neutral-300">{m.progress}/{m.target}</span>
                  </div>
                {/if}
              </div>
            </div>
          </div>
        {/each}
      </div>
    </div>
  {/if}
</div>

<style>
  @keyframes trophy-shimmer {
    0% {
      transform: translateX(-100%) skewX(-15deg);
      opacity: 0;
    }
    30%, 70% {
      opacity: 0.6;
    }
    100% {
      transform: translateX(200%) skewX(-15deg);
      opacity: 0;
    }
  }
  .trophy-shimmer {
    background: linear-gradient(
      90deg,
      transparent 0%,
      rgba(255, 255, 255, 0.4) 50%,
      transparent 100%
    );
    animation: trophy-shimmer 3s ease-in-out infinite;
  }
  @media (prefers-reduced-motion: reduce) {
    .trophy-shimmer { animation: none !important; }
  }
</style>

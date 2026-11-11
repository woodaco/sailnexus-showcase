<script lang="ts">
  /**
   * Personal atlas progress page — the detailed view of rank, XP,
   * streak, per-pillar completion, and recent activity. The mini
   * rank badge on the Voyage page links here.
   */
  import { onMount } from 'svelte';
  import { fly } from 'svelte/transition';
  import {
    ArrowLeft,
    Star,
    Sparkles,
    BookOpen,
    CheckCircle2,
    Flame,
    Trophy,
    Wrench,
    Compass,
    Loader2
  } from '@lucide/svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import { AtlasRankNames } from '$lib/types/atlas';
  import AtlasNextRankLabel from '$lib/components/atlas/AtlasNextRankLabel.svelte';

  onMount(() => {
    void atlasStore.load({ force: true, includeProgress: true });
  });

  const progress = $derived(atlasStore.progress);
  const loading = $derived(atlasStore.loading || atlasStore.loadingProgress);
  const rankFraction = $derived(atlasStore.rankProgressFraction);
  const totalPublished = $derived(atlasStore.totalEntriesPublished);
  const totalRead = $derived(atlasStore.totalEntriesRead);
</script>

<svelte:head>
  <title>My Progress — SailNexus</title>
</svelte:head>

<div class="container-narrow py-8 max-w-3xl space-y-8">
  <a
    href="/app/atlas"
    class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 transition-colors"
  >
    <ArrowLeft class="w-4 h-4" />
    Back to the Atlas
  </a>

  {#if loading && progress.xpTotal === 0}
    <div class="flex items-center justify-center py-20">
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Loading progress…</span>
    </div>
  {:else}
    <!-- Rank hero -->
    <div
      class="relative overflow-hidden rounded-3xl p-8 bg-gradient-to-br from-ocean-600 via-aqua-500 to-ocean-400 text-white shadow-depth-2"
      in:fly={{ y: 12, duration: 500 }}
    >
      <div class="absolute -top-20 -right-20 w-64 h-64 rounded-full bg-white/10 blur-3xl"></div>
      <div class="relative">
        <div class="flex items-center gap-2 mb-1">
          <Star class="w-5 h-5 fill-white" />
          <span class="text-xs uppercase tracking-wider font-bold opacity-80">Current Rank</span>
        </div>
        <h1 class="text-4xl font-bold maritime-font mb-2">{progress.currentRankName}</h1>
        <div class="text-lg opacity-90">{progress.xpTotal.toLocaleString()} XP</div>

        {#if progress.nextRankName}
          <div class="mt-4">
            <div class="h-3 w-full bg-white/20 rounded-full overflow-hidden">
              <div
                class="h-full bg-white/90 rounded-full transition-all duration-700"
                style="width: {Math.round(rankFraction * 100)}%"
              ></div>
            </div>
            <div class="flex justify-between text-xs opacity-75 mt-1">
              <span>{progress.currentRankName}</span>
              <span>
                <AtlasNextRankLabel
                  nextRankName={progress.nextRankName}
                  requirements={progress.nextRankRequirements}
                  xpForNextRank={progress.xpForNextRank}
                  xpIntoCurrentBand={progress.xpIntoCurrentBand}
                />
              </span>
            </div>
          </div>
        {:else}
          <div class="text-sm opacity-75 mt-4">
            <Trophy class="w-4 h-4 inline mr-1" />
            Maximum rank achieved — Master Mariner
          </div>
        {/if}
      </div>
    </div>

    <!-- Stats grid -->
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-4">
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <BookOpen class="w-5 h-5 mx-auto text-ocean-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.entriesRead}</div>
        <div class="text-xs text-neutral-500">Chapters Read</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <CheckCircle2 class="w-5 h-5 mx-auto text-sunset-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.entriesMastered}</div>
        <div class="text-xs text-neutral-500">Mastered</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Sparkles class="w-5 h-5 mx-auto text-aqua-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.glossaryTermsLearned}</div>
        <div class="text-xs text-neutral-500">Terms Learned</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Flame class="w-5 h-5 mx-auto text-coral-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.streakDays}</div>
        <div class="text-xs text-neutral-500">Day Streak</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Wrench class="w-5 h-5 mx-auto text-ocean-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.labsCompleted}</div>
        <div class="text-xs text-neutral-500">Labs Completed</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Trophy class="w-5 h-5 mx-auto text-sunset-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.labsMastered}</div>
        <div class="text-xs text-neutral-500">Labs Mastered</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Star class="w-5 h-5 mx-auto text-coral-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.longestStreakDays}</div>
        <div class="text-xs text-neutral-500">Longest Streak</div>
      </div>
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 text-center">
        <Compass class="w-5 h-5 mx-auto text-aqua-500 mb-1" />
        <div class="text-2xl font-bold text-neutral-900 dark:text-white">{progress.distinctPillarsTouched}</div>
        <div class="text-xs text-neutral-500">Pillars Touched</div>
      </div>
    </div>

    <!-- Per-pillar progress -->
    {#if progress.pillarProgress.length > 0}
      <div>
        <h2 class="text-xl font-bold text-neutral-900 dark:text-white maritime-font mb-4">
          Pillar Progress
        </h2>
        <div class="space-y-3">
          {#each progress.pillarProgress as pp (pp.pillarId)}
            {@const pct = pp.entriesTotal > 0 ? Math.round((pp.entriesRead / pp.entriesTotal) * 100) : 0}
            <div class="flex items-center gap-4">
              <div class="w-36 truncate text-sm font-medium text-neutral-700 dark:text-neutral-300">
                {pp.pillarName}
              </div>
              <div class="flex-1 h-2 bg-neutral-100 dark:bg-neutral-800 rounded-full overflow-hidden">
                <div
                  class="h-full bg-gradient-to-r from-ocean-500 to-aqua-400 rounded-full transition-all duration-500"
                  style="width: {pct}%"
                ></div>
              </div>
              <div class="w-20 text-right text-xs text-neutral-500">
                {pp.entriesRead} / {pp.entriesTotal}
              </div>
            </div>
          {/each}
        </div>
      </div>
    {/if}

    <!-- The rank ladder -->
    <div>
      <h2 class="text-xl font-bold text-neutral-900 dark:text-white maritime-font mb-4">
        The Rank Ladder
      </h2>
      <div class="space-y-2">
        {#each [0, 1, 2, 3, 4, 5, 6] as rankIdx}
          {@const name = AtlasRankNames[rankIdx]}
          {@const isCurrent = progress.currentRank === rankIdx}
          {@const isReached = progress.currentRank >= rankIdx}
          <div
            class="flex items-center gap-3 px-4 py-3 rounded-xl border transition-all
              {isCurrent
                ? 'border-ocean-500 bg-ocean-50 dark:bg-ocean-950/30 shadow-md'
                : isReached
                  ? 'border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900'
                  : 'border-neutral-200/50 dark:border-neutral-800/50 bg-neutral-50/50 dark:bg-neutral-950/50 opacity-50'}"
          >
            <div
              class="w-8 h-8 rounded-full flex items-center justify-center text-xs font-bold
                {isReached
                  ? 'bg-gradient-to-br from-ocean-500 to-aqua-400 text-white'
                  : 'bg-neutral-200 dark:bg-neutral-800 text-neutral-400'}"
            >
              {rankIdx + 1}
            </div>
            <div class="flex-1">
              <div class="font-semibold text-neutral-900 dark:text-white maritime-font text-sm">
                {name}
              </div>
            </div>
            {#if isCurrent}
              <span class="text-xs text-ocean-600 dark:text-ocean-400 font-medium uppercase tracking-wider">
                Current
              </span>
            {:else if isReached}
              <CheckCircle2 class="w-4 h-4 text-ocean-500" />
            {/if}
          </div>
        {/each}
      </div>
    </div>
  {/if}
</div>

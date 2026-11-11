<script lang="ts">
  import { Star } from '@lucide/svelte';
  import { fly, fade } from 'svelte/transition';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';

  let rankBreakdownOpen = $state(false);

  const atlasProgress = $derived(atlasStore.progress);
  const atlasRankFraction = $derived(atlasStore.rankProgressFraction);

  function toggleRankBreakdown(e: Event) {
    e.preventDefault();
    rankBreakdownOpen = !rankBreakdownOpen;
  }
</script>

<div class="relative">
  <button
    type="button"
    onclick={toggleRankBreakdown}
    class="group inline-flex items-center gap-2 px-3 py-2 rounded-xl
      bg-gradient-to-r from-sunset-500/20 to-amber-500/20
      hover:from-sunset-500/30 hover:to-amber-500/30
      border border-sunset-400/30 hover:border-sunset-400/60
      text-sunset-100 hover:text-white
      transition-all duration-300 backdrop-blur-sm
      focus-visible:ring-2 focus-visible:ring-sunset-400 focus-visible:outline-none"
    aria-label="Atlas rank and XP — open breakdown"
    aria-expanded={rankBreakdownOpen}
    aria-haspopup="dialog"
    data-testid="voyage-atlas-rank-badge"
  >
    <Star class="w-4 h-4 fill-sunset-300 text-sunset-300" />
    <div class="flex flex-col items-start leading-tight">
      <span class="text-[10px] uppercase tracking-[0.15em] text-sunset-200 font-bold">
        {atlasProgress.currentRankName}
      </span>
      <div class="flex items-center gap-1.5">
        <span class="text-xs font-medium">{atlasProgress.xpTotal.toLocaleString()} XP</span>
        <div class="w-10 h-1 rounded-full bg-sunset-900/40 overflow-hidden">
          <div
            class="h-full bg-gradient-to-r from-sunset-400 to-amber-300 transition-all duration-500"
            style="width: {Math.round(atlasRankFraction * 100)}%"
          ></div>
        </div>
      </div>
    </div>
  </button>

  {#if rankBreakdownOpen}
    <button
      type="button"
      aria-label="Close rank breakdown"
      class="fixed inset-0 z-[60] cursor-default"
      onclick={() => (rankBreakdownOpen = false)}
    ></button>
    <div
      class="absolute right-0 top-full mt-2 z-[70] w-80 max-w-[92vw]
        rounded-2xl border border-sunset-400/30 bg-slate-900/95 backdrop-blur-xl
        shadow-2xl text-sunset-50 p-4 space-y-3"
      role="dialog"
      aria-label="Atlas rank breakdown"
      data-testid="voyage-atlas-rank-breakdown"
      in:fly={{ y: -6, duration: 180 }}
      out:fade={{ duration: 120 }}
    >
      <div class="flex items-start justify-between gap-3">
        <div>
          <div class="text-[10px] uppercase tracking-[0.18em] text-sunset-200 font-bold">
            Current rank
          </div>
          <div class="text-base font-semibold maritime-font">
            {atlasProgress.currentRankName}
          </div>
        </div>
        <div class="text-right">
          <div class="text-[10px] uppercase tracking-[0.18em] text-sunset-200 font-bold">
            Total XP
          </div>
          <div class="text-base font-semibold tabular-nums">
            {atlasProgress.xpTotal.toLocaleString()}
          </div>
        </div>
      </div>

      {#if atlasProgress.nextRankName}
        <div>
          <div class="flex items-center justify-between text-xs text-sunset-100 mb-1">
            <span>Progress to {atlasProgress.nextRankName}</span>
            <span class="tabular-nums">
              {atlasProgress.xpIntoCurrentBand.toLocaleString()} / {atlasProgress.xpForNextRank.toLocaleString()} XP
            </span>
          </div>
          <div class="h-1.5 rounded-full bg-sunset-900/50 overflow-hidden">
            <div
              class="h-full bg-gradient-to-r from-sunset-400 to-amber-300 transition-all duration-500"
              style="width: {Math.round(atlasRankFraction * 100)}%"
            ></div>
          </div>
        </div>
      {:else}
        <div class="text-xs text-sunset-100">
          Maximum rank reached — Master Mariner.
        </div>
      {/if}

      <div class="grid grid-cols-2 gap-2 text-xs">
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Entries read</div>
          <div class="font-semibold tabular-nums">{atlasProgress.entriesRead}</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Mastered</div>
          <div class="font-semibold tabular-nums">{atlasProgress.entriesMastered}</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Glossary</div>
          <div class="font-semibold tabular-nums">{atlasProgress.glossaryTermsLearned}</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Labs done</div>
          <div class="font-semibold tabular-nums">{atlasProgress.labsCompleted}</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Pillars touched</div>
          <div class="font-semibold tabular-nums">{atlasProgress.distinctPillarsTouched}</div>
        </div>
        <div class="rounded-lg bg-white/5 border border-white/10 px-2.5 py-1.5">
          <div class="text-sunset-200 text-[10px] uppercase tracking-wider">Streak</div>
          <div class="font-semibold tabular-nums">{atlasProgress.streakDays}d</div>
        </div>
      </div>

      <a
        href="/app/atlas"
        class="block text-center text-xs font-medium px-3 py-2 rounded-lg
          bg-gradient-to-r from-sunset-500/30 to-amber-500/30
          hover:from-sunset-500/50 hover:to-amber-500/50
          border border-sunset-400/40 transition-colors"
        onclick={() => (rankBreakdownOpen = false)}
      >
        Open atlas
      </a>
    </div>
  {/if}
</div>

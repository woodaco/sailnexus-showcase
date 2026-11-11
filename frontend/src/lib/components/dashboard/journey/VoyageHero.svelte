<script lang="ts">
  import { fly, fade } from 'svelte/transition';
  import { Compass, ArrowLeft, Share2, Sailboat, Waves, MapPin, Anchor } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JOURNEY_STAGE_DISPLAY, JourneyStageCode } from '$lib/types/journey';
    import { lookupIcon } from '$lib/components/dashboard/journey/journeyIconLookup';
  import VoyageRankBadge from './VoyageRankBadge.svelte';

  let {
    onBack,
    onShare
  }: {
    onBack: () => void;
    onShare: () => void;
  } = $props();

  const events = $derived(journeyStore.events);
  const currentStage = $derived(journeyStore.currentStage);
  const milesSailed = $derived(journeyStore.totalNauticalMiles);
  const portsVisited = $derived(journeyStore.distinctPorts);
  const daysAtSea = $derived(journeyStore.daysAtSea);

  const voyageDay = $derived.by(() => {
    const chrono = journeyStore.chronological;
    if (chrono.length === 0) return 1;
    const firstMs = new Date(chrono[0].timestamp).getTime();
    const nowMs = Date.now();
    return Math.max(1, Math.floor((nowMs - firstMs) / 86_400_000) + 1);
  });

  const activeStage = $derived(
    currentStage != null
      ? JOURNEY_STAGE_DISPLAY.find((s) => s.code === currentStage) ?? JOURNEY_STAGE_DISPLAY[0]
      : JOURNEY_STAGE_DISPLAY[0]
  );

  const isOwnerStage = $derived(currentStage === JourneyStageCode.MadePort);
  const stageIcon = $derived(lookupIcon(activeStage.icon, Compass));
</script>

<div
  class="relative overflow-hidden border-b border-border/60 dark:border-neutral-800/60
    {isOwnerStage
      ? 'bg-gradient-to-br from-amber-950 via-orange-950 to-amber-900'
      : 'bg-gradient-to-br from-ocean-950 via-slate-900 to-ocean-950'}"
>
  <!-- Animated ambient waves -->
  <svg
    class="absolute inset-x-0 bottom-0 w-full h-40 pointer-events-none opacity-30"
    viewBox="0 0 1200 200"
    preserveAspectRatio="none"
    aria-hidden="true"
  >
    <path
      class="voyage-hero-wave-1"
      d="M0,100 C200,160 400,40 600,100 C800,160 1000,40 1200,100 L1200,200 L0,200 Z"
      fill="rgba(56, 189, 248, 0.25)"
    />
    <path
      class="voyage-hero-wave-2"
      d="M0,130 C200,80 400,180 600,130 C800,80 1000,180 1200,130 L1200,200 L0,200 Z"
      fill="rgba(34, 211, 238, 0.2)"
    />
  </svg>

  <!-- Ambient star-like dots -->
  <div class="absolute inset-0 pointer-events-none opacity-40">
    {#each Array.from({ length: 30 }) as _, i}
      {@const left = (i * 137.5) % 100}
      {@const top = (i * 73) % 60}
      <span
        class="absolute w-1 h-1 rounded-full bg-ocean-300"
        style="left: {left}%; top: {top}%; animation: voyage-star-pulse {2 + (i % 4)}s ease-in-out infinite; animation-delay: {(i * 120) % 2000}ms;"
      ></span>
    {/each}
  </div>

  <div class="relative container-wide py-6 md:py-10">
    <!-- Top row: back + share -->
    <div class="flex items-center justify-between mb-6" in:fade={{ duration: 300 }}>
      <button
        type="button"
        onclick={onBack}
        class="group inline-flex items-center gap-2 px-3 py-2 rounded-xl
          bg-white/5 hover:bg-white/10 text-ocean-200 hover:text-white
          border border-white/10 hover:border-white/20
          transition-all duration-300 backdrop-blur-sm
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
        data-testid="voyage-back-button"
      >
        <ArrowLeft class="w-4 h-4 transition-transform duration-300 group-hover:-translate-x-0.5" />
        <span class="text-sm font-medium">Back to dashboard</span>
      </button>

      <div class="flex items-center gap-2">
        <VoyageRankBadge />

        <button
          type="button"
          onclick={onShare}
          class="inline-flex items-center gap-2 px-3 py-2 rounded-xl
            bg-white/5 hover:bg-white/10 text-ocean-200 hover:text-white
            border border-white/10 hover:border-white/20
            transition-all duration-300 backdrop-blur-sm
            focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
          aria-label="Share voyage"
          data-testid="voyage-share-button"
        >
          <Share2 class="w-4 h-4" />
          <span class="text-sm font-medium hidden sm:inline">Share</span>
        </button>
      </div>
    </div>

    <!-- Owner commemorative ribbon -->
    {#if isOwnerStage}
      <div class="mb-3" in:fly={{ y: -8, duration: 500 }}>
        <div
          class="inline-flex items-center gap-2 px-4 py-1.5 rounded-full
            bg-gradient-to-r from-amber-500 to-yellow-500 text-white
            shadow-[0_0_24px_rgba(251,191,36,0.55)]
            border border-amber-300/60"
        >
          <Sailboat class="w-3.5 h-3.5" />
          <span class="text-[10px] uppercase tracking-[0.22em] font-bold">
            Voyage complete · welcome aboard
          </span>
        </div>
      </div>
    {/if}

    <!-- Title + stage pill -->
    <div in:fly={{ y: 12, duration: 500 }}>
      <div class="flex items-center gap-2 mb-3">
        <Compass class="w-5 h-5 {isOwnerStage ? 'text-amber-300' : 'text-ocean-300'}" />
        <span class="text-xs uppercase tracking-[0.22em] {isOwnerStage ? 'text-amber-200' : 'text-ocean-200'} font-bold">
          The Voyage
        </span>
      </div>
      <h1
        class="text-4xl md:text-6xl font-bold text-white leading-tight mb-3
          {isOwnerStage
            ? 'bg-gradient-to-r from-amber-200 via-yellow-100 to-orange-200 bg-clip-text text-transparent'
            : 'bg-gradient-to-r from-white via-ocean-100 to-aqua-200 bg-clip-text text-transparent'}"
        style="font-family: 'Cal Sans', Inter, sans-serif;"
      >
        {isOwnerStage ? 'You found her.' : 'Your journey to the right sailboat'}
      </h1>

      {#if events.length > 0}
        {@const StageIcon = stageIcon}
        <div class="flex flex-wrap items-center gap-3" in:fly={{ x: -10, duration: 500, delay: 200 }}>
          <div
            class="inline-flex items-center gap-2 px-4 py-2 rounded-full
              bg-gradient-to-r from-ocean-500/25 to-aqua-500/25
              border border-ocean-400/40 backdrop-blur-sm"
          >
            <div class="relative">
              <div class="absolute inset-0 rounded-full bg-ocean-400/60 blur-md animate-pulse"></div>
              <StageIcon class="relative w-4 h-4 text-ocean-300" />
            </div>
            <span class="text-sm font-bold text-white">{activeStage.name}</span>
            <span class="text-xs text-ocean-100">· {activeStage.tagline}</span>
          </div>

          <div
            class="inline-flex items-center gap-2 px-4 py-2 rounded-full
              bg-amber-500/15 border border-amber-400/40 backdrop-blur-sm"
          >
            <span class="text-xs uppercase tracking-wider text-amber-200 font-bold">Day</span>
            <span class="text-sm font-bold text-amber-100 font-mono tabular-nums">{voyageDay}</span>
            <span class="text-xs text-amber-200">of your voyage</span>
          </div>
        </div>
      {/if}
    </div>

    <!-- Big stats row -->
    {#if events.length > 0}
      <div
        class="mt-8 grid grid-cols-2 md:grid-cols-4 gap-4"
        in:fly={{ y: 16, duration: 500, delay: 300 }}
      >
        <div class="group">
          <div class="flex items-center gap-2 mb-1">
            <Waves class="w-3.5 h-3.5 text-ocean-200" />
            <span class="text-xs uppercase tracking-[0.15em] text-ocean-100 font-semibold">
              Nautical miles
            </span>
          </div>
          <div
            class="text-4xl md:text-5xl font-bold text-white tabular-nums leading-none
              transition-transform duration-300 group-hover:scale-[1.02] origin-left"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {milesSailed.toLocaleString()}
          </div>
        </div>
        <div class="group">
          <div class="flex items-center gap-2 mb-1">
            <MapPin class="w-3.5 h-3.5 text-rose-200" />
            <span class="text-xs uppercase tracking-[0.15em] text-rose-100 font-semibold">
              Ports visited
            </span>
          </div>
          <div
            class="text-4xl md:text-5xl font-bold text-white tabular-nums leading-none
              transition-transform duration-300 group-hover:scale-[1.02] origin-left"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {portsVisited}
          </div>
        </div>
        <div class="group">
          <div class="flex items-center gap-2 mb-1">
            <Anchor class="w-3.5 h-3.5 text-emerald-200" />
            <span class="text-xs uppercase tracking-[0.15em] text-emerald-100 font-semibold">
              Days at sea
            </span>
          </div>
          <div
            class="text-4xl md:text-5xl font-bold text-white tabular-nums leading-none
              transition-transform duration-300 group-hover:scale-[1.02] origin-left"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {daysAtSea}
          </div>
        </div>
        <div class="group">
          <div class="flex items-center gap-2 mb-1">
            <Sailboat class="w-3.5 h-3.5 text-amber-200" />
            <span class="text-xs uppercase tracking-[0.15em] text-amber-100 font-semibold">
              Log entries
            </span>
          </div>
          <div
            class="text-4xl md:text-5xl font-bold text-white tabular-nums leading-none
              transition-transform duration-300 group-hover:scale-[1.02] origin-left"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {events.length}
          </div>
        </div>
      </div>
    {/if}
  </div>
</div>

<style>
  @keyframes voyage-hero-wave-1 {
    0%, 100% { transform: translateX(0); }
    50% { transform: translateX(-30px); }
  }
  @keyframes voyage-hero-wave-2 {
    0%, 100% { transform: translateX(0); }
    50% { transform: translateX(25px); }
  }
  :global(.voyage-hero-wave-1) {
    animation: voyage-hero-wave-1 14s ease-in-out infinite;
  }
  :global(.voyage-hero-wave-2) {
    animation: voyage-hero-wave-2 18s ease-in-out infinite;
  }

  @keyframes voyage-star-pulse {
    0%, 100% { opacity: 0.3; transform: scale(1); }
    50% { opacity: 0.9; transform: scale(1.4); }
  }

  @media (prefers-reduced-motion: reduce) {
    :global(.voyage-hero-wave-1),
    :global(.voyage-hero-wave-2) {
      animation: none !important;
    }
  }
</style>

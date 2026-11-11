<script lang="ts">
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JOURNEY_STAGE_DISPLAY, type JourneyStage } from '$lib/types/journey';
  import Button from '$lib/components/ui/Button.svelte';
  import { Circle, Compass } from '@lucide/svelte';
  import { lookupIcon } from './journeyIconLookup';
  import { fly } from 'svelte/transition';

  const stages = $derived(journeyStore.stages);
  const currentStage = $derived(journeyStore.currentStage);
  const hasEvents = $derived(journeyStore.events.length > 0);

  function displayFor(code: number) {
    return JOURNEY_STAGE_DISPLAY.find((d) => d.code === code);
  }

  function iconFor(name: string): typeof Circle {
    return lookupIcon(name, Circle);
  }

  function classify(stage: JourneyStage): 'past' | 'active' | 'future' {
    if (stage.isActive) return 'active';
    if (stage.isReached) return 'past';
    return 'future';
  }

  function reachedPercent(items: Array<{ state: 'past' | 'active' | 'future' }>): number {
    let lastReached = -1;
    for (let i = 0; i < items.length; i++) {
      if (items[i].state !== 'future') lastReached = i;
    }
    if (lastReached < 0) return 0;
    return ((lastReached + 0.5) / items.length) * 100;
  }

  const ladder = $derived.by(() => {
    // Use the nine static display entries as the canonical order. Overlay the
    // backend stage state on top; if backend hasn't reported yet, everything
    // defaults to 'future' except Dreaming.
    return JOURNEY_STAGE_DISPLAY.map((display) => {
      const backend = stages.find((s) => s.code === display.code);
      const merged: JourneyStage = backend ?? {
        code: display.code,
        name: display.name,
        description: display.description,
        isActive: display.code === 0 && !currentStage,
        isReached: display.code === 0 && !currentStage,
        enteredAt: null,
        progressWithin: 0
      };
      return { display, stage: merged, state: classify(merged) };
    });
  });

  const activeDisplay = $derived(
    currentStage != null ? displayFor(currentStage) : JOURNEY_STAGE_DISPLAY[0]
  );
</script>

<div
  class="rounded-2xl border border-border/60 dark:border-neutral-700/50
    bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-2 p-4 md:p-5"
  data-testid="journey-stage-tracker"
>
  {#if !hasEvents}
    <div
      class="flex flex-col items-center text-center py-6 md:py-8 gap-3"
      data-testid="journey-stage-tracker-onboarding"
    >
      <div
        class="w-14 h-14 rounded-full bg-gradient-to-br from-ocean-500 to-aqua-500 shadow-ocean-lg flex items-center justify-center"
      >
        <Compass class="w-7 h-7 text-white" />
      </div>
      <div>
        <div class="text-[10px] uppercase tracking-[0.15em] text-neutral-600 dark:text-neutral-400 font-semibold">
          Course heading
        </div>
        <h3
          class="text-lg font-bold text-neutral-900 dark:text-white"
          style="font-family: 'Cal Sans', Inter, sans-serif;"
        >
          Begin your voyage
        </h3>
        <p class="text-sm text-neutral-600 dark:text-neutral-400 max-w-md mt-1">
          Browse boats, save favorites, or run a search to start tracking your journey.
        </p>
      </div>
      <Button href="/app/boat-listings" variant="primary" size="md">
        Browse boats
      </Button>
    </div>
  {:else}
  <div class="flex items-center justify-between mb-4">
    <div>
      <div class="text-[10px] uppercase tracking-[0.15em] text-neutral-600 dark:text-neutral-400 font-semibold">
        Course heading
      </div>
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
        {activeDisplay?.name ?? 'Dreaming'}
      </h3>
      <p class="text-xs text-neutral-600 dark:text-neutral-400">{activeDisplay?.tagline ?? ''}</p>
    </div>
  </div>

  <!-- Horizontal lantern rail with connecting line. On phones, lanterns
       shrink and labels go single-line/tiny so the full 9-stage ladder fits
       without horizontal overflow. -->
  <div class="relative">
    <!-- Connecting track — aligned with the vertical center of the lanterns.
         Top offset uses md: variants so it stays on the lantern center at
         both the shrunk and full sizes. -->
    <div
      class="absolute top-[18px] md:top-6 left-0 right-0 h-[3px] rounded-full"
      style:background={`linear-gradient(to right,
        #0ea5e9 0%,
        #0ea5e9 ${reachedPercent(ladder)}%,
        rgba(148, 163, 184, 0.4) ${reachedPercent(ladder)}%,
        rgba(148, 163, 184, 0.4) 100%)`}
    ></div>

    <div class="relative grid grid-cols-9 gap-0.5 sm:gap-1">
      {#each ladder as entry, i}
        {@const Icon = iconFor(entry.display.icon)}
        <div
          class="flex flex-col items-center gap-1 sm:gap-2"
          in:fly={{ y: 8, duration: 280, delay: i * 40 }}
          title={entry.stage.description}
        >
          <div
            class="relative w-9 h-9 md:w-12 md:h-12 rounded-full flex items-center justify-center
              transition-all duration-500
              {entry.state === 'active'
                ? 'bg-gradient-to-br from-ocean-500 to-aqua-500 shadow-ocean-lg scale-110 ring-2 ring-ocean-300 dark:ring-ocean-600'
                : entry.state === 'past'
                  ? 'bg-gradient-to-br from-ocean-600 to-ocean-700 shadow-depth-1'
                  : 'bg-neutral-200 dark:bg-neutral-800 border border-border/60 dark:border-neutral-700/50'}"
          >
            {#if entry.state === 'active'}
              <!-- Pulsing glow for the currently-active stage -->
              <div class="absolute inset-0 rounded-full bg-ocean-400/40 animate-ping"></div>
            {/if}
            <Icon
              class="relative w-4 h-4 md:w-5 md:h-5 {entry.state === 'future'
                ? 'text-neutral-600 dark:text-neutral-400'
                : 'text-white'}"
            />
          </div>
          <div
            class="text-[8px] sm:text-[9px] md:text-[10px] font-semibold text-center leading-tight truncate max-w-full
              {entry.state === 'active'
                ? 'text-ocean-700 dark:text-ocean-300'
                : entry.state === 'past'
                  ? 'text-neutral-700 dark:text-neutral-300'
                  : 'text-neutral-600 dark:text-neutral-400'}"
          >
            {entry.display.name}
          </div>
        </div>
      {/each}
    </div>
  </div>
  {/if}
</div>


<script lang="ts">
  /**
   * Stage transition ceremony — a brief full-width banner that appears over
   * the voyage surface whenever the user's current stage changes during
   * playback or a live SignalR push. It's the "cutscene" beat that makes
   * the voyage feel like a story rather than a list.
   *
   * Fires once per real stage transition (tracks the last-shown stage code
   * in a local ref so successive re-renders of the same stage don't re-fire).
   * Auto-hides after 2.4s.
   */

  import { fly, fade, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import { Circle } from '@lucide/svelte';
  import { lookupIcon } from './journeyIconLookup';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JOURNEY_STAGE_DISPLAY, type JourneyStageDisplay } from '$lib/types/journey';

  let visible = $state(false);
  let currentCeremony = $state<JourneyStageDisplay | null>(null);
  let lastShownStage: number | null = null;
  let hideTimer: ReturnType<typeof setTimeout> | null = null;

  // Use the playback-aware stage so the ceremony fires when the scrubber
  // crosses a stage boundary during autoplay, not just on real-world
  // transitions. During idle/paused state this still mirrors currentStage.
  const activeStage = $derived(journeyStore.playbackStage);
  const isPlaying = $derived(journeyStore.playback.kind === 'playing');

  function iconFor(name: string): typeof Circle {
    return lookupIcon(name, Circle);
  }

  // Fire the ceremony when the stage changes AND we're actively playing or
  // a live push just occurred. We deliberately skip the very first assignment
  // (first time we see a stage on mount) — that's initial hydration, not a
  // transition.
  $effect(() => {
    const stage = activeStage;
    if (stage == null) return;

    // Record but don't fire on first observation.
    if (lastShownStage === null) {
      lastShownStage = stage;
      return;
    }

    // Only fire on an actual change.
    if (stage !== lastShownStage) {
      const display = JOURNEY_STAGE_DISPLAY.find((s) => s.code === stage);
      if (display) {
        currentCeremony = display;
        visible = true;
        if (hideTimer) clearTimeout(hideTimer);
        hideTimer = setTimeout(() => {
          visible = false;
        }, 2400);
      }
      lastShownStage = stage;
    }
  });
</script>

{#if visible && currentCeremony}
  {@const Icon = iconFor(currentCeremony.icon)}
  <div
    class="pointer-events-none fixed left-0 right-0 top-20 z-[650] flex justify-center px-4"
    in:fly={{ y: -30, duration: 500, easing: cubicOut }}
    out:fade={{ duration: 400 }}
    data-testid="journey-stage-ceremony"
  >
    <div
      class="relative overflow-hidden rounded-2xl border border-ocean-400/60
        bg-gradient-to-r from-ocean-900/95 via-slate-900/95 to-ocean-900/95
        backdrop-blur-md shadow-[0_0_60px_rgba(56,189,248,0.5)]
        px-6 py-4 max-w-xl w-full"
    >
      <!-- Ambient shimmer -->
      <div class="absolute inset-0 pointer-events-none">
        <div class="ceremony-shimmer absolute inset-0"></div>
      </div>

      <div class="relative flex items-center gap-4">
        <div
          class="relative w-14 h-14 rounded-2xl bg-gradient-to-br from-ocean-400 to-aqua-400
            text-white flex items-center justify-center shadow-[0_0_24px_rgba(56,189,248,0.8)]"
          in:scale={{ start: 0.5, duration: 600, easing: cubicOut }}
        >
          <div class="absolute inset-0 rounded-2xl bg-ocean-300/50 blur-lg animate-pulse"></div>
          <Icon class="relative w-7 h-7" />
        </div>
        <div class="flex-1 min-w-0">
          <div class="text-xs uppercase tracking-[0.2em] text-ocean-200 font-bold">
            Course advanced
          </div>
          <h3
            class="text-2xl font-bold text-white leading-tight"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {currentCeremony.name}
          </h3>
          <p class="text-xs text-ocean-100">{currentCeremony.tagline}</p>
        </div>
      </div>
    </div>
  </div>
{/if}

<style>
  @keyframes ceremony-shimmer {
    0%   { transform: translateX(-120%) skewX(-15deg); opacity: 0; }
    30%  { opacity: 0.5; }
    70%  { opacity: 0.5; }
    100% { transform: translateX(220%) skewX(-15deg); opacity: 0; }
  }
  .ceremony-shimmer {
    background: linear-gradient(
      90deg,
      transparent 0%,
      rgba(255, 255, 255, 0.2) 50%,
      transparent 100%
    );
    animation: ceremony-shimmer 2.4s ease-in-out 1;
  }
  @media (prefers-reduced-motion: reduce) {
    .ceremony-shimmer { animation: none !important; }
  }
</style>

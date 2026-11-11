<script lang="ts">
  import { ChevronUp, ChevronDown, ChevronLeft, ChevronRight } from '@lucide/svelte';
  import { MAX_RUDDER } from './types';

  interface Props {
    throttle: number;
    rudder: number;
    throttlePercent: number;
    running: boolean;
    onThrottleUp: () => void;
    onThrottleDown: () => void;
    onRudderPort: () => void;
    onRudderStarboard: () => void;
    onCenterRudder: () => void;
  }

  const {
    throttle,
    rudder,
    throttlePercent,
    running,
    onThrottleUp,
    onThrottleDown,
    onRudderPort,
    onRudderStarboard,
    onCenterRudder,
  }: Props = $props();
</script>

<div class="flex-1 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
  <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">Controls</h4>

  <!-- Throttle -->
  <div class="flex items-center gap-3 mb-3">
    <span class="text-xs text-neutral-500 dark:text-neutral-400 w-14 text-right">Throttle</span>
    <button
      type="button"
      onclick={onThrottleDown}
      disabled={!running}
      class="px-2 py-1 rounded bg-neutral-200 dark:bg-neutral-700 hover:bg-neutral-300 dark:hover:bg-neutral-600 text-neutral-700 dark:text-neutral-300 text-xs font-bold disabled:opacity-40 transition-colors"
    >
      <ChevronDown class="w-4 h-4" />
    </button>
    <div class="flex-1 h-3 bg-neutral-200 dark:bg-neutral-800 rounded-full relative overflow-hidden">
      <div
        class="absolute top-0 h-full rounded-full transition-all duration-150"
        class:bg-green-500={throttle > 0}
        class:bg-red-500={throttle < 0}
        class:bg-neutral-400={throttle === 0}
        style="left: {throttle >= 0 ? '50%' : `${50 + throttle * 50}%`}; width: {Math.abs(throttle) * 50}%;"
      ></div>
      <div class="absolute top-0 left-1/2 w-px h-full bg-neutral-400 dark:bg-neutral-600"></div>
    </div>
    <button
      type="button"
      onclick={onThrottleUp}
      disabled={!running}
      class="px-2 py-1 rounded bg-neutral-200 dark:bg-neutral-700 hover:bg-neutral-300 dark:hover:bg-neutral-600 text-neutral-700 dark:text-neutral-300 text-xs font-bold disabled:opacity-40 transition-colors"
    >
      <ChevronUp class="w-4 h-4" />
    </button>
    <span class="text-xs font-mono text-neutral-500 dark:text-neutral-400 w-12 text-right">
      {throttlePercent}%
    </span>
  </div>

  <!-- Rudder -->
  <div class="flex items-center gap-3 mb-3">
    <span class="text-xs text-neutral-500 dark:text-neutral-400 w-14 text-right">Rudder</span>
    <button
      type="button"
      onclick={onRudderPort}
      disabled={!running}
      class="px-2 py-1 rounded bg-neutral-200 dark:bg-neutral-700 hover:bg-neutral-300 dark:hover:bg-neutral-600 text-neutral-700 dark:text-neutral-300 text-xs font-bold disabled:opacity-40 transition-colors"
    >
      <ChevronLeft class="w-4 h-4" />
    </button>
    <div class="flex-1 h-3 bg-neutral-200 dark:bg-neutral-800 rounded-full relative overflow-hidden">
      <div
        class="absolute top-0 h-full bg-amber-500 rounded-full transition-all duration-150"
        style="left: {rudder >= 0 ? '50%' : `${50 + (rudder / MAX_RUDDER) * 50}%`}; width: {Math.abs(rudder / MAX_RUDDER) * 50}%;"
      ></div>
      <div class="absolute top-0 left-1/2 w-px h-full bg-neutral-400 dark:bg-neutral-600"></div>
    </div>
    <button
      type="button"
      onclick={onRudderStarboard}
      disabled={!running}
      class="px-2 py-1 rounded bg-neutral-200 dark:bg-neutral-700 hover:bg-neutral-300 dark:hover:bg-neutral-600 text-neutral-700 dark:text-neutral-300 text-xs font-bold disabled:opacity-40 transition-colors"
    >
      <ChevronRight class="w-4 h-4" />
    </button>
    <span class="text-xs font-mono text-neutral-500 dark:text-neutral-400 w-12 text-right">
      {Math.round(rudder)}°
    </span>
  </div>

  <!-- Center rudder -->
  <button
    type="button"
    onclick={onCenterRudder}
    disabled={!running}
    class="w-full py-1.5 rounded-lg bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700 text-neutral-600 dark:text-neutral-400 text-xs font-medium disabled:opacity-40 transition-colors"
  >
    Center Rudder (Space)
  </button>

  <!-- Keyboard hint -->
  <p class="text-[10px] text-neutral-500 dark:text-neutral-400 mt-2 text-center">
    W/S or arrows = throttle &middot; A/D or arrows = rudder &middot; Space = center
  </p>
</div>

<script lang="ts">
  import {
    Play, Pause, Clock, Gauge, Repeat,
    Rows2, Rows3, Layers, ChevronLeft, ChevronRight
  } from '@lucide/svelte';
  import {
    PLAYBACK_DURATION_OPTIONS,
    PLAYBACK_SPEED_OPTIONS
  } from '../journeyConstants';

  type RibbonMode = 'compact' | 'layered' | 'detailed';

  interface Props {
    mode: RibbonMode;
    isPlaying: boolean;
    isEnded: boolean;
    speed: number;
    targetDurationMs: number;
    onTogglePlay: () => void;
    onReplay: () => void;
    onStep: (delta: number) => void;
    onSetMode: (next: RibbonMode) => void;
    onChangeSpeed: (next: number) => void;
    onChangeTargetDuration: (ms: number) => void;
  }

  let {
    mode,
    isPlaying,
    isEnded,
    speed,
    targetDurationMs,
    onTogglePlay,
    onReplay,
    onStep,
    onSetMode,
    onChangeSpeed,
    onChangeTargetDuration
  }: Props = $props();
</script>

<div class="flex flex-wrap items-center gap-3 mb-3">
  {#if isEnded}
    <button
      type="button"
      onclick={onReplay}
      class="flex items-center gap-2 px-4 py-2 rounded-xl
        bg-gradient-to-r from-amber-500 to-orange-500 hover:from-amber-600 hover:to-orange-600
        text-white font-semibold shadow-[0_4px_16px_rgba(251,191,36,0.4)]
        transition-all duration-300 hover:scale-[1.02] active:scale-[0.98]
        focus-visible:ring-2 focus-visible:ring-amber-400 focus-visible:outline-none"
      data-testid="journey-replay-button"
    >
      <Repeat class="w-4 h-4" />
      <span class="text-sm">Replay the voyage</span>
    </button>
  {:else}
    <button
      type="button"
      onclick={onTogglePlay}
      class="flex items-center gap-2 px-4 py-2 rounded-xl
        bg-gradient-to-r from-ocean-600 to-aqua-500 hover:from-ocean-700 hover:to-aqua-600
        text-white font-semibold shadow-ocean-lg
        transition-all duration-300 hover:scale-[1.02] active:scale-[0.98]
        focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
      aria-label={isPlaying ? 'Pause voyage playback' : 'Play voyage'}
      data-testid="journey-play-button"
    >
      {#if isPlaying}
        <Pause class="w-4 h-4" /><span class="text-sm">Pause</span>
      {:else}
        <Play class="w-4 h-4 fill-current" /><span class="text-sm">Play the voyage</span>
      {/if}
    </button>
  {/if}

  <div class="inline-flex items-center gap-1">
    <button
      type="button"
      onclick={() => onStep(-1)}
      class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700
        text-neutral-700 dark:text-neutral-300 transition-colors
        focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
      aria-label="Previous event"
    >
      <ChevronLeft class="w-4 h-4" />
    </button>
    <button
      type="button"
      onclick={() => onStep(1)}
      class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700
        text-neutral-700 dark:text-neutral-300 transition-colors
        focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
      aria-label="Next event"
    >
      <ChevronRight class="w-4 h-4" />
    </button>
  </div>

  <div class="inline-flex items-center gap-0.5 rounded-lg bg-neutral-100 dark:bg-neutral-800 p-0.5">
    {#each [
      { key: 'compact' as const, icon: Rows2, label: 'Compact' },
      { key: 'layered' as const, icon: Layers, label: 'Layered' },
      { key: 'detailed' as const, icon: Rows3, label: 'Detailed' }
    ] as m (m.key)}
      <button
        type="button"
        onclick={() => onSetMode(m.key)}
        class="px-2 py-1 rounded-md flex items-center gap-1.5 text-[11px] font-semibold
          transition-colors
          {mode === m.key
            ? 'bg-ocean-700 text-white shadow-depth-1'
            : 'text-neutral-700 dark:text-neutral-300 hover:bg-white dark:hover:bg-neutral-700'}"
        aria-pressed={mode === m.key}
        aria-label="{m.label} ribbon view"
      >
        <m.icon class="w-3 h-3" />
        <span class="hidden md:inline">{m.label}</span>
      </button>
    {/each}
  </div>

  <div class="flex items-center gap-1 ml-auto" role="group" aria-label="Playback duration">
    <Clock class="w-4 h-4 text-neutral-600 dark:text-neutral-300" />
    {#each PLAYBACK_DURATION_OPTIONS as opt}
      <button
        type="button"
        onclick={() => onChangeTargetDuration(opt.ms)}
        class="px-2.5 py-1 rounded-lg text-xs font-mono font-semibold transition-colors
          {targetDurationMs === opt.ms
            ? 'bg-aqua-700 text-white shadow-depth-1'
            : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
        aria-pressed={targetDurationMs === opt.ms}
      >{opt.label}</button>
    {/each}
  </div>

  <div class="flex items-center gap-1" role="group" aria-label="Playback speed">
    <Gauge class="w-4 h-4 text-neutral-600 dark:text-neutral-300" />
    {#each PLAYBACK_SPEED_OPTIONS as s}
      <button
        type="button"
        onclick={() => onChangeSpeed(s)}
        class="px-2.5 py-1 rounded-lg text-xs font-mono font-semibold transition-colors
          {speed === s
            ? 'bg-ocean-700 text-white shadow-depth-1'
            : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
        aria-pressed={speed === s}
      >{s}x</button>
    {/each}
  </div>
</div>

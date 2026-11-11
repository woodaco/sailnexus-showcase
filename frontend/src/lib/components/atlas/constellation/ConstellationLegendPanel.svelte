<script lang="ts">
  import { Sparkles, Eye, EyeOff } from '@lucide/svelte';

  interface Props {
    completedCount: number;
    statsRead: number;
    statsTotal: number;
    statsMastered: number;
    locationLabel: string;
    showPrereqArcs: boolean;
    onTogglePrereqArcs: () => void;
  }
  let {
    completedCount,
    statsRead,
    statsTotal,
    statsMastered,
    locationLabel,
    showPrereqArcs,
    onTogglePrereqArcs
  }: Props = $props();
</script>

<div class="absolute bottom-4 left-4 z-20 px-4 py-3 rounded-xl bg-neutral-950/70 border border-white/10 backdrop-blur-md text-white text-xs space-y-2 max-w-xs">
  <div class="flex items-center gap-2 font-semibold text-sm">
    <Sparkles class="w-4 h-4 text-aqua-400" />
    The Constellation Atlas
  </div>
  <div class="space-y-1 text-neutral-300">
    <div class="flex items-center gap-2">
      <span class="w-2 h-2 rounded-full bg-[#3c5a8a]"></span>
      <span>Unread — waiting</span>
    </div>
    <div class="flex items-center gap-2">
      <span class="w-2 h-2 rounded-full bg-[#8cb8ff]"></span>
      <span>In Progress — cool blue</span>
    </div>
    <div class="flex items-center gap-2">
      <span class="w-2 h-2 rounded-full bg-[#f5a55a]"></span>
      <span>Read — warm amber</span>
    </div>
    <div class="flex items-center gap-2">
      <span class="w-2.5 h-2.5 rounded-full bg-[#ffd27a] shadow-[0_0_6px_#ffd27a]"></span>
      <span>Mastered — glowing gold</span>
    </div>
  </div>

  <div class="border-t border-white/10 pt-2 mt-2 text-neutral-400 space-y-0.5">
    <div>{completedCount} / 36 constellations traced</div>
    <div>{statsRead} / {statsTotal} chapters read</div>
    <div>{statsMastered} mastered</div>
    {#if locationLabel}
      <div class="text-neutral-500 text-[10px] mt-1">Sky from {locationLabel}</div>
    {/if}
  </div>

  <div class="border-t border-white/10 pt-2 mt-2 text-neutral-500 space-y-0.5">
    <div>Drag to rotate · Scroll to zoom · Right-click to pan</div>
    <div>Arrow keys to move · Click a star to fly & open</div>
  </div>

  <div class="border-t border-white/10 pt-2 mt-2 flex flex-col gap-1.5">
    <button
      type="button"
      onclick={onTogglePrereqArcs}
      class="flex items-center gap-2 text-neutral-400 hover:text-white transition-colors"
    >
      {#if showPrereqArcs}
        <Eye class="w-3.5 h-3.5" />
        <span>Prerequisite arcs visible</span>
      {:else}
        <EyeOff class="w-3.5 h-3.5" />
        <span>Prerequisite arcs hidden</span>
      {/if}
    </button>
  </div>
</div>

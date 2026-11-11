<script lang="ts">
  import { Search } from '@lucide/svelte';
  import type { PillarDto } from '$lib/types/atlas';
  import { CONSTELLATION_BY_IAU } from './constellationData';

  interface Props {
    searchQuery: string;
    activePillarId: number | null;
    pillars: PillarDto[];
    onSearchInput: (value: string) => void;
    onPillarToggle: (pillarId: number) => void;
    onClear: () => void;
    bindInput?: (el: HTMLInputElement | undefined) => void;
  }
  let {
    searchQuery,
    activePillarId,
    pillars,
    onSearchInput,
    onPillarToggle,
    onClear,
    bindInput
  }: Props = $props();

  let searchInputEl: HTMLInputElement | undefined = $state();
  $effect(() => {
    bindInput?.(searchInputEl);
  });
</script>

<div class="absolute top-24 left-1/2 -translate-x-1/2 z-20 flex flex-col items-center gap-2.5 w-full max-w-3xl px-4">
  <div class="flex items-center gap-2 w-full max-w-lg">
    <div class="relative flex-1">
      <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400 pointer-events-none" />
      <input
        bind:this={searchInputEl}
        value={searchQuery}
        oninput={(e) => onSearchInput((e.currentTarget as HTMLInputElement).value)}
        type="text"
        placeholder="Search chapters..."
        class="w-full pl-9 pr-3 py-2 rounded-xl bg-neutral-950/70 border border-white/10 backdrop-blur-md text-white text-sm placeholder-neutral-500 focus:outline-none focus:border-aqua-400/50 focus:ring-1 focus:ring-aqua-400/30"
      />
      {#if searchQuery.length > 0 || activePillarId != null}
        <button
          type="button"
          onclick={onClear}
          class="absolute right-2 top-1/2 -translate-y-1/2 text-neutral-500 hover:text-white text-xs px-1.5 py-0.5 rounded bg-white/10 hover:bg-white/20 transition-colors"
        >
          Clear
        </button>
      {/if}
    </div>
  </div>

  <div class="flex flex-wrap justify-center gap-1.5 max-w-full">
    {#each [...pillars].sort((a, b) => a.sortOrder - b.sortOrder) as pillar (pillar.id)}
      {@const constellation = pillar.constellationIauCode
        ? CONSTELLATION_BY_IAU[pillar.constellationIauCode]
        : null}
      {@const active = activePillarId === pillar.id}
      <button
        type="button"
        onclick={() => onPillarToggle(pillar.id)}
        class="px-2.5 py-1 rounded-lg text-center border backdrop-blur-sm transition-all duration-200 whitespace-nowrap {active
          ? 'border-white/40 text-white shadow-lg scale-[1.04]'
          : 'border-white/10 text-neutral-300 hover:border-white/25 hover:text-white hover:scale-[1.02]'}"
        style="background: linear-gradient(135deg, {pillar.gradientFrom}{active ? '55' : '1a'}, {pillar.gradientTo}{active ? '55' : '1a'});"
        title="{pillar.name}{constellation ? ` — ${constellation.name}` : ''}"
      >
        <div class="text-[10px] font-semibold leading-tight">{pillar.name}</div>
        {#if constellation}
          <div class="text-[8.5px] tracking-[0.08em] uppercase leading-tight opacity-70 mt-0.5">
            {constellation.name}
          </div>
        {/if}
      </button>
    {/each}
  </div>
</div>

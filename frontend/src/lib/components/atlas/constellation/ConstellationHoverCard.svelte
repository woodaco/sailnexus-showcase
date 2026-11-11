<script lang="ts">
  import type { StarPlacement } from './constellationLayout';
  import type { CelestialObject } from './celestialObjects';
  import { CodexEntryStateKind } from '$lib/types/atlas';

  interface Props {
    hoveredPlacement: StarPlacement | null;
    hoveredCelestialObj: CelestialObject | null;
    mouseX: number;
    mouseY: number;
  }
  let { hoveredPlacement, hoveredCelestialObj, mouseX, mouseY }: Props = $props();
</script>

{#if hoveredPlacement}
  <div
    class="pointer-events-none absolute z-10 px-3 py-2 rounded-xl bg-neutral-950/90 border border-neutral-800 text-white shadow-2xl min-w-[200px]"
    style="left: {mouseX + 14}px; top: {mouseY + 14}px;"
  >
    <div class="text-[10px] text-neutral-400 uppercase tracking-wider">
      {hoveredPlacement.star.name ?? hoveredPlacement.star.designation}
      · {hoveredPlacement.constellationName}
      · mag {hoveredPlacement.star.magnitude.toFixed(1)}
    </div>

    {#if hoveredPlacement.isChapter && hoveredPlacement.entry}
      <div class="text-sm font-semibold maritime-font mt-0.5">{hoveredPlacement.entry.title}</div>
      <div class="text-xs text-neutral-400 mt-0.5">
        {hoveredPlacement.entry.pillarSlug.replace(/-/g, ' ')}
        · Tier {hoveredPlacement.entry.difficulty}
        · {hoveredPlacement.entry.estimatedMinutes} min
      </div>
      <div class="text-[10px] mt-1 uppercase tracking-wider {hoveredPlacement.entry.userState === CodexEntryStateKind.Mastered ? 'text-yellow-300' : hoveredPlacement.entry.userState === CodexEntryStateKind.Read ? 'text-amber-300' : hoveredPlacement.entry.userState === CodexEntryStateKind.InProgress ? 'text-blue-300' : 'text-neutral-500'}">
        {hoveredPlacement.entry.userState === CodexEntryStateKind.Mastered ? 'Mastered'
          : hoveredPlacement.entry.userState === CodexEntryStateKind.Read ? 'Read'
          : hoveredPlacement.entry.userState === CodexEntryStateKind.InProgress ? 'In Progress'
          : 'Unread'}
      </div>
    {:else}
      <div class="text-sm font-semibold maritime-font mt-0.5">{hoveredPlacement.constellationName}</div>
      <div class="text-xs text-neutral-400 mt-0.5">Learn about this constellation</div>
    {/if}

    <div class="text-[10px] text-aqua-300 mt-1 uppercase tracking-wider">Click to open</div>
  </div>
{:else if hoveredCelestialObj}
  <div
    class="pointer-events-none absolute z-10 px-3 py-2 rounded-xl bg-neutral-950/90 border border-neutral-700 text-white shadow-2xl min-w-[180px]"
    style="left: {mouseX + 14}px; top: {mouseY + 14}px;"
  >
    <div class="text-[10px] uppercase tracking-wider" style="color: {hoveredCelestialObj.color}">
      {hoveredCelestialObj.type === 'planet' ? 'Planet' : hoveredCelestialObj.type === 'dso' ? 'Deep-Sky Object' : 'Star'}
    </div>
    <div class="text-sm font-semibold">{hoveredCelestialObj.name}</div>
    {#if hoveredCelestialObj.designation}
      <div class="text-[10px] text-neutral-400">{hoveredCelestialObj.designation} · mag {hoveredCelestialObj.magnitude.toFixed(1)}</div>
    {/if}
    <div class="text-xs text-neutral-300 mt-0.5">{hoveredCelestialObj.description}</div>
    <div class="text-[10px] text-aqua-300 mt-1 uppercase tracking-wider">Click to learn more</div>
  </div>
{/if}

<script lang="ts">
  /**
   * COLREGS Pecking Order — Rule 18 Hierarchy Diagram
   *
   * Visual hierarchy showing the COLREGS give-way pecking order. Coordinator
   * for HierarchySvg, EncounterScene, and VesselDetailPanel children.
   */

  import { onDestroy } from 'svelte';
  import HierarchySvg from './pecking-order/HierarchySvg.svelte';
  import EncounterScene from './pecking-order/EncounterScene.svelte';
  import VesselDetailPanel from './pecking-order/VesselDetailPanel.svelte';
  import { LEVELS, type Relation } from './pecking-order/types';

  let hoveredRank = $state<number | null>(null);
  let selectedRank = $state<number | null>(null);

  // Encounter mode: select two vessel types to see the ruling
  let encounterMode = $state(false);
  let encounterA = $state<number | null>(null);
  let encounterB = $state<number | null>(null);
  let encounterAnimProgress = $state(0);
  let encounterAnimId: number | undefined;

  // Selected rank takes priority over hovered rank
  const activeRank = $derived(selectedRank ?? hoveredRank);

  function getRelation(levelRank: number): Relation {
    if (activeRank === null) return null;
    if (levelRank === activeRank) return 'self';
    if (levelRank > activeRank) return 'i-give-way-to';
    return 'gives-way-to-me';
  }

  // Count of vessels that must give way and that have priority
  const givesWayCount = $derived(activeRank !== null ? LEVELS.length - activeRank : 0);
  const hasPriorityOver = $derived(activeRank !== null ? activeRank - 1 : 0);

  function selectVessel(rank: number) {
    if (encounterMode) {
      handleEncounterSelect(rank);
      return;
    }
    selectedRank = selectedRank === rank ? null : rank;
  }

  // Encounter mode logic
  function toggleEncounterMode() {
    encounterMode = !encounterMode;
    if (encounterMode) {
      selectedRank = null;
      hoveredRank = null;
      encounterA = null;
      encounterB = null;
      stopEncounterAnim();
    } else {
      encounterA = null;
      encounterB = null;
      stopEncounterAnim();
    }
  }

  function handleEncounterSelect(rank: number) {
    if (encounterA === null) {
      encounterA = rank;
      encounterB = null;
      stopEncounterAnim();
    } else if (encounterB === null && rank !== encounterA) {
      encounterB = rank;
      startEncounterAnim();
    } else {
      // Reset
      encounterA = rank;
      encounterB = null;
      stopEncounterAnim();
    }
  }

  function startEncounterAnim() {
    encounterAnimProgress = 0;
    const start = performance.now();
    const dur = 2000;
    function tick(now: number) {
      encounterAnimProgress = Math.min(1, (now - start) / dur);
      if (encounterAnimProgress < 1) {
        encounterAnimId = requestAnimationFrame(tick);
      }
    }
    encounterAnimId = requestAnimationFrame(tick);
  }

  function stopEncounterAnim() {
    if (encounterAnimId !== undefined) cancelAnimationFrame(encounterAnimId);
    encounterAnimProgress = 0;
  }

  function replayEncounter() {
    if (encounterA !== null && encounterB !== null) {
      startEncounterAnim();
    }
  }

  const encounterRuling = $derived.by(() => {
    if (encounterA === null || encounterB === null) return null;
    const a = LEVELS.find(l => l.rank === encounterA)!;
    const b = LEVELS.find(l => l.rank === encounterB)!;
    if (encounterA === encounterB) return null;
    const giveWay = encounterA > encounterB ? a : b;
    const standOn = encounterA > encounterB ? b : a;
    return {
      giveWay,
      standOn,
      ruling: `${giveWay.name} (${giveWay.abbrev}) must give way to ${standOn.name} (${standOn.abbrev}) per COLREGS Rule 18.`,
    };
  });

  const activeLevel = $derived(activeRank !== null ? LEVELS.find(l => l.rank === activeRank) ?? null : null);

  onDestroy(() => {
    if (encounterAnimId !== undefined) cancelAnimationFrame(encounterAnimId);
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Mode toggle -->
  <div class="flex flex-wrap gap-2 justify-center">
    <button
      type="button"
      onclick={() => { if (encounterMode) toggleEncounterMode(); }}
      class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
        {!encounterMode
          ? 'bg-ocean-600 text-white shadow-md'
          : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
    >Hierarchy View</button>
    <button
      type="button"
      onclick={() => { if (!encounterMode) toggleEncounterMode(); }}
      class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
        {encounterMode
          ? 'bg-ocean-600 text-white shadow-md'
          : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
    >Encounter Mode</button>
  </div>

  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    {#if encounterMode}
      Select two different vessel types to see who gives way when they meet.
    {:else}
      Click or hover a vessel type to see its position in the give-way hierarchy.
    {/if}
  </div>

  <HierarchySvg
    {activeRank}
    {hoveredRank}
    {selectedRank}
    {encounterMode}
    {encounterA}
    {encounterB}
    {getRelation}
    onSelect={selectVessel}
    onHover={(r) => hoveredRank = r}
  />

  <!-- Encounter scene (animated mini diagram) -->
  {#if encounterMode && encounterA !== null && encounterB !== null && encounterRuling}
    <EncounterScene
      giveWay={encounterRuling.giveWay}
      standOn={encounterRuling.standOn}
      ruling={encounterRuling.ruling}
      animProgress={encounterAnimProgress}
      onReplay={replayEncounter}
    />
  {:else if encounterMode && encounterA !== null && encounterB === null}
    <div class="max-w-[520px] mx-auto text-center text-sm text-neutral-500 dark:text-neutral-400 p-3">
      Now select a second vessel type to see the encounter ruling.
    </div>
  {/if}

  <!-- Vessel type selector buttons -->
  <div class="max-w-[520px] mx-auto">
    <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-2">
      {encounterMode ? 'Select two vessel types for encounter' : 'Select a vessel type to see the hierarchy'}
    </div>
    <div class="flex flex-wrap gap-2 justify-center">
      {#each LEVELS as level}
        {@const isEncSel = encounterMode && (encounterA === level.rank || encounterB === level.rank)}
        <button
          type="button"
          onclick={() => selectVessel(level.rank)}
          class="px-3 py-1.5 text-xs font-medium rounded-full transition-all duration-200 border
            {(selectedRank === level.rank && !encounterMode) || isEncSel
              ? 'shadow-md text-white'
              : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
          style={(selectedRank === level.rank && !encounterMode) || isEncSel ? `background-color: ${level.color}; border-color: ${level.color}` : ''}
        >
          {level.icon} {level.abbrev}
        </button>
      {/each}
    </div>
  </div>

  <!-- Selected vessel detail panel (hierarchy mode) -->
  {#if !encounterMode && activeLevel && activeRank !== null}
    <VesselDetailPanel
      {activeLevel}
      {activeRank}
      {givesWayCount}
      {hasPriorityOver}
    />
  {/if}

  <!-- Caption -->
  <div class="text-center px-4">
    <p class="text-sm font-semibold text-ocean-600 dark:text-ocean-400">
      Rule 18: Responsibilities Between Vessels
    </p>
    <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-1">
      {encounterMode
        ? 'Select two vessel types to simulate an encounter and see the COLREGS ruling.'
        : 'Click a vessel type to see who must give way to whom. Higher = more privileged.'}
    </p>
  </div>
</figure>

<script lang="ts">
  import { CheckCircle2 } from '@lucide/svelte';
  import type { Scenario } from './types';

  interface Props {
    scenarios: Scenario[];
    scenarioComplete: boolean[];
    scenarioIdx: number;
    allComplete: boolean;
    onLoadScenario: (idx: number) => void;
  }

  const {
    scenarios,
    scenarioComplete,
    scenarioIdx,
    allComplete,
    onLoadScenario,
  }: Props = $props();
</script>

<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
  <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
    Scenario Checklist
  </h4>
  <div class="flex flex-wrap gap-4">
    {#each scenarios as sc, i}
      {@const done = scenarioComplete[i]}
      {@const active = i === scenarioIdx && !allComplete}
      <button
        type="button"
        onclick={() => { if (!active) onLoadScenario(i); }}
        class="flex items-center gap-2 px-3 py-1.5 rounded-lg text-sm transition-colors
          {active ? 'bg-ocean-900/40 border border-ocean-500/50 text-ocean-300' :
           done ? 'bg-green-900/20 border border-green-500/30 text-green-400' :
           'bg-neutral-800/50 border border-neutral-700 text-neutral-400 hover:bg-neutral-700/50'}"
      >
        <div
          class="w-4 h-4 rounded-full border-2 flex items-center justify-center"
          class:border-green-500={done}
          class:bg-green-500={done}
          class:border-ocean-500={active && !done}
          class:border-neutral-600={!active && !done}
        >
          {#if done}
            <CheckCircle2 class="w-3 h-3 text-white" />
          {/if}
        </div>
        <span class:font-medium={active}>{sc.name}</span>
      </button>
    {/each}
  </div>
</div>

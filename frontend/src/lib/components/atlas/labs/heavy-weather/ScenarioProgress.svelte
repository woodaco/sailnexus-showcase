<script lang="ts">
  import type { Scenario } from './types';

  interface Props {
    scenarios: Scenario[];
    currentScenarioIndex: number;
    scenarioScores: number[];
    complete: boolean;
  }

  let { scenarios, currentScenarioIndex, scenarioScores, complete }: Props = $props();
</script>

<div class="flex items-center justify-center gap-6 pt-2">
  {#each scenarios as sc, i}
    {@const done = i < scenarioScores.length}
    {@const active = i === currentScenarioIndex && !complete}
    <div class="flex items-center gap-1.5">
      <div
        class="w-3 h-3 rounded-full border transition-colors"
        class:bg-ocean-500={done}
        class:border-ocean-500={done || active}
        class:border-neutral-400={!done && !active}
        class:dark:border-neutral-600={!done && !active}
      ></div>
      <span
        class="text-xs transition-colors"
        class:text-neutral-900={active}
        class:dark:text-white={active}
        class:font-semibold={active}
        class:text-neutral-500={!active}
        class:dark:text-neutral-500={!active}
      >
        {sc.name}
      </span>
    </div>
  {/each}
</div>

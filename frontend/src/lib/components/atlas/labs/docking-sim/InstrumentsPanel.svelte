<script lang="ts">
  import { RotateCcw } from '@lucide/svelte';
  import { MAX_BUMPS, type Scenario } from './types';

  interface Props {
    scenario: Scenario;
    speedDisplay: string;
    headingDisplay: string;
    rudderDisplay: string;
    windDirLabel: string;
    statusMessage: string;
    statusColor: string;
    bumps: number;
    scenarioDocked: boolean;
    scenarioFailed: boolean;
    onResetScenario: () => void;
  }

  const {
    scenario,
    speedDisplay,
    headingDisplay,
    rudderDisplay,
    windDirLabel,
    statusMessage,
    statusColor,
    bumps,
    scenarioDocked,
    scenarioFailed,
    onResetScenario,
  }: Props = $props();
</script>

<div class="w-full md:w-56 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 space-y-2">
  <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">Instruments</h4>
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Speed</span>
    <span class="font-mono text-neutral-800 dark:text-neutral-200">{speedDisplay} kt</span>
  </div>
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Heading</span>
    <span class="font-mono text-neutral-800 dark:text-neutral-200">{headingDisplay}°</span>
  </div>
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Rudder</span>
    <span class="font-mono text-neutral-800 dark:text-neutral-200">{rudderDisplay}</span>
  </div>
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Wind</span>
    <span class="font-mono text-neutral-800 dark:text-neutral-200">{scenario.wind.speed}kt {windDirLabel}</span>
  </div>
  <hr class="border-neutral-200 dark:border-neutral-800" />
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Status</span>
    <span class="font-medium text-xs" style="color: {statusColor}">{statusMessage}</span>
  </div>
  <div class="flex justify-between text-sm">
    <span class="text-neutral-500 dark:text-neutral-400">Bumps</span>
    <span class="font-mono" class:text-red-400={bumps > 0} class:text-neutral-400={bumps === 0}>
      {bumps}/{MAX_BUMPS}
    </span>
  </div>

  <!-- Tip -->
  <div class="mt-2 p-2 rounded-lg bg-ocean-950/30 border border-ocean-800/40">
    <p class="text-[10px] text-ocean-300 leading-tight">
      <strong>Tip:</strong> {scenario.tip}
    </p>
  </div>

  <!-- Retry / Reset scenario button -->
  {#if !scenarioDocked && !scenarioFailed}
    <button
      type="button"
      onclick={onResetScenario}
      class="w-full mt-1 py-1.5 rounded-lg bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700 text-neutral-600 dark:text-neutral-400 text-xs font-medium transition-colors flex items-center justify-center gap-1"
    >
      <RotateCcw class="w-3 h-3" />
      Restart Scenario
    </button>
  {/if}
</div>

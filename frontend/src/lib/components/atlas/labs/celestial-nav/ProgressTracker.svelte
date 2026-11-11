<script lang="ts">
  import { CheckCircle2, Sun, Star } from '@lucide/svelte';
  import type { Exercise } from './types';

  interface Props {
    exercises: Exercise[];
    completedExercises: Set<number>;
    currentExerciseIdx: number;
    onSelect: (idx: number) => void;
  }

  let { exercises, completedExercises, currentExerciseIdx, onSelect }: Props = $props();
</script>

<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
  <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
    Exercise Progress
  </h4>
  <div class="flex items-center gap-4 flex-wrap">
    {#each exercises as ex, i}
      {@const done = completedExercises.has(ex.id)}
      {@const active = currentExerciseIdx === i}
      <button
        type="button"
        onclick={() => onSelect(i)}
        class="flex items-center gap-2 px-3 py-1.5 rounded-lg text-sm transition-colors {active ? 'bg-ocean-600/20 border border-ocean-500/50 text-ocean-300' : done ? 'bg-green-900/20 border border-green-700/30 text-green-400' : 'bg-neutral-800 border border-neutral-700 text-neutral-500'}"
      >
        {#if done}
          <CheckCircle2 class="w-4 h-4 text-green-500" />
        {:else if active}
          {#if ex.bodyType === 'sun'}
            <Sun class="w-4 h-4 text-ocean-400" />
          {:else}
            <Star class="w-4 h-4 text-ocean-400" />
          {/if}
        {:else}
          <div class="w-4 h-4 rounded-full border-2 border-neutral-600"></div>
        {/if}
        <span class="text-xs font-medium">{ex.title}</span>
      </button>
    {/each}
  </div>
</div>

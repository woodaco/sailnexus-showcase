<script lang="ts">
  import { fade } from 'svelte/transition';
  import {
    AlertTriangle,
    Anchor,
    ChevronRight,
    Navigation,
    Radio
  } from '@lucide/svelte';
  import type { DecisionNode } from './types';

  interface Props {
    decision: DecisionNode;
    selectedOptionId: string | null;
    onSelect: (id: string) => void;
  }

  let { decision, selectedOptionId, onSelect }: Props = $props();
</script>

<div in:fade={{ duration: 300 }}>
  <div class="rounded-xl bg-neutral-50 dark:bg-[#111c2e] border border-neutral-200 dark:border-neutral-800 p-4 mb-4">
    <div class="flex items-start gap-2">
      <AlertTriangle class="w-4 h-4 text-amber-500 flex-shrink-0 mt-0.5" />
      <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">
        {decision.situation}
      </p>
    </div>
  </div>

  <div class="grid grid-cols-2 sm:grid-cols-{decision.options.length > 3 ? 4 : decision.options.length} gap-3">
    {#each decision.options as option}
      {@const isSelected = selectedOptionId === option.id}
      <button
        type="button"
        onclick={() => onSelect(option.id)}
        disabled={selectedOptionId != null}
        class="group relative rounded-xl border-2 p-4 text-left transition-all duration-200
          {isSelected
            ? 'border-ocean-500 bg-ocean-500/10 dark:bg-ocean-500/20 ring-2 ring-ocean-500/30'
            : selectedOptionId
              ? 'border-neutral-200 dark:border-neutral-800 opacity-50 cursor-not-allowed'
              : 'border-neutral-200 dark:border-neutral-700 hover:border-ocean-400 dark:hover:border-ocean-500 hover:bg-ocean-50 dark:hover:bg-ocean-950/30 cursor-pointer'
          }"
      >
        <div class="flex items-center gap-2 mb-1.5">
          {#if option.icon === 'sail'}
            <Navigation class="w-4 h-4 text-ocean-500" />
          {:else if option.icon === 'anchor'}
            <Anchor class="w-4 h-4 text-ocean-500" />
          {:else if option.icon === 'radio'}
            <Radio class="w-4 h-4 text-coral-500" />
          {:else if option.icon === 'run'}
            <ChevronRight class="w-4 h-4 text-amber-500" />
          {:else if option.icon === 'heave'}
            <AlertTriangle class="w-4 h-4 text-blue-500" />
          {:else if option.icon === 'drogue'}
            <Anchor class="w-4 h-4 text-green-500" />
          {:else if option.icon === 'ahull'}
            <AlertTriangle class="w-4 h-4 text-red-500" />
          {/if}
          <span class="text-sm font-semibold text-neutral-900 dark:text-white">
            {option.label}
          </span>
        </div>
        <p class="text-xs text-neutral-500 dark:text-neutral-400">
          {option.brief}
        </p>
        {#if isSelected}
          <div class="absolute inset-0 rounded-xl border-2 border-ocean-500 animate-pulse pointer-events-none"></div>
        {/if}
      </button>
    {/each}
  </div>
</div>

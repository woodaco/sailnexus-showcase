<script lang="ts">
  import { fly } from 'svelte/transition';
  import { ChevronRight } from '@lucide/svelte';
  import type { OutcomeNode, OutcomeRating } from './types';

  interface Props {
    outcome: OutcomeNode;
    isLast: boolean;
    onContinue: () => void;
  }

  let { outcome, isLast, onContinue }: Props = $props();

  function ratingStars(rating: OutcomeRating): string {
    switch (rating) {
      case 'best': return '★★★';
      case 'good': return '★★';
      case 'acceptable': return '★';
      case 'poor': return '☆';
    }
  }

  function ratingColor(rating: OutcomeRating): string {
    switch (rating) {
      case 'best': return '#22c55e';
      case 'good': return '#3b82f6';
      case 'acceptable': return '#f59e0b';
      case 'poor': return '#ef4444';
    }
  }

  function ratingLabel(rating: OutcomeRating): string {
    switch (rating) {
      case 'best': return 'Best Outcome';
      case 'good': return 'Good Outcome';
      case 'acceptable': return 'Acceptable Outcome';
      case 'poor': return 'Poor Outcome';
    }
  }
</script>

<div in:fly={{ y: 12, duration: 400 }}>
  <div
    class="rounded-2xl border-2 p-5"
    style="border-color: {ratingColor(outcome.rating)}; background: {ratingColor(outcome.rating)}10;"
  >
    <div class="flex items-center gap-3 mb-3">
      <span class="text-2xl">{ratingStars(outcome.rating)}</span>
      <div>
        <span
          class="text-xs font-bold uppercase tracking-wider"
          style="color: {ratingColor(outcome.rating)}"
        >
          {ratingLabel(outcome.rating)}
        </span>
        <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
          {outcome.title}
        </h3>
      </div>
    </div>

    <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed mb-3">
      {outcome.explanation}
    </p>

    <div class="rounded-lg bg-neutral-100 dark:bg-[#0c1425] p-3 border border-neutral-200 dark:border-neutral-700">
      <p class="text-xs text-neutral-600 dark:text-neutral-400 italic leading-relaxed">
        {outcome.citation}
      </p>
    </div>

    <div class="mt-4 flex justify-end">
      <button
        type="button"
        onclick={onContinue}
        class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-lg bg-ocean-600 hover:bg-ocean-700 text-white transition-colors"
      >
        {isLast ? 'Finish' : 'Next Scenario'}
        <ChevronRight class="w-4 h-4" />
      </button>
    </div>
  </div>
</div>

<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import BlueWaterRatingBreakdown from '$lib/components/boat-detail/BlueWaterRatingBreakdown.svelte';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    blueWaterRating: NonNullable<BoatListing['blueWaterRating']>;
  }

  const { blueWaterRating }: Props = $props();
</script>

<Card class="hover:shadow-md transition-shadow duration-300">
  <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Blue Water Rating</h2>

  <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
    <div>
      <div class="text-center p-4 bg-ocean-50 dark:bg-ocean-950 rounded-lg">
        <div class="text-3xl font-bold text-ocean-600 dark:text-ocean-400 mb-2">
          {typeof blueWaterRating === 'number' ? blueWaterRating : blueWaterRating.overallScore}/10
        </div>
        <div class="text-sm text-neutral-600 dark:text-neutral-400">Overall Score</div>
      </div>
    </div>

    {#if typeof blueWaterRating === 'object'}
      <div class="space-y-3 text-neutral-700 dark:text-neutral-300">
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Seaworthiness:</span>
          <span class="font-medium">{blueWaterRating.seaworthinessScore}/10</span>
        </div>
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Self Sufficiency:</span>
          <span class="font-medium">{blueWaterRating.selfSufficiencyScore}/10</span>
        </div>
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Handling:</span>
          <span class="font-medium">{blueWaterRating.handlingScore}/10</span>
        </div>
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Safety:</span>
          <span class="font-medium">{blueWaterRating.safetyScore}/10</span>
        </div>
      </div>
    {/if}
  </div>

  {#if typeof blueWaterRating === 'object'}
    <div class="mt-6 pt-6 border-t border-neutral-200 dark:border-neutral-800">
      <BlueWaterRatingBreakdown rating={blueWaterRating} />
    </div>
  {/if}
</Card>

<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    boat: BoatListing;
  }

  const { boat }: Props = $props();
</script>

<Card class="hover:shadow-md transition-shadow duration-300">
  <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Listing Information</h3>

  <div class="space-y-2 text-sm text-neutral-700 dark:text-neutral-300">
    <div class="flex justify-between">
      <span class="text-neutral-600 dark:text-neutral-400">Source:</span>
      <span class="font-medium">{boat.source}</span>
    </div>

    <div class="flex justify-between">
      <span class="text-neutral-600 dark:text-neutral-400">Last Updated:</span>
      <span class="font-medium">{new Date(boat.lastUpdatedDate).toLocaleDateString()}</span>
    </div>

    {#if boat.sourceUrl}
      <a href={boat.sourceUrl} target="_blank" rel="noopener noreferrer"
        class="block w-full text-center mt-4 btn btn-link">
        View Original Listing →
      </a>
    {/if}
  </div>
</Card>

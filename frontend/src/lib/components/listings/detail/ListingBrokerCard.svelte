<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    boat: BoatListing;
    onContact: () => void;
  }

  const { boat, onContact }: Props = $props();
</script>

<Card class="hover:shadow-md transition-shadow duration-300">
  <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Broker Information</h3>
  {#if boat.brokerName || boat.brokerCompany}
    <div class="space-y-2 text-neutral-700 dark:text-neutral-300">
      {#if boat.brokerName}
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Name:</span>
          <span class="font-medium">{boat.brokerName}</span>
        </div>
      {/if}
      {#if boat.brokerCompany}
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Company:</span>
          <span class="font-medium">{boat.brokerCompany}</span>
        </div>
      {/if}
      {#if boat.brokerPhone}
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Phone:</span>
          <span class="font-medium">{boat.brokerPhone}</span>
        </div>
      {/if}
      {#if boat.brokerEmail}
        <div class="flex justify-between">
          <span class="text-neutral-600 dark:text-neutral-400">Email:</span>
          <span class="font-medium">{boat.brokerEmail}</span>
        </div>
      {/if}
    </div>

    <Button onclick={onContact} class="w-full mt-6" variant="primary" data-testid="contact-seller">
      Contact Broker
    </Button>
  {:else}
    <p class="text-neutral-500 dark:text-neutral-400 italic mb-4">No broker information available.</p>
    <Button onclick={onContact} class="w-full mt-6" variant="primary" data-testid="contact-seller">
      Contact Seller
    </Button>
  {/if}
</Card>

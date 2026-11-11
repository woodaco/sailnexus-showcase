<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
  import { CheckCircle } from '@lucide/svelte';

  interface Props {
    equipment?: string[];
    electronics?: string[];
    safety?: string[];
  }

  const { equipment, electronics, safety }: Props = $props();
</script>

<Card class="hover:shadow-md transition-shadow duration-300">
  <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Equipment & Features</h2>

  <div class="grid grid-cols-1 md:grid-cols-3 gap-6">
    {#if equipment?.length}
      <div>
        <h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-3">Equipment</h3>
        <div class="text-sm text-neutral-700 dark:text-neutral-300 space-y-1">
          {#each equipment as item}
            <div class="flex items-center">
              <CheckCircle class="w-4 h-4 text-seafoam-500 mr-2 flex-shrink-0" />
              <span><GlossaryText text={item} /></span>
            </div>
          {/each}
        </div>
      </div>
    {/if}

    {#if electronics?.length}
      <div>
        <h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-3">Electronics</h3>
        <div class="text-sm text-neutral-700 dark:text-neutral-300 space-y-1">
          {#each electronics as item}
            <div class="flex items-center">
              <CheckCircle class="w-4 h-4 text-seafoam-500 mr-2 flex-shrink-0" />
              <span><GlossaryText text={item} /></span>
            </div>
          {/each}
        </div>
      </div>
    {/if}

    {#if safety?.length}
      <div>
        <h3 class="text-lg font-medium text-neutral-900 dark:text-white mb-3">Safety Equipment</h3>
        <div class="text-sm text-neutral-700 dark:text-neutral-300 space-y-1">
          {#each safety as item}
            <div class="flex items-center">
              <CheckCircle class="w-4 h-4 text-seafoam-500 mr-2 flex-shrink-0" />
              <span><GlossaryText text={item} /></span>
            </div>
          {/each}
        </div>
      </div>
    {/if}
  </div>
</Card>

<script lang="ts">
  import { CheckCircle, BookOpen, Info, Ship, AlertTriangle } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import type { TravelAnalysisDto } from '$lib/types/locationIntelligence';

  interface Props {
    travelAnalysis: TravelAnalysisDto;
  }

  let { travelAnalysis }: Props = $props();
</script>

{#if travelAnalysis.travelTips && travelAnalysis.travelTips.length > 0}
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <CheckCircle class="w-5 h-5" />
        Travel Tips
      </Card.Title>
    </Card.Header>
    <Card.Content>
      <ul class="space-y-2">
        {#each travelAnalysis.travelTips as tip}
          <li class="flex items-start gap-2">
            <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
            <span class="text-sm">{tip}</span>
          </li>
        {/each}
      </ul>
    </Card.Content>
  </Card.Root>
{/if}

{#if travelAnalysis.logisticsNotes && travelAnalysis.logisticsNotes.length > 0}
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <BookOpen class="w-5 h-5" />
        Logistics Notes
      </Card.Title>
    </Card.Header>
    <Card.Content>
      <ul class="space-y-2">
        {#each travelAnalysis.logisticsNotes as note}
          <li class="flex items-start gap-2">
            <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
            <span class="text-sm">{note}</span>
          </li>
        {/each}
      </ul>
    </Card.Content>
  </Card.Root>
{/if}

{#if travelAnalysis.boatShippingCosts}
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <Ship class="w-5 h-5" />
        Boat Shipping Requirements
      </Card.Title>
    </Card.Header>
    <Card.Content class="space-y-4">
      {#if travelAnalysis.boatShippingCosts.requirements.length > 0}
        <div>
          <h5 class="font-medium mb-2">Requirements:</h5>
          <ul class="space-y-1">
            {#each travelAnalysis.boatShippingCosts.requirements as requirement}
              <li class="flex items-start gap-2">
                <AlertTriangle class="w-4 h-4 text-orange-500 mt-0.5 flex-shrink-0" />
                <span class="text-sm">{requirement}</span>
              </li>
            {/each}
          </ul>
        </div>
      {/if}

      {#if travelAnalysis.boatShippingCosts.considerations.length > 0}
        <div>
          <h5 class="font-medium mb-2">Considerations:</h5>
          <ul class="space-y-1">
            {#each travelAnalysis.boatShippingCosts.considerations as consideration}
              <li class="flex items-start gap-2">
                <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                <span class="text-sm">{consideration}</span>
              </li>
            {/each}
          </ul>
        </div>
      {/if}
    </Card.Content>
  </Card.Root>
{/if}

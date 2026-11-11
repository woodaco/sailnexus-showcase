<script lang="ts">
  import { Car, Route, Clock, Fuel, DollarSign, CheckCircle } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { formatPrice } from '$lib/types/boat';
  import type { TravelAnalysisDto } from '$lib/types/locationIntelligence';
  import { formatDuration } from './helpers';

  interface Props {
    travelAnalysis: TravelAnalysisDto;
  }

  let { travelAnalysis }: Props = $props();
</script>

{#if travelAnalysis.drivingOption}
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <Car class="w-5 h-5" />
        Driving Route Details
      </Card.Title>
    </Card.Header>
    <Card.Content class="space-y-4">
      <div class="grid grid-cols-2 md:grid-cols-4 gap-4 p-4 bg-blue-50 dark:bg-blue-950/20 rounded-lg">
        <div class="text-center">
          <Route class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{Math.round(travelAnalysis.drivingOption.distance)} mi</div>
          <div class="text-sm text-muted-foreground">Distance</div>
        </div>
        <div class="text-center">
          <Clock class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{formatDuration(travelAnalysis.drivingOption.estimatedTimeHours)}</div>
          <div class="text-sm text-muted-foreground">Drive Time</div>
        </div>
        <div class="text-center">
          <Fuel class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{formatPrice(travelAnalysis.drivingOption.fuelCost)}</div>
          <div class="text-sm text-muted-foreground">Fuel Cost</div>
        </div>
        <div class="text-center">
          <DollarSign class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{formatPrice(travelAnalysis.drivingOption.totalCost)}</div>
          <div class="text-sm text-muted-foreground">Total Cost</div>
        </div>
      </div>

      {#if travelAnalysis.drivingOption.routeNotes && travelAnalysis.drivingOption.routeNotes.length > 0}
        <div>
          <h4 class="font-semibold mb-3">Route Notes</h4>
          <ul class="space-y-2">
            {#each travelAnalysis.drivingOption.routeNotes as note}
              <li class="flex items-start gap-2">
                <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
                <span class="text-sm">{note}</span>
              </li>
            {/each}
          </ul>
        </div>
      {/if}
    </Card.Content>
  </Card.Root>
{:else}
  <div class="text-center py-8 text-muted-foreground">
    <Car class="w-12 h-12 mx-auto mb-4" />
    <p>Driving option not available</p>
  </div>
{/if}

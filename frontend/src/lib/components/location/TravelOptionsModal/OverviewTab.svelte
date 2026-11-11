<script lang="ts">
  import { Car, Plane, Ship, Hotel } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { formatPrice } from '$lib/types/boat';
  import type { TravelAnalysisDto } from '$lib/types/locationIntelligence';
  import { formatDuration, calculateAdjustedCost } from './helpers';

  interface Props {
    travelAnalysis: TravelAnalysisDto;
    travelers: number;
  }

  let { travelAnalysis, travelers }: Props = $props();
</script>

<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
  <!-- Driving Option -->
  {#if travelAnalysis.drivingOption}
    <Card.Root class="hover:shadow-md transition-shadow">
      <Card.Header class="pb-3">
        <Card.Title class="flex items-center gap-2 text-lg">
          <Car class="w-5 h-5 text-blue-600" />
          Driving
        </Card.Title>
      </Card.Header>
      <Card.Content class="space-y-3">
        <div class="space-y-2">
          <div class="flex justify-between">
            <span class="text-muted-foreground">Distance:</span>
            <span class="font-medium">{Math.round(travelAnalysis.drivingOption.distance)} miles</span>
          </div>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Time:</span>
            <span class="font-medium">{formatDuration(travelAnalysis.drivingOption.estimatedTimeHours)}</span>
          </div>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Fuel Cost:</span>
            <span class="font-medium">{formatPrice(travelAnalysis.drivingOption.fuelCost)}</span>
          </div>
          {#if travelAnalysis.drivingOption.hotelCost}
            <div class="flex justify-between">
              <span class="text-muted-foreground">Hotel:</span>
              <span class="font-medium">{formatPrice(travelAnalysis.drivingOption.hotelCost)}</span>
            </div>
          {/if}
        </div>

        <div class="pt-3 border-t">
          <div class="flex justify-between font-semibold text-lg">
            <span>Total Cost:</span>
            <span class="text-blue-600">{formatPrice(calculateAdjustedCost(travelAnalysis.drivingOption.totalCost, travelers))}</span>
          </div>
          {#if travelers > 1}
            <div class="text-sm text-muted-foreground">
              ({travelers} travelers × {formatPrice(travelAnalysis.drivingOption.totalCost)})
            </div>
          {/if}
        </div>

        {#if travelAnalysis.drivingOption.requiresOvernight}
          <div class="flex items-center gap-2 text-sm text-orange-600 dark:text-orange-400">
            <Hotel class="w-4 h-4" />
            <span>Overnight stay recommended</span>
          </div>
        {/if}
      </Card.Content>
    </Card.Root>
  {/if}

  <!-- Flying Option -->
  {#if travelAnalysis.flightOption}
    <Card.Root class="hover:shadow-md transition-shadow">
      <Card.Header class="pb-3">
        <Card.Title class="flex items-center gap-2 text-lg">
          <Plane class="w-5 h-5 text-indigo-600" />
          Flying
        </Card.Title>
      </Card.Header>
      <Card.Content class="space-y-3">
        <div class="space-y-2">
          <div class="flex justify-between">
            <span class="text-muted-foreground">Airport:</span>
            <span class="font-medium">{travelAnalysis.flightOption.nearestAirport}</span>
          </div>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Airport Distance:</span>
            <span class="font-medium">{Math.round(travelAnalysis.flightOption.airportDistance)} miles</span>
          </div>
          <div class="flex justify-between">
            <span class="text-muted-foreground">Flight Cost:</span>
            <span class="font-medium">{formatPrice(travelAnalysis.flightOption.estimatedFlightCost)}</span>
          </div>
          {#if travelAnalysis.flightOption.carRentalCost}
            <div class="flex justify-between">
              <span class="text-muted-foreground">Car Rental:</span>
              <span class="font-medium">{formatPrice(travelAnalysis.flightOption.carRentalCost)}</span>
            </div>
          {/if}
          <div class="flex justify-between">
            <span class="text-muted-foreground">Total Time:</span>
            <span class="font-medium">{formatDuration(travelAnalysis.flightOption.totalTravelTime)}</span>
          </div>
        </div>

        <div class="pt-3 border-t">
          <div class="flex justify-between font-semibold text-lg">
            <span>Total Cost:</span>
            <span class="text-indigo-600">{formatPrice(calculateAdjustedCost(travelAnalysis.flightOption.totalCost, travelers))}</span>
          </div>
          {#if travelers > 1}
            <div class="text-sm text-muted-foreground">
              ({travelers} travelers × {formatPrice(travelAnalysis.flightOption.totalCost)})
            </div>
          {/if}
        </div>
      </Card.Content>
    </Card.Root>
  {/if}
</div>

<!-- Boat Shipping Option -->
{#if travelAnalysis.boatShippingCosts}
  <Card.Root class="bg-orange-50 dark:bg-orange-950/20 border-orange-200 dark:border-orange-800">
    <Card.Header class="pb-3">
      <Card.Title class="flex items-center gap-2 text-lg text-orange-700 dark:text-orange-300">
        <Ship class="w-5 h-5" />
        Boat Shipping (After Purchase)
      </Card.Title>
    </Card.Header>
    <Card.Content class="space-y-3">
      <div class="space-y-2">
        <div class="flex justify-between">
          <span class="text-muted-foreground">Method:</span>
          <span class="font-medium">{travelAnalysis.boatShippingCosts.recommendedMethod}</span>
        </div>
        <div class="flex justify-between">
          <span class="text-muted-foreground">Distance:</span>
          <span class="font-medium">{Math.round(travelAnalysis.boatShippingCosts.distance)} miles</span>
        </div>
        <div class="flex justify-between">
          <span class="text-muted-foreground">Estimated Days:</span>
          <span class="font-medium">{travelAnalysis.boatShippingCosts.estimatedDays} days</span>
        </div>
      </div>

      <div class="pt-3 border-t">
        <div class="flex justify-between font-semibold text-lg">
          <span>Shipping Cost:</span>
          <span class="text-orange-600">{formatPrice(travelAnalysis.boatShippingCosts.overlandCost)}</span>
        </div>
      </div>
    </Card.Content>
  </Card.Root>
{/if}

<script lang="ts">
  import { CheckCircle, Clock, DollarSign, Route, Hotel, ArrowRight, Info, Car, Plane } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { formatPrice } from '$lib/types/boat';
  import type { TripOptimizationDto } from '$lib/types/locationIntelligence';

  interface Props {
    optimization: TripOptimizationDto;
  }

  let { optimization }: Props = $props();

  function formatDuration(hours: number): string {
    if (hours < 1) return `${Math.round(hours * 60)}m`;
    if (hours < 24) return `${Math.round(hours * 10) / 10}h`;
    const days = Math.floor(hours / 24);
    const remainingHours = Math.round(hours % 24);
    return remainingHours > 0 ? `${days}d ${remainingHours}h` : `${days}d`;
  }

  function getTravelMethodIcon(method: string) {
    switch (method.toLowerCase()) {
      case 'driving':
        return Car;
      case 'flying':
        return Plane;
      default:
        return Route;
    }
  }
</script>

<div class="space-y-6">
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <CheckCircle class="w-5 h-5 text-green-600" />
        Optimized Trip Plan
      </Card.Title>
      <Card.Description>Your personalized boat inspection itinerary</Card.Description>
    </Card.Header>
    <Card.Content class="space-y-4">
      <!-- Trip Overview -->
      <div class="grid grid-cols-2 md:grid-cols-4 gap-4 p-4 bg-blue-50 dark:bg-blue-950/20 rounded-lg">
        <div class="text-center">
          <Clock class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{formatDuration(optimization.summary.totalDrivingTime)}</div>
          <div class="text-sm text-muted-foreground">Total Travel</div>
        </div>
        <div class="text-center">
          <DollarSign class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{formatPrice(optimization.summary.totalTravelCost)}</div>
          <div class="text-sm text-muted-foreground">Total Cost</div>
        </div>
        <div class="text-center">
          <Route class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{Math.round(optimization.summary.totalDistance)} mi</div>
          <div class="text-sm text-muted-foreground">Total Distance</div>
        </div>
        <div class="text-center">
          <Hotel class="w-5 h-5 mx-auto mb-1 text-blue-600" />
          <div class="font-semibold">{optimization.summary.overnightStays}</div>
          <div class="text-sm text-muted-foreground">Hotel Nights</div>
        </div>
      </div>

      <!-- Recommended Route -->
      <div>
        <h4 class="font-semibold mb-3">Recommended Route</h4>
        <div class="space-y-3">
          {#each optimization.stops as stop, index}
            <div class="flex items-center gap-3 p-3 border rounded-lg">
              <div class="flex items-center justify-center w-8 h-8 bg-blue-100 text-blue-700 rounded-full text-sm font-medium">
                {index + 1}
              </div>
              <div class="flex-1">
                <h5 class="font-medium">{stop.boatTitle}</h5>
                <p class="text-sm text-muted-foreground">📍 {stop.location}</p>
                {#if stop.recommendedTimeAtStop > 0}
                  <p class="text-sm text-blue-600">Stay: {formatDuration(stop.recommendedTimeAtStop)}</p>
                {/if}
              </div>
              <div class="text-right">
                {#if stop.drivingTimeFromPrevious}
                  <div class="text-sm font-medium">{formatDuration(stop.drivingTimeFromPrevious)}</div>
                {/if}
                {#if stop.distanceFromPrevious}
                  <div class="text-sm text-muted-foreground">{Math.round(stop.distanceFromPrevious)} miles</div>
                {/if}
              </div>
            </div>
            {#if index < optimization.stops.length - 1}
              <div class="flex items-center justify-center">
                <ArrowRight class="w-4 h-4 text-muted-foreground" />
              </div>
            {/if}
          {/each}
        </div>
      </div>

      <!-- Travel Method -->
      {#if optimization.recommendedMethod}
        {@const TravelIcon = getTravelMethodIcon(optimization.recommendedMethod)}
        <div>
          <h4 class="font-semibold mb-3">Travel Method</h4>
          <div class="space-y-2">
            <div class="p-3 bg-muted rounded-lg">
              <div class="flex items-center gap-3 p-3 border rounded-lg">
                <TravelIcon class="w-5 h-5 text-blue-600" />
                <div class="flex-1">
                  <div class="font-medium">{optimization.recommendedMethod}</div>
                  <div class="text-sm text-muted-foreground">
                    {optimization.recommendationReason || 'Recommended travel method'}
                  </div>
                </div>
                <div class="text-right">
                  <div class="font-medium">{formatPrice(optimization.recommendedCost)}</div>
                  <div class="text-sm text-muted-foreground">{formatDuration(optimization.summary.totalDrivingTime)}</div>
                </div>
              </div>
            </div>
          </div>
        </div>
      {/if}

      <!-- Trip Tips -->
      {#if optimization.travelTips && optimization.travelTips.length > 0}
        <div>
          <h4 class="font-semibold mb-3">Trip Tips</h4>
          <ul class="space-y-2">
            {#each optimization.travelTips as tip}
              <li class="flex items-start gap-2 text-sm">
                <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                {tip}
              </li>
            {/each}
          </ul>
        </div>
      {/if}
    </Card.Content>
  </Card.Root>
</div>

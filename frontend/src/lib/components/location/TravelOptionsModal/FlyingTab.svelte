<script lang="ts">
  import { Plane, MapPin, Route, Clock, DollarSign, ArrowRight, ExternalLink } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { formatPrice } from '$lib/types/boat';
  import type { TravelAnalysisDto } from '$lib/types/locationIntelligence';
  import { formatDuration, openExternalBooking } from './helpers';

  interface Props {
    travelAnalysis: TravelAnalysisDto;
    travelers: number;
  }

  let { travelAnalysis, travelers }: Props = $props();
</script>

{#if travelAnalysis.flightOption}
  <Card.Root>
    <Card.Header>
      <Card.Title class="flex items-center gap-2">
        <Plane class="w-5 h-5" />
        Flight Options
      </Card.Title>
    </Card.Header>
    <Card.Content class="space-y-4">
      <div class="grid grid-cols-2 md:grid-cols-4 gap-4 p-4 bg-indigo-50 dark:bg-indigo-950/20 rounded-lg">
        <div class="text-center">
          <MapPin class="w-5 h-5 mx-auto mb-1 text-indigo-600" />
          <div class="font-semibold">{travelAnalysis.flightOption.nearestAirport}</div>
          <div class="text-sm text-muted-foreground">Airport</div>
        </div>
        <div class="text-center">
          <Route class="w-5 h-5 mx-auto mb-1 text-indigo-600" />
          <div class="font-semibold">{Math.round(travelAnalysis.flightOption.airportDistance)} mi</div>
          <div class="text-sm text-muted-foreground">To Airport</div>
        </div>
        <div class="text-center">
          <Clock class="w-5 h-5 mx-auto mb-1 text-indigo-600" />
          <div class="font-semibold">{formatDuration(travelAnalysis.flightOption.totalTravelTime)}</div>
          <div class="text-sm text-muted-foreground">Total Time</div>
        </div>
        <div class="text-center">
          <DollarSign class="w-5 h-5 mx-auto mb-1 text-indigo-600" />
          <div class="font-semibold">{formatPrice(travelAnalysis.flightOption.totalCost)}</div>
          <div class="text-sm text-muted-foreground">Total Cost</div>
        </div>
      </div>

      {#if travelAnalysis.flightOption.flightOptions && travelAnalysis.flightOption.flightOptions.length > 0}
        <div>
          <h4 class="font-semibold mb-3">Available Flights</h4>
          <div class="space-y-3">
            {#each travelAnalysis.flightOption.flightOptions as flight}
              <div class="p-4 border rounded-lg hover:shadow-md transition-shadow">
                <div class="flex justify-between items-start mb-3">
                  <div>
                    <div class="font-medium text-lg">{flight.airline}</div>
                    <div class="text-sm text-muted-foreground">
                      {flight.fromAirport} → {flight.toAirport}
                    </div>
                  </div>
                  <div class="text-right">
                    <div class="font-semibold text-lg text-indigo-600">
                      {formatPrice(flight.price * travelers)}
                    </div>
                    <div class="text-sm text-muted-foreground">{flight.duration}</div>
                  </div>
                </div>

                <div class="flex items-center justify-between mb-3">
                  <div class="flex items-center gap-4 text-sm">
                    <span>{new Date(flight.departureTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</span>
                    <ArrowRight class="w-3 h-3" />
                    <span>{new Date(flight.arrivalTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</span>
                  </div>

                  <div class="flex items-center gap-2">
                    {#if flight.stops > 0}
                      <Badge variant="outline" class="text-xs">{flight.stops} stop{flight.stops > 1 ? 's' : ''}</Badge>
                    {:else}
                      <Badge class="text-xs bg-green-100 text-green-700 border-green-200">Direct</Badge>
                    {/if}
                  </div>
                </div>

                <div class="flex justify-end">
                  <Button.Root size="sm" onclick={() => openExternalBooking(flight.bookingUrl || '#')}>
                    <ExternalLink class="w-3 h-3 mr-1" />
                    Book Flight
                  </Button.Root>
                </div>
              </div>
            {/each}
          </div>
        </div>
      {/if}
    </Card.Content>
  </Card.Root>
{:else}
  <div class="text-center py-8 text-muted-foreground">
    <Plane class="w-12 h-12 mx-auto mb-4" />
    <p>Flight option not available</p>
  </div>
{/if}

<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { Car, Plane, Ship, MapPin, Route, Fuel, Hotel, Luggage, ArrowRight, Calculator, Info, AlertTriangle, CheckCircle } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import apiService from '$lib/services/apiService';
  import type { TravelAnalysisDto, TravelCostDto } from '$lib/types/locationIntelligence';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import * as Tabs from '$lib/components/ui/tabs';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    boatId: number;
    userLatitude?: number;
    userLongitude?: number;
    compact?: boolean;
    showShipping?: boolean;
  }

  let { 
    boatId, 
    userLatitude, 
    userLongitude, 
    compact = false,
    showShipping = false 
  }: Props = $props();

  let travelAnalysis = $state<TravelAnalysisDto | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let activeTab = $state('overview');

  onMount(() => {
    loadTravelAnalysis();
  });

  async function loadTravelAnalysis() {
    if (!boatId) return;
    
    isLoading = true;
    error = null;
    
    try {
      const params = userLatitude && userLongitude ? {
        userLatitude,
        userLongitude
      } : undefined;
      
      const response = await apiService.getTravelAnalysis(boatId, params);
      
      if (response.success && response.data) {
        travelAnalysis = response.data;
      } else {
        error = response.error || 'Failed to load travel analysis';
      }
    } catch (err) {
      logger.error('Error loading travel analysis:', err);
      error = err instanceof Error ? err.message : 'Failed to load travel analysis';
    } finally {
      isLoading = false;
    }
  }

  function getTravelMethodIcon(method: string) {
    switch (method.toLowerCase()) {
      case 'driving':
      case 'drive': return Car;
      case 'flying':
      case 'flight': return Plane;
      case 'shipping': return Ship;
      default: return Route;
    }
  }

  function getTravelMethodColor(method: string) {
    switch (method.toLowerCase()) {
      case 'driving':
      case 'drive': return 'text-blue-600 bg-blue-100 dark:text-blue-400 dark:bg-blue-950';
      case 'flying':
      case 'flight': return 'text-indigo-600 bg-indigo-100 dark:text-indigo-400 dark:bg-indigo-950';
      case 'shipping': return 'text-orange-600 bg-orange-100 dark:text-orange-400 dark:bg-orange-950';
      default: return 'text-gray-600 bg-gray-100 dark:text-gray-400 dark:bg-gray-950';
    }
  }

  function formatDuration(hours: number | undefined | null): string {
    // Guard against undefined, null, or NaN
    if (hours === undefined || hours === null || !Number.isFinite(hours) || hours < 0) {
      return 'N/A';
    }
    if (hours < 1) return `${Math.round(hours * 60)}m`;
    if (hours < 24) return `${Math.round(hours * 10) / 10}h`;
    const days = Math.floor(hours / 24);
    const remainingHours = Math.round(hours % 24);
    return remainingHours > 0 ? `${days}d ${remainingHours}h` : `${days}d`;
  }
</script>

<Card.Root class="w-full">
  <Card.Header class="pb-3">
    <div class="flex items-center justify-between">
      <div class="flex items-center gap-3">
        <div class="p-2 bg-gradient-to-br from-blue-100 to-indigo-100 dark:from-blue-950 dark:to-indigo-950 rounded-lg">
          <Calculator class="w-5 h-5 text-blue-600 dark:text-blue-400" />
        </div>
        <div>
          <Card.Title class="text-lg">Travel Cost Analysis</Card.Title>
          <Card.Description>
            {travelAnalysis ? `To ${travelAnalysis.location}` : 'Loading travel options...'}
          </Card.Description>
        </div>
      </div>
      
      {#if travelAnalysis && !isLoading}
        <Button.Root 
          variant="outline" 
          size="sm" 
          onclick={loadTravelAnalysis}
          disabled={isLoading}
        >
          <Route class="w-4 h-4 mr-2" />
          Recalculate
        </Button.Root>
      {/if}
    </div>
  </Card.Header>

  <Card.Content class="space-y-4">
    {#if isLoading}
      <div class="flex items-center justify-center py-8">
        <LoadingSpinner size="md" />
        <span class="ml-3">Calculating travel options...</span>
      </div>
    {:else if error}
      <div class="text-center py-8">
        <AlertTriangle class="w-12 h-12 text-red-500 mx-auto mb-4" />
        <h3 class="text-lg font-semibold text-red-700 dark:text-red-300 mb-2">
          Error Loading Travel Analysis
        </h3>
        <p class="text-red-600 dark:text-red-400 text-sm mb-4">{error}</p>
        <Button.Root onclick={loadTravelAnalysis}>
          Try Again
        </Button.Root>
      </div>
    {:else if !travelAnalysis}
      <div class="text-center py-8 text-muted-foreground">
        <MapPin class="w-12 h-12 mx-auto mb-4" />
        <p>No travel analysis available</p>
      </div>
    {:else}
      <!-- Check if location is missing -->
      {#if travelAnalysis.recommendedMethod === 'Unknown' || travelAnalysis.distance === 0}
        <div class="p-4 bg-amber-50 dark:bg-amber-950/30 rounded-lg border border-amber-200 dark:border-amber-800">
          <div class="flex items-start gap-3">
            <AlertTriangle class="w-5 h-5 text-amber-600 dark:text-amber-400 flex-shrink-0 mt-0.5" />
            <div>
              <h4 class="font-semibold text-amber-800 dark:text-amber-200 mb-1">
                Location Not Available
              </h4>
              <p class="text-sm text-amber-700 dark:text-amber-300 mb-2">
                {travelAnalysis.recommendationReason || "Unable to calculate travel costs - the boat's exact location is not available."}
              </p>
              {#if travelAnalysis.logisticsNotes && travelAnalysis.logisticsNotes.length > 0}
                <ul class="text-sm text-amber-600 dark:text-amber-400 list-disc list-inside">
                  {#each travelAnalysis.logisticsNotes as note}
                    <li>{note}</li>
                  {/each}
                </ul>
              {/if}
            </div>
          </div>
        </div>
      {:else}
      <!-- Recommended Option Overview -->
      <div class="p-4 bg-gradient-to-r from-blue-50 to-indigo-50 dark:from-blue-950/30 dark:to-indigo-950/30 rounded-lg border border-blue-200 dark:border-blue-800">
        <div class="flex items-center justify-between mb-3">
          <div class="flex items-center gap-2">
            {#if travelAnalysis.recommendedMethod}
              {@const RecommendedIcon = getTravelMethodIcon(travelAnalysis.recommendedMethod)}
              <div class={cn("p-2 rounded-lg", getTravelMethodColor(travelAnalysis.recommendedMethod))}>
                <RecommendedIcon class="w-4 h-4" />
              </div>
            {/if}
            <div>
              <div class="font-semibold text-blue-700 dark:text-blue-300">
                Recommended: {travelAnalysis.recommendedMethod}
              </div>
              <div class="text-sm text-blue-600 dark:text-blue-400">
                {formatPrice(travelAnalysis.recommendedCost)} • {Math.round(travelAnalysis.distance)} miles
              </div>
            </div>
          </div>
          
          <Badge variant="secondary" class="bg-blue-100 text-blue-700 border-blue-300">
            Best Option
          </Badge>
        </div>
        
        {#if travelAnalysis.recommendationReason}
          <p class="text-sm text-blue-600 dark:text-blue-400">
            {travelAnalysis.recommendationReason}
          </p>
        {/if}
      </div>

      {#if !compact}
        <!-- Detailed Analysis Tabs -->
        <Tabs.Root bind:value={activeTab} class="w-full">
          <Tabs.List class="grid w-full grid-cols-3">
            <Tabs.Trigger value="overview">Overview</Tabs.Trigger>
            <Tabs.Trigger value="options">Options</Tabs.Trigger>
            <Tabs.Trigger value="logistics">Logistics</Tabs.Trigger>
          </Tabs.List>

          <!-- Overview Tab -->
          <Tabs.Content value="overview" class="space-y-4">
            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <!-- Driving Option -->
              {#if travelAnalysis.drivingOption}
                <Card.Root class="p-4">
                  <div class="flex items-center gap-3 mb-3">
                    <Car class="w-5 h-5 text-blue-600" />
                    <h4 class="font-semibold">Driving</h4>
                  </div>
                  
                  <div class="space-y-2 text-sm">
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
                    <div class="flex justify-between border-t pt-2 font-semibold">
                      <span>Total Cost:</span>
                      <span>{formatPrice(travelAnalysis.drivingOption.totalCost)}</span>
                    </div>
                  </div>
                  
                  {#if travelAnalysis.drivingOption.requiresOvernight}
                    <div class="mt-3 flex items-center gap-2 text-sm text-orange-600 dark:text-orange-400">
                      <Hotel class="w-4 h-4" />
                      <span>Overnight stay recommended</span>
                    </div>
                  {/if}
                </Card.Root>
              {/if}

              <!-- Flying Option -->
              {#if travelAnalysis.flightOption}
                <Card.Root class="p-4">
                  <div class="flex items-center gap-3 mb-3">
                    <Plane class="w-5 h-5 text-indigo-600" />
                    <h4 class="font-semibold">Flying</h4>
                  </div>
                  
                  <div class="space-y-2 text-sm">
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
                    <div class="flex justify-between border-t pt-2 font-semibold">
                      <span>Total Cost:</span>
                      <span>{formatPrice(travelAnalysis.flightOption.totalCost)}</span>
                    </div>
                  </div>
                </Card.Root>
              {/if}
            </div>

            <!-- Boat Shipping (if enabled) -->
            {#if showShipping && travelAnalysis.boatShippingCosts}
              <Card.Root class="p-4 bg-orange-50 dark:bg-orange-950/20 border-orange-200 dark:border-orange-800">
                <div class="flex items-center gap-3 mb-3">
                  <Ship class="w-5 h-5 text-orange-600" />
                  <h4 class="font-semibold text-orange-700 dark:text-orange-300">Boat Shipping</h4>
                </div>
                
                <div class="space-y-2 text-sm">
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
                  <div class="flex justify-between border-t pt-2 font-semibold">
                    <span>Shipping Cost:</span>
                    <span>{formatPrice(travelAnalysis.boatShippingCosts.overlandCost)}</span>
                  </div>
                </div>
              </Card.Root>
            {/if}
          </Tabs.Content>

          <!-- Options Tab -->
          <Tabs.Content value="options" class="space-y-4">
            {#if travelAnalysis.flightOption?.flightOptions && travelAnalysis.flightOption.flightOptions.length > 0}
              <div>
                <h4 class="font-semibold mb-3 flex items-center gap-2">
                  <Plane class="w-4 h-4" />
                  Flight Options
                </h4>
                <div class="space-y-2">
                  {#each travelAnalysis.flightOption.flightOptions as flight}
                    <div class="p-3 border rounded-lg">
                      <div class="flex justify-between items-start mb-2">
                        <div>
                          <div class="font-medium">{flight.airline}</div>
                          <div class="text-sm text-muted-foreground">
                            {flight.fromAirport} → {flight.toAirport}
                          </div>
                        </div>
                        <div class="text-right">
                          <div class="font-semibold">{formatPrice(flight.price)}</div>
                          <div class="text-sm text-muted-foreground">{flight.duration}</div>
                        </div>
                      </div>
                      
                      <div class="flex items-center gap-4 text-sm text-muted-foreground">
                        <span>{new Date(flight.departureTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</span>
                        <ArrowRight class="w-3 h-3" />
                        <span>{new Date(flight.arrivalTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</span>
                        {#if flight.stops > 0}
                          <Badge variant="outline" class="text-xs">{flight.stops} stop{flight.stops > 1 ? 's' : ''}</Badge>
                        {:else}
                          <Badge variant="outline" class="text-xs bg-green-50 text-green-700 border-green-200">Direct</Badge>
                        {/if}
                      </div>
                    </div>
                  {/each}
                </div>
              </div>
            {/if}

            {#if travelAnalysis.drivingOption?.routeNotes && travelAnalysis.drivingOption.routeNotes.length > 0}
              <div>
                <h4 class="font-semibold mb-3 flex items-center gap-2">
                  <Car class="w-4 h-4" />
                  Driving Route Notes
                </h4>
                <ul class="space-y-1 text-sm">
                  {#each travelAnalysis.drivingOption.routeNotes as note}
                    <li class="flex items-start gap-2">
                      <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
                      {note}
                    </li>
                  {/each}
                </ul>
              </div>
            {/if}
          </Tabs.Content>

          <!-- Logistics Tab -->
          <Tabs.Content value="logistics" class="space-y-4">
            {#if travelAnalysis.logisticsNotes && travelAnalysis.logisticsNotes.length > 0}
              <div>
                <h4 class="font-semibold mb-3 flex items-center gap-2">
                  <Luggage class="w-4 h-4" />
                  Logistics Notes
                </h4>
                <ul class="space-y-2 text-sm">
                  {#each travelAnalysis.logisticsNotes as note}
                    <li class="flex items-start gap-2">
                      <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                      {note}
                    </li>
                  {/each}
                </ul>
              </div>
            {/if}

            {#if travelAnalysis.travelTips && travelAnalysis.travelTips.length > 0}
              <div>
                <h4 class="font-semibold mb-3 flex items-center gap-2">
                  <CheckCircle class="w-4 h-4" />
                  Travel Tips
                </h4>
                <ul class="space-y-2 text-sm">
                  {#each travelAnalysis.travelTips as tip}
                    <li class="flex items-start gap-2">
                      <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
                      {tip}
                    </li>
                  {/each}
                </ul>
              </div>
            {/if}

            {#if showShipping && travelAnalysis.boatShippingCosts}
              <div>
                <h4 class="font-semibold mb-3 flex items-center gap-2">
                  <Ship class="w-4 h-4" />
                  Shipping Requirements
                </h4>
                
                {#if travelAnalysis.boatShippingCosts.requirements.length > 0}
                  <div class="mb-4">
                    <h5 class="text-sm font-medium mb-2">Requirements:</h5>
                    <ul class="space-y-1 text-sm">
                      {#each travelAnalysis.boatShippingCosts.requirements as requirement}
                        <li class="flex items-start gap-2">
                          <AlertTriangle class="w-4 h-4 text-orange-500 mt-0.5 flex-shrink-0" />
                          {requirement}
                        </li>
                      {/each}
                    </ul>
                  </div>
                {/if}

                {#if travelAnalysis.boatShippingCosts.considerations.length > 0}
                  <div>
                    <h5 class="text-sm font-medium mb-2">Considerations:</h5>
                    <ul class="space-y-1 text-sm">
                      {#each travelAnalysis.boatShippingCosts.considerations as consideration}
                        <li class="flex items-start gap-2">
                          <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                          {consideration}
                        </li>
                      {/each}
                    </ul>
                  </div>
                {/if}
              </div>
            {/if}
          </Tabs.Content>
        </Tabs.Root>
      {/if}
      {/if}
    {/if}
  </Card.Content>
</Card.Root>
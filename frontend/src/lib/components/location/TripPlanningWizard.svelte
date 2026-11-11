<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { Route, AlertCircle, ArrowRight, ArrowLeft, Calculator, Globe, Navigation, CheckCircle } from '@lucide/svelte';
  import { onMount, untrack } from 'svelte';
  import apiService from '$lib/services/apiService';
  import {
    optimizeTrip as optimizeTripApi,
    saveOptimizedTrip as saveOptimizedTripApi
  } from '$lib/services/locationIntelligenceService';
  import { toastStore } from '$lib/stores/toastStore.svelte';
  import type { TripOptimizationDto } from '$lib/types/locationIntelligence';
  import type { BoatListing } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Dialog from '$lib/components/ui/dialog';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import StepSelectBoats from './trip-wizard/StepSelectBoats.svelte';
  import StepTripDetails from './trip-wizard/StepTripDetails.svelte';
  import StepReview from './trip-wizard/StepReview.svelte';

  interface Props {
    isOpen: boolean;
    onClose: () => void;
    initialBoats?: BoatListing[];
  }

  let { isOpen, onClose, initialBoats = [] }: Props = $props();

  let currentStep = $state(0);
  let selectedBoats = $state<BoatListing[]>([...untrack(() => initialBoats)]);
  let tripDetails = $state({
    startDate: new Date(),
    endDate: new Date(Date.now() + 7 * 24 * 60 * 60 * 1000), // 7 days from now
    travelers: 1,
    budget: 2000,
    preferredTravelMethod: 'auto', // 'auto', 'driving', 'flying'
    includeShipping: false,
    homeLocation: { latitude: 0, longitude: 0, city: '', state: '' }
  });
  
  let optimization = $state<TripOptimizationDto | null>(null);
  let isOptimizing = $state(false);
  let isSaving = $state(false);
  let tripName = $state('');
  let error = $state<string | null>(null);
  let searchQuery = $state('');
  let searchResults = $state<BoatListing[]>([]);
  let isSearching = $state(false);

  const steps = [
    { id: 'boats', title: 'Select Boats', description: 'Choose boats to visit' },
    { id: 'details', title: 'Trip Details', description: 'When and how you want to travel' },
    { id: 'optimize', title: 'Optimize Route', description: 'Get the best travel plan' },
    { id: 'review', title: 'Review & Book', description: 'Finalize your inspection trip' }
  ];

  onMount(() => {
    loadUserLocation();
  });

  async function loadUserLocation() {
    if ('geolocation' in navigator) {
      navigator.geolocation.getCurrentPosition(
        position => {
          tripDetails.homeLocation.latitude = position.coords.latitude;
          tripDetails.homeLocation.longitude = position.coords.longitude;
          reverseGeocode(position.coords.latitude, position.coords.longitude);
        },
        () => {
          // Fallback to IP-based location or user input
        }
      );
    }
  }

  async function reverseGeocode(lat: number, lon: number) {
    try {
      // Use browser's geolocation API with coordinates
      // Format the location based on lat/lon - use coordinates if detailed lookup isn't available
      // Try to use the backend API for nearby boat location data to infer general region
      const response = await apiService.get(`/api/listings/nearby?latitude=${lat}&longitude=${lon}&radiusKm=100&maxResults=1`);

      // /api/listings/nearby returns a PagedResult, not a bare array —
      // Array.isArray(response.data) was always false, so this never ran.
      const nearbyItems = (response.data as { items?: Array<{ city?: string; state?: string }> } | null)?.items ?? [];
      if (response.success && nearbyItems.length > 0) {
        // Use location info from nearest boat listing
        const nearestBoat = nearbyItems[0];
        if (nearestBoat.city && nearestBoat.state) {
          tripDetails.homeLocation.city = nearestBoat.city;
          tripDetails.homeLocation.state = nearestBoat.state;
          return;
        }
      }

      // Fallback: Use coordinates as display
      // Round to 2 decimal places for privacy and readability
      const latStr = lat.toFixed(2);
      const lonStr = lon.toFixed(2);
      tripDetails.homeLocation.city = `${latStr}, ${lonStr}`;
      tripDetails.homeLocation.state = 'Coordinates';

    } catch (err) {
      logger.error('Reverse geocoding failed:', err);
      // Final fallback: show coordinates
      tripDetails.homeLocation.city = `${lat.toFixed(2)}, ${lon.toFixed(2)}`;
      tripDetails.homeLocation.state = 'Coordinates';
    }
  }

  async function searchBoats() {
    if (!searchQuery.trim()) return;

    isSearching = true;
    error = null;

    try {
      // Search boats via the real listings API
      const searchRequest = {
        query: searchQuery,
        page: 1,
        pageSize: 20
      };

      // Use latitude/longitude for proximity search if available
      const lat = tripDetails.homeLocation.latitude;
      const lon = tripDetails.homeLocation.longitude;

      // First try nearby search if we have coordinates
      if (lat !== 0 && lon !== 0) {
        const nearbyResponse = await apiService.get(
          `/api/listings/nearby?latitude=${lat}&longitude=${lon}&radiusKm=${tripDetails.budget > 3000 ? 500 : 200}&maxResults=20`
        );

        if (nearbyResponse.success && nearbyResponse.data) {
          // PagedResult, not a bare array — read .items (was always []).
          const rawNearbyBoats = (nearbyResponse.data as { items?: Array<Record<string, unknown>> } | null)?.items ?? [];

          // Convert to BoatListing type
          const nearbyBoats = rawNearbyBoats.map((boat: Record<string, unknown>) => ({
            id: boat.id || boat.Id,
            make: boat.make || boat.Make || '',
            model: boat.model || boat.Model || '',
            year: boat.year || boat.Year || 0,
            price: boat.price || boat.Price || 0,
            city: boat.city || boat.City || '',
            state: boat.state || boat.State || '',
            title: boat.title || boat.Title || `${boat.year || boat.Year || ''} ${boat.make || boat.Make || ''} ${boat.model || boat.Model || ''}`.trim(),
            images: boat.images || boat.Images || [],
            latitude: boat.latitude || boat.Latitude || 0,
            longitude: boat.longitude || boat.Longitude || 0,
            ...boat
          // Spread of Record<string, unknown> can't structurally satisfy BoatListing's typed fields; the runtime data is correct, the type system can't prove it.
          })) as unknown as BoatListing[];

          if (searchQuery.trim()) {
            const query = searchQuery.toLowerCase();
            searchResults = nearbyBoats.filter((boat: BoatListing) =>
              (boat.make?.toLowerCase().includes(query)) ||
              (boat.model?.toLowerCase().includes(query)) ||
              (boat.city?.toLowerCase().includes(query)) ||
              (boat.state?.toLowerCase().includes(query)) ||
              (boat.title?.toLowerCase().includes(query))
            );
          } else {
            searchResults = nearbyBoats;
          }

          if (searchResults.length > 0) {
            return;
          }
        }
      }

      // Fall back to general search API
      const response = await apiService.searchBoats(searchRequest);

      if (response.success && response.data) {
        // Handle PagedResult<Boat> structure
        const result = response.data;
        let rawBoats: unknown[] = [];

        if (result.items) {
          rawBoats = result.items;
        } else if (Array.isArray(result)) {
          rawBoats = result;
        }

        // Convert to BoatListing type - map common fields
        const boats = rawBoats.map((rawBoat: unknown) => {
          const boat = rawBoat as Record<string, unknown>;
          const loc = boat.Location as Record<string, unknown> | undefined;
          return {
            id: boat.id || boat.Id,
            make: boat.make || boat.Make || '',
            model: boat.model || boat.Model || '',
            year: boat.year || boat.Year || 0,
            price: boat.price || boat.Price || 0,
            city: boat.city || boat.City || loc?.city || loc?.City || '',
            state: boat.state || boat.State || loc?.state || loc?.State || '',
            title: boat.title || boat.Title || `${boat.year || boat.Year || ''} ${boat.make || boat.Make || ''} ${boat.model || boat.Model || ''}`.trim(),
            images: boat.images || boat.Images || [],
            latitude: boat.latitude || boat.Latitude || 0,
            longitude: boat.longitude || boat.Longitude || 0,
            ...boat
          };
        // Same casing-bridge constraint as above; runtime types match BoatListing.
        }) as unknown as BoatListing[];

        // Filter results that match the search query
        const query = searchQuery.toLowerCase();
        searchResults = boats.filter((boat: BoatListing) =>
          (boat.make?.toLowerCase().includes(query)) ||
          (boat.model?.toLowerCase().includes(query)) ||
          (boat.city?.toLowerCase().includes(query)) ||
          (boat.state?.toLowerCase().includes(query)) ||
          (boat.title?.toLowerCase().includes(query)) ||
          (`${boat.year}`.includes(query))
        );

        // If no filtered results, show all results
        if (searchResults.length === 0 && boats.length > 0) {
          searchResults = boats.slice(0, 20);
        }
      }
    } catch (err) {
      logger.error('Boat search failed:', err);
      error = err instanceof Error ? err.message : 'Search failed';
      searchResults = [];
    } finally {
      isSearching = false;
    }
  }

  function addBoat(boat: BoatListing) {
    if (!selectedBoats.find(b => b.id === boat.id)) {
      selectedBoats = [...selectedBoats, boat];
    }
  }

  function removeBoat(boatId: number) {
    selectedBoats = selectedBoats.filter(b => b.id !== boatId);
  }

  async function optimizeTrip() {
    if (selectedBoats.length < 2) {
      error = 'Please select at least 2 boats for trip optimization';
      return;
    }

    isOptimizing = true;
    error = null;

    const methodMap: Record<string, 'Driving' | 'Flying' | 'Auto'> = {
      driving: 'Driving',
      flying: 'Flying',
      auto: 'Auto'
    };

    try {
      optimization = await optimizeTripApi({
        boatIds: selectedBoats.map(b => b.id),
        userLatitude: tripDetails.homeLocation.latitude,
        userLongitude: tripDetails.homeLocation.longitude,
        startCity: tripDetails.homeLocation.city || undefined,
        startState: tripDetails.homeLocation.state || undefined,
        returnToStart: true,
        tripDate: tripDetails.startDate instanceof Date ? tripDetails.startDate.toISOString() : undefined,
        travelers: tripDetails.travelers,
        preferredMethod: methodMap[tripDetails.preferredTravelMethod] ?? 'Auto',
        budget: tripDetails.budget
      });
      currentStep = 3; // Move to review step
    } catch (err) {
      logger.error('Trip optimization failed:', err);
      error = err instanceof Error ? err.message : 'Failed to optimize trip';
    } finally {
      isOptimizing = false;
    }
  }

  /**
   * Persist the optimized trip (POST optimized-trips), then close. Replaces
   * the old "Complete" button that just dismissed the dialog and threw the
   * whole plan away.
   */
  async function completeTrip() {
    if (!optimization) {
      onClose();
      return;
    }

    isSaving = true;
    error = null;

    try {
      const defaultName = `Inspection Trip — ${selectedBoats.length} boats`;
      await saveOptimizedTripApi({
        name: (tripName.trim() || defaultName).slice(0, 100),
        optimization,
        tripDate: tripDetails.startDate instanceof Date ? tripDetails.startDate.toISOString() : undefined
      });
      toastStore.success('Trip saved', 'Your inspection trip plan has been saved.');
      onClose();
    } catch (err) {
      logger.error('Save trip failed:', err);
      error = err instanceof Error ? err.message : 'Failed to save trip plan';
    } finally {
      isSaving = false;
    }
  }

  function nextStep() {
    if (currentStep < steps.length - 1) {
      currentStep++;
    }
  }

  function prevStep() {
    if (currentStep > 0) {
      currentStep--;
    }
  }

  function canProceed(): boolean {
    switch (currentStep) {
      case 0: return selectedBoats.length >= 2;
      case 1: return tripDetails.startDate && tripDetails.endDate && tripDetails.budget > 0;
      case 2: return true;
      case 3: return optimization !== null;
      default: return false;
    }
  }

</script>

<Dialog.Root open={isOpen} onOpenChange={onClose}>
  <Dialog.Content class="max-w-4xl max-h-[90vh] overflow-y-auto">
    <Dialog.Header>
      <Dialog.Title class="flex items-center gap-3">
        <div class="p-2 bg-gradient-to-br from-blue-100 to-indigo-100 dark:from-blue-950 dark:to-indigo-950 rounded-lg">
          <Route class="w-6 h-6 text-blue-600 dark:text-blue-400" />
        </div>
        Trip Planning Wizard
      </Dialog.Title>
      <Dialog.Description>
        Plan your optimal boat inspection trip with travel cost analysis and route optimization
      </Dialog.Description>
    </Dialog.Header>

    <!-- Step Progress -->
    <div class="mb-6">
      <div class="flex items-center justify-between">
        {#each steps as step, index}
          <div class="flex items-center {index < steps.length - 1 ? 'flex-1' : ''}">
            <div class={cn(
              "flex items-center justify-center w-8 h-8 rounded-full border-2 text-sm font-medium",
              index <= currentStep 
                ? "bg-blue-600 border-blue-600 text-white" 
                : "border-gray-300 text-gray-500"
            )}>
              {index < currentStep ? '✓' : index + 1}
            </div>
            <div class="ml-3">
              <div class={cn(
                "text-sm font-medium",
                index <= currentStep ? "text-blue-600" : "text-gray-500"
              )}>
                {step.title}
              </div>
              <div class="text-xs text-gray-500">{step.description}</div>
            </div>
            {#if index < steps.length - 1}
              <div class={cn(
                "flex-1 h-0.5 mx-4",
                index < currentStep ? "bg-blue-600" : "bg-gray-300"
              )}></div>
            {/if}
          </div>
        {/each}
      </div>
    </div>

    <!-- Step Content -->
    <div class="space-y-6">
      <!-- Step 1: Select Boats -->
      {#if currentStep === 0}
        <StepSelectBoats
          {selectedBoats}
          {searchResults}
          {searchQuery}
          {isSearching}
          onSearchQueryChange={(q) => (searchQuery = q)}
          onSearch={searchBoats}
          onAddBoat={addBoat}
          onRemoveBoat={removeBoat}
        />
      {/if}

      <!-- Step 2: Trip Details -->
      {#if currentStep === 1}
        <StepTripDetails bind:tripDetails />
      {/if}

      <!-- Step 3: Optimize Route -->
      {#if currentStep === 2}
        <Card.Root>
          <Card.Header>
            <Card.Title class="flex items-center gap-2">
              <Navigation class="w-5 h-5" />
              Route Optimization
            </Card.Title>
            <Card.Description>
              We'll find the best route and travel options for your boat inspection trip
            </Card.Description>
          </Card.Header>
          <Card.Content class="space-y-4">
            {#if isOptimizing}
              <div class="text-center py-12">
                <LoadingSpinner size="lg" />
                <h4 class="text-lg font-semibold mt-4">Optimizing Your Trip</h4>
                <p class="text-muted-foreground">
                  Analyzing travel costs, routes, and timing for {selectedBoats.length} boats...
                </p>
              </div>
            {:else}
              <div class="text-center py-8">
                <Globe class="w-16 h-16 mx-auto mb-4 text-blue-600" />
                <h4 class="text-lg font-semibold mb-2">Ready to Optimize</h4>
                <p class="text-muted-foreground mb-6">
                  Click below to generate the optimal route for visiting your selected boats
                </p>
                <Button.Root onclick={optimizeTrip} size="lg">
                  <Calculator class="w-5 h-5 mr-2" />
                  Optimize My Trip
                </Button.Root>
              </div>
            {/if}

            {#if error}
              <div class="p-4 bg-red-50 dark:bg-red-950/20 border border-red-200 dark:border-red-800 rounded-lg">
                <div class="flex items-center gap-2 text-red-700 dark:text-red-300">
                  <AlertCircle class="w-5 h-5" />
                  <span class="font-medium">Optimization Failed</span>
                </div>
                <p class="text-red-600 dark:text-red-400 text-sm mt-1">{error}</p>
              </div>
            {/if}
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Step 4: Review & Book -->
      {#if currentStep === 3 && optimization}
        <div class="mb-4">
          <label for="trip-name" class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1">
            Trip name
          </label>
          <input
            id="trip-name"
            type="text"
            bind:value={tripName}
            maxlength="100"
            placeholder="Inspection Trip — {selectedBoats.length} boats"
            class="w-full rounded-md border border-input bg-background px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500"
          />
          <p class="text-xs text-muted-foreground mt-1">Saved to your trips for later reference.</p>
        </div>
        <StepReview {optimization} />
      {/if}
    </div>

    <!-- Navigation -->
    <div class="flex justify-between pt-6 border-t">
      <Button.Root
        variant="outline"
        onclick={prevStep}
        disabled={currentStep === 0}
      >
        <ArrowLeft class="w-4 h-4 mr-2" />
        Previous
      </Button.Root>

      <div class="flex gap-2">
        <Button.Root variant="outline" onclick={onClose}>
          Cancel
        </Button.Root>
        
        {#if currentStep === steps.length - 1}
          <Button.Root onclick={completeTrip} disabled={isSaving || !optimization}>
            {#if isSaving}
              <LoadingSpinner size="sm" class="mr-2" />
              Saving...
            {:else}
              <CheckCircle class="w-4 h-4 mr-2" />
              Complete
            {/if}
          </Button.Root>
        {:else if currentStep === 2}
          <Button.Root
            onclick={optimizeTrip}
            disabled={!canProceed() || isOptimizing}
          >
            {#if isOptimizing}
              <LoadingSpinner size="sm" class="mr-2" />
              Optimizing...
            {:else}
              <Calculator class="w-4 h-4 mr-2" />
              Optimize Trip
            {/if}
          </Button.Root>
        {:else}
          <Button.Root
            onclick={nextStep}
            disabled={!canProceed()}
          >
            Next
            <ArrowRight class="w-4 h-4 ml-2" />
          </Button.Root>
        {/if}
      </div>
    </div>
  </Dialog.Content>
</Dialog.Root>
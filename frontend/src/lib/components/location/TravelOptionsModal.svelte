<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { MapPin, Calculator, AlertTriangle, CheckCircle, BookOpen, Navigation } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import apiService from '$lib/services/apiService';
  import type { TravelAnalysisDto } from '$lib/types/locationIntelligence';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Button from '$lib/components/ui/button';
  import * as Tabs from '$lib/components/ui/tabs';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';
  import OverviewTab from './TravelOptionsModal/OverviewTab.svelte';
  import DrivingTab from './TravelOptionsModal/DrivingTab.svelte';
  import FlyingTab from './TravelOptionsModal/FlyingTab.svelte';
  import LogisticsTab from './TravelOptionsModal/LogisticsTab.svelte';
  import {
    getTravelMethodIcon,
    getTravelMethodColor,
    calculateAdjustedCost
  } from './TravelOptionsModal/helpers';

  interface Props {
    isOpen: boolean;
    onClose: () => void;
    boatId: number;
    boatTitle?: string;
    boatLocation?: string;
    userLocation?: { lat: number; lon: number } | null;
  }

  let {
    isOpen,
    onClose,
    boatId,
    boatTitle = '',
    boatLocation = '',
    userLocation = null
  }: Props = $props();

  let travelAnalysis = $state<TravelAnalysisDto | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let activeTab = $state('overview');
  let selectedTravelDate = $state(new Date());
  let travelers = $state(1);
  let isSaving = $state(false);
  let saveSuccess = $state(false);
  let travelNotes = $state('');

  onMount(() => {
    if (isOpen && boatId) {
      loadTravelAnalysis();
    }
  });

  $effect(() => {
    if (isOpen && boatId) {
      loadTravelAnalysis();
    }
  });

  async function loadTravelAnalysis() {
    isLoading = true;
    error = null;

    try {
      const params = userLocation ? {
        userLatitude: userLocation.lat,
        userLongitude: userLocation.lon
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

  async function saveTravelPlan() {
    if (!travelAnalysis) return;

    isSaving = true;
    saveSuccess = false;

    try {
      const drivingDetailsJson = travelAnalysis.drivingOption ? JSON.stringify({
        distance: travelAnalysis.drivingOption.distance,
        duration: travelAnalysis.drivingOption.estimatedTimeHours,
        fuelCost: travelAnalysis.drivingOption.fuelCost,
        totalCost: travelAnalysis.drivingOption.totalCost
      }) : null;

      const flightDetailsJson = travelAnalysis.flightOption ? JSON.stringify({
        airport: travelAnalysis.flightOption.nearestAirport,
        flightCost: travelAnalysis.flightOption.estimatedFlightCost,
        totalCost: travelAnalysis.flightOption.totalCost
      }) : null;

      // Field names + types must match the backend SaveTravelPlanRequest exactly:
      // boatListingId (not boatId), and DrivingDetailsJson/FlightDetailsJson are
      // JSON STRINGS (not objects). boatLocation isn't a request field — it's
      // derived server-side from the listing. The previous payload sent boatId +
      // re-parsed objects, so the [Required] BoatListingId never bound and the
      // save failed / persisted empty.
      const travelPlan = {
        boatListingId: boatId,
        boatTitle: boatTitle,
        travelMethod: travelAnalysis.recommendedMethod,
        travelDate: selectedTravelDate instanceof Date
          ? selectedTravelDate.toISOString()
          : new Date(selectedTravelDate).toISOString(),
        drivingDetailsJson: drivingDetailsJson,
        flightDetailsJson: flightDetailsJson,
        notes: travelNotes,
        estimatedCost: calculateAdjustedCost(travelAnalysis.recommendedCost, travelers),
        travelers: travelers
      };

      const response = await apiService.saveTravelPlan(travelPlan);

      if (response.success) {
        saveSuccess = true;
        setTimeout(() => {
          saveSuccess = false;
        }, 3000);
      } else {
        error = response.error || 'Failed to save travel plan';
      }
    } catch (err) {
      logger.error('Error saving travel plan:', err);
      error = err instanceof Error ? err.message : 'Failed to save travel plan';
    } finally {
      isSaving = false;
    }
  }
</script>

<Dialog.Root open={isOpen} onOpenChange={onClose}>
  <Dialog.Content class="max-w-4xl max-h-[90vh] overflow-hidden flex flex-col">
    <Dialog.Header class="flex-shrink-0">
      <Dialog.Title class="flex items-center gap-3">
        <div class="p-2 bg-gradient-to-br from-blue-100 to-indigo-100 dark:from-blue-950 dark:to-indigo-950 rounded-lg">
          <Navigation class="w-6 h-6 text-blue-600 dark:text-blue-400" />
        </div>
        <div>
          <span>Travel Options</span>
          {#if boatTitle}
            <div class="text-sm font-normal text-muted-foreground">{boatTitle}</div>
          {/if}
        </div>
      </Dialog.Title>
      <Dialog.Description>
        {#if boatLocation}
          Comprehensive travel analysis for your trip to {boatLocation}
        {:else}
          Comprehensive travel analysis for your boat inspection trip
        {/if}
      </Dialog.Description>
    </Dialog.Header>

    <!-- Travel Preferences -->
    <div class="flex-shrink-0 p-4 bg-gray-50 dark:bg-gray-900 rounded-lg mb-4">
      <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
        <div class="space-y-1">
          <label for="travel-date" class="text-sm font-medium">Travel Date</label>
          <input
            id="travel-date"
            type="date"
            bind:value={selectedTravelDate}
            class="w-full px-3 py-2 border border-gray-300 rounded-md text-sm"
          />
        </div>
        <div class="space-y-1">
          <label for="travelers-count" class="text-sm font-medium">Travelers</label>
          <input
            id="travelers-count"
            type="number"
            min="1"
            max="10"
            bind:value={travelers}
            class="w-full px-3 py-2 border border-gray-300 rounded-md text-sm"
          />
        </div>
        <div class="flex items-end">
          <Button.Root onclick={loadTravelAnalysis} disabled={isLoading} size="sm">
            {#if isLoading}
              <LoadingSpinner size="sm" class="mr-2" />
            {:else}
              <Calculator class="w-4 h-4 mr-2" />
            {/if}
            Recalculate
          </Button.Root>
        </div>
      </div>
    </div>

    <div class="flex-1 overflow-y-auto">
      {#if isLoading}
        <div class="flex items-center justify-center py-12">
          <LoadingSpinner size="lg" />
          <span class="ml-3 text-lg">Analyzing travel options...</span>
        </div>
      {:else if error}
        <div class="text-center py-12">
          <AlertTriangle class="w-16 h-16 text-red-500 mx-auto mb-4" />
          <h3 class="text-xl font-semibold text-red-700 dark:text-red-300 mb-2">
            Error Loading Travel Options
          </h3>
          <p class="text-red-600 dark:text-red-400 mb-4">{error}</p>
          <Button.Root onclick={loadTravelAnalysis}>
            Try Again
          </Button.Root>
        </div>
      {:else if !travelAnalysis}
        <div class="text-center py-12 text-muted-foreground">
          <MapPin class="w-16 h-16 mx-auto mb-4" />
          <p>No travel analysis available</p>
        </div>
      {:else}
        <!-- Recommended Option -->
        <div class="mb-6 p-4 bg-gradient-to-r from-blue-50 to-indigo-50 dark:from-blue-950/30 dark:to-indigo-950/30 rounded-xl border border-blue-200 dark:border-blue-800">
          <div class="flex items-center justify-between mb-3">
            <div class="flex items-center gap-3">
              {#if travelAnalysis.recommendedMethod}
                {@const RecommendedIcon = getTravelMethodIcon(travelAnalysis.recommendedMethod)}
                <div class={cn("p-3 rounded-lg", getTravelMethodColor(travelAnalysis.recommendedMethod))}>
                  <RecommendedIcon class="w-6 h-6" />
                </div>
              {/if}
              <div>
                <div class="font-semibold text-blue-700 dark:text-blue-300 text-lg">
                  Recommended: {travelAnalysis.recommendedMethod}
                </div>
                <div class="text-blue-600 dark:text-blue-400">
                  {formatPrice(calculateAdjustedCost(travelAnalysis.recommendedCost, travelers))} • {Math.round(travelAnalysis.distance)} miles
                </div>
              </div>
            </div>

            <Badge class="bg-blue-100 text-blue-700 border-blue-300 px-3 py-1">
              Best Option
            </Badge>
          </div>

          {#if travelAnalysis.recommendationReason}
            <p class="text-blue-600 dark:text-blue-400">
              {travelAnalysis.recommendationReason}
            </p>
          {/if}
        </div>

        <!-- Detailed Analysis Tabs -->
        <Tabs.Root bind:value={activeTab} class="w-full">
          <Tabs.List class="grid w-full grid-cols-4">
            <Tabs.Trigger value="overview">Overview</Tabs.Trigger>
            <Tabs.Trigger value="driving">Driving</Tabs.Trigger>
            <Tabs.Trigger value="flying">Flying</Tabs.Trigger>
            <Tabs.Trigger value="logistics">Logistics</Tabs.Trigger>
          </Tabs.List>

          <Tabs.Content value="overview" class="space-y-4">
            <OverviewTab {travelAnalysis} {travelers} />
          </Tabs.Content>

          <Tabs.Content value="driving" class="space-y-4">
            <DrivingTab {travelAnalysis} />
          </Tabs.Content>

          <Tabs.Content value="flying" class="space-y-4">
            <FlyingTab {travelAnalysis} {travelers} />
          </Tabs.Content>

          <Tabs.Content value="logistics" class="space-y-4">
            <LogisticsTab {travelAnalysis} />
          </Tabs.Content>
        </Tabs.Root>
      {/if}
    </div>

    <!-- Notes Section -->
    {#if travelAnalysis}
      <div class="flex-shrink-0 pt-4 border-t">
        <label for="travel-notes" class="block text-sm font-medium mb-2">Travel Notes (optional)</label>
        <textarea
          id="travel-notes"
          bind:value={travelNotes}
          placeholder="Add any notes about your travel plans..."
          class="w-full px-3 py-2 border border-gray-300 rounded-md text-sm resize-none"
          rows="2"
        ></textarea>
      </div>
    {/if}

    <!-- Success Message -->
    {#if saveSuccess}
      <div class="flex-shrink-0 p-3 bg-green-50 dark:bg-green-950/30 border border-green-200 dark:border-green-800 rounded-lg">
        <div class="flex items-center gap-2 text-green-700 dark:text-green-300">
          <CheckCircle class="w-5 h-5" />
          <span class="font-medium">Travel plan saved successfully!</span>
        </div>
      </div>
    {/if}

    <!-- Footer Actions -->
    <div class="flex-shrink-0 flex justify-end gap-2 pt-4 border-t">
      <Button.Root variant="outline" onclick={onClose}>
        Close
      </Button.Root>
      {#if travelAnalysis}
        <Button.Root onclick={saveTravelPlan} disabled={isSaving}>
          {#if isSaving}
            <LoadingSpinner size="sm" class="mr-2" />
            Saving...
          {:else}
            <BookOpen class="w-4 h-4 mr-2" />
            Save Travel Plan
          {/if}
        </Button.Root>
      {/if}
    </div>
  </Dialog.Content>
</Dialog.Root>

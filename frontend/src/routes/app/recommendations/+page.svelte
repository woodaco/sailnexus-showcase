<script lang="ts">
  import { pageEntrance } from '$lib/actions/pageEntrance';
  import { onDestroy } from 'svelte';
  import { browser } from '$app/environment';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { goto } from '$app/navigation';
  import { FeatureGate } from '$lib/components/subscription';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { RecommendationSortBy, type BoatRecommendationDto, type RecommendationResult, type RecommendationSortByValue } from '$lib/types/recommendations';
  import RecommendationFilters from '$lib/components/recommendations/RecommendationFilters.svelte';
  import { signalrService } from '$lib/services/signalrService.svelte';
  import { HubConnectionState } from '@microsoft/signalr';
  import {
    Target, BarChart3, Lightbulb, Compass, Activity
  } from '@lucide/svelte';
  import * as Button from '$lib/components/ui/button';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Tabs from '$lib/components/ui/tabs';
  import TripPlanningWizard from '$lib/components/location/TripPlanningWizard.svelte';
  import TravelOptionsModal from '$lib/components/location/TravelOptionsModal.svelte';
  import { logger } from '$lib/utils/logger';
  import { recordListPath } from '$lib/utils/lastListPath';
  import { getPersonalizedRecommendations, trackUserInteraction } from '$lib/services/recommendationService';
  import { apiService } from '$lib/services/apiService';
  import type { LocationScoreDto } from '$lib/types/locationIntelligence';
  import { LocalStorageKeys } from '$lib/constants/localStorage';

  import PageHeader from './sections/PageHeader.svelte';
  import RecommendationsTab from './sections/RecommendationsTab.svelte';
  import LocationTab from './sections/LocationTab.svelte';
  import InsightsTab from './sections/InsightsTab.svelte';
  import AlternativesTab from './sections/AlternativesTab.svelte';
  import MarketContextTab from './sections/MarketContextTab.svelte';

  // State management
  let recommendations = $state<BoatRecommendationDto[]>([]);
  let recommendationResult = $state<RecommendationResult | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let selectedRecommendations = $state<Set<number>>(new Set());
  let favoriteRecommendations = $state<Set<number>>(new Set());
  let viewMode = $state<'grid' | 'list'>('grid');
  let showFilters = $state(false);
  let activeTab = $state('recommendations');
  let showTripWizard = $state(false);
  let showTravelModal = $state(false);
  let selectedBoatForTravel = $state<BoatRecommendationDto | null>(null);
  let userLocation = $state<{ lat: number; lon: number } | null>(null);
  let connectionStatus = $state<'connected' | 'connecting' | 'disconnected'>('disconnected');

  let locationScoresByBoatId = $state<Record<number, LocationScoreDto>>({});
  let lastFetchedScoreKey = $state<string>('');

  $effect(() => {
    const ids = recommendations
      .map((r) => r.boatId)
      .filter((id): id is number => typeof id === 'number');
    if (ids.length === 0) return;
    const key = ids.slice().sort((a, b) => a - b).join(',');
    if (key === lastFetchedScoreKey) return;
    const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
    if (!hasAuth) return;
    lastFetchedScoreKey = key;
    void apiService.getLocationScores(ids).then((res) => {
      if (res.success && res.data) {
        locationScoresByBoatId = res.data;
      }
    });
  });

  let registeredHandlers: Array<{ event: string; handler: (...args: unknown[]) => void }> = [];
  let realTimeUpdates = $state(true);
  let lastUpdateTime = $state<Date>(new Date());
  let showPersonalizationDetails = $state(false);

  let filters = $state<{
    minPrice: number | null;
    maxPrice: number | null;
    location: string;
    state: string;
    maxDistance: number;
    boatTypes: string[];
    makes: string[];
    minYear: number | null;
    maxYear: number | null;
    minLength: number | null;
    maxLength: number | null;
    count: number;
    sortBy: RecommendationSortByValue;
    includeSeasonalDeals: boolean;
    onlyHighRated: boolean;
    maxTravelCost: number | null;
  }>({
    minPrice: null,
    maxPrice: null,
    location: '',
    state: '',
    maxDistance: 500,
    boatTypes: [],
    makes: [],
    minYear: null,
    maxYear: null,
    minLength: null,
    maxLength: null,
    count: 20,
    sortBy: RecommendationSortBy.RECOMMENDATION_SCORE,
    includeSeasonalDeals: false,
    onlyHighRated: false,
    maxTravelCost: null
  });

  let hasInitializedRecommendations = false;

  $effect(() => {
    if (browser) {
      const recConn = signalrService.recommendationConnection;
      if (recConn?.state === HubConnectionState.Connected) {
        connectionStatus = 'connected';
      } else if (signalrService.isReconnecting) {
        connectionStatus = 'connecting';
      } else {
        connectionStatus = 'disconnected';
      }
    }
  });

  $effect(() => {
    if (browser && authStore.isReady && authStore.isAuthenticated && !hasInitializedRecommendations) {
      hasInitializedRecommendations = true;
      recordListPath(window.location.pathname + window.location.search);
      loadRecommendations();
      getUserLocation();
      setupSignalRConnection();
    }
  });

  onDestroy(() => {
    for (const { event, handler } of registeredHandlers) {
      signalrService.off(event, handler);
    }
    registeredHandlers = [];
  });

  async function getUserLocation() {
    if ('geolocation' in navigator) {
      try {
        const position = await new Promise<GeolocationPosition>((resolve, reject) => {
          navigator.geolocation.getCurrentPosition(resolve, reject, {
            enableHighAccuracy: true,
            timeout: 10000,
            maximumAge: 300000
          });
        });
        userLocation = {
          lat: position.coords.latitude,
          lon: position.coords.longitude
        };
      } catch (err) {
        logger.warn('Unable to get user location', { error: err instanceof Error ? err.message : String(err) });
      }
    }
  }

  async function loadRecommendations() {
    if (!authStore.user?.id) return;
    if (!subscriptionStore.isPro) return;

    isLoading = true;
    error = null;

    try {
      const queryParams = new URLSearchParams({
        count: filters.count.toString()
      });

      if (filters.minPrice !== null) queryParams.append('minPrice', filters.minPrice.toString());
      if (filters.maxPrice !== null) queryParams.append('maxPrice', filters.maxPrice.toString());
      if (filters.minLength !== null) queryParams.append('minLength', filters.minLength.toString());
      if (filters.maxLength !== null) queryParams.append('maxLength', filters.maxLength.toString());
      if (filters.minYear !== null) queryParams.append('minYear', filters.minYear.toString());
      if (filters.maxYear !== null) queryParams.append('maxYear', filters.maxYear.toString());
      if (filters.location) queryParams.append('location', filters.location);
      if (filters.state) queryParams.append('state', filters.state);
      if (filters.maxDistance) queryParams.append('maxDistance', filters.maxDistance.toString());
      if (filters.maxTravelCost !== null) queryParams.append('maxTravelCost', filters.maxTravelCost.toString());
      if (filters.sortBy) queryParams.append('sortBy', filters.sortBy);
      if (filters.includeSeasonalDeals) queryParams.append('includeSeasonalDeals', 'true');
      if (filters.onlyHighRated) queryParams.append('onlyHighRated', 'true');
      if (filters.makes?.length) filters.makes.forEach(make => queryParams.append('makes', make));
      if (filters.boatTypes?.length) filters.boatTypes.forEach(type => queryParams.append('boatTypes', type));

      const result = await getPersonalizedRecommendations(queryParams);
      recommendationResult = result;
      recommendations = result.recommendations;
      lastUpdateTime = new Date();
    } catch (err) {
      logger.error('Error loading recommendations:', err);
      error = err instanceof Error ? err.message : 'Failed to load recommendations';
    } finally {
      isLoading = false;
    }
  }

  async function handleFavoriteRecommendation(recommendation: BoatRecommendationDto) {
    const isFavorite = favoriteRecommendations.has(recommendation.boatId);

    try {
      const ok = await trackUserInteraction({
        boatListingId: recommendation.boatId,
        interactionType: isFavorite ? 'unfavorite' : 'favorite',
        properties: {
          source: 'recommendations',
          recommendationScore: recommendation.recommendationScore,
          matchScore: recommendation.matchScore
        }
      });

      if (ok) {
        if (isFavorite) {
          favoriteRecommendations.delete(recommendation.boatId);
        } else {
          favoriteRecommendations.add(recommendation.boatId);
        }
        favoriteRecommendations = new Set(favoriteRecommendations);
      }
    } catch (err) {
      logger.error('Error updating favorite:', err);
    }
  }

  async function handleCompareRecommendation(recommendation: BoatRecommendationDto) {
    const isSelected = selectedRecommendations.has(recommendation.boatId);

    try {
      await trackUserInteraction({
        boatListingId: recommendation.boatId,
        interactionType: isSelected ? 'remove_compare' : 'compare',
        properties: {
          source: 'recommendations',
          compareSet: Array.from(selectedRecommendations)
        }
      });

      if (isSelected) {
        selectedRecommendations.delete(recommendation.boatId);
      } else {
        selectedRecommendations.add(recommendation.boatId);
      }
      selectedRecommendations = new Set(selectedRecommendations);
    } catch (err) {
      logger.error('Error updating comparison:', err);
    }
  }

  async function handleViewRecommendation(recommendation: BoatRecommendationDto) {
    try {
      await trackUserInteraction({
        boatListingId: recommendation.boatId,
        interactionType: 'detailed_view',
        properties: {
          source: 'recommendations',
          recommendationScore: recommendation.recommendationScore,
          matchScore: recommendation.matchScore
        }
      });

      goto(`/app/boat-listings/${recommendation.boatId}`);
    } catch (err) {
      logger.error('Error tracking view:', err);
      goto(`/app/boat-listings/${recommendation.boatId}`);
    }
  }

  async function setupSignalRConnection() {
    if (!authStore.token || !browser) return;

    try {
      connectionStatus = 'connecting';

      const registerHandler = (event: string, handler: (...args: unknown[]) => void) => {
        signalrService.on(event, handler);
        registeredHandlers.push({ event, handler });
      };

      registerHandler('PersonalizedRecommendations', (newRecommendations: unknown) => {
        if (realTimeUpdates) {
          const data = newRecommendations as RecommendationResult;
          recommendationResult = data;
          recommendations = data.recommendations;
          lastUpdateTime = new Date();
        }
      });

      registerHandler('NewRecommendationsAvailable', () => { /* toast handled globally */ });

      registerHandler('RecommendationScoreUpdate', (data: unknown) => {
        const update = data as { boatId: number; newScore: number; reason: string; timestamp: string };
        const recommendationIndex = recommendations.findIndex(r => r.boatId === update.boatId);
        if (recommendationIndex !== -1) {
          recommendations[recommendationIndex].recommendationScore = update.newScore;
          recommendations = [...recommendations];
        }
      });

      registerHandler('DealQualityUpdate', () => { /* future UI hook */ });
      registerHandler('MarketTrendsUpdate', () => { /* future UI hook */ });

      registerHandler('RecommendationError', (data: unknown) => {
        const errorData = data as { error: string; timestamp: string };
        logger.error('Recommendation error:', errorData.error);
        error = errorData.error;
      });

      const recConn = signalrService.recommendationConnection;
      if (recConn && recConn.state === HubConnectionState.Connected) {
        connectionStatus = 'connected';

        try {
          await signalrService.invoke('recommendationHub', 'RequestRecommendationsRefresh', {
            minPrice: filters.minPrice,
            maxPrice: filters.maxPrice,
            minLength: filters.minLength,
            maxLength: filters.maxLength,
            minYear: filters.minYear,
            maxYear: filters.maxYear,
            makes: filters.makes,
            boatTypes: filters.boatTypes,
            count: filters.count
          });
        } catch (err) {
          logger.error('Failed to request recommendations via SignalR:', err);
        }
      } else {
        connectionStatus = 'disconnected';
      }
    } catch (err) {
      logger.error('SignalR connection setup failed:', err);
      connectionStatus = 'disconnected';
    }
  }

  async function handleFiltersApply(newFilters: typeof filters) {
    filters = { ...newFilters };

    const recConn = signalrService.recommendationConnection;
    if (recConn?.state === HubConnectionState.Connected) {
      try {
        await signalrService.invoke('recommendationHub', 'RequestRecommendationsRefresh', {
          minPrice: filters.minPrice,
          maxPrice: filters.maxPrice,
          minLength: filters.minLength,
          maxLength: filters.maxLength,
          minYear: filters.minYear,
          maxYear: filters.maxYear,
          location: filters.location,
          state: filters.state,
          maxDistance: filters.maxDistance,
          maxTravelCost: filters.maxTravelCost,
          makes: filters.makes,
          boatTypes: filters.boatTypes,
          sortBy: filters.sortBy,
          includeSeasonalDeals: filters.includeSeasonalDeals,
          onlyHighRated: filters.onlyHighRated,
          count: filters.count
        });
      } catch (err) {
        logger.error('SignalR request failed, falling back to HTTP:', err);
        await loadRecommendations();
      }
    } else {
      await loadRecommendations();
    }
  }

  function handleFiltersReset() {
    filters = {
      minPrice: null,
      maxPrice: null,
      location: '',
      state: '',
      maxDistance: 500,
      boatTypes: [],
      makes: [],
      minYear: null,
      maxYear: null,
      minLength: null,
      maxLength: null,
      count: 20,
      sortBy: RecommendationSortBy.RECOMMENDATION_SCORE,
      includeSeasonalDeals: false,
      onlyHighRated: false,
      maxTravelCost: null
    };
    handleFiltersApply(filters);
  }

  // Each handler below calls trackUserInteraction (HTTP /api/recommendations/
  // interaction), which the backend already re-broadcasts over SignalR. The
  // previous client-side SignalR TrackInteraction call here produced a SECOND
  // interaction record per click (with a different interactionType string),
  // double-counting the learning signal — so it's gone.
  async function onView(rec: BoatRecommendationDto) {
    await handleViewRecommendation(rec);
  }

  async function onFavorite(rec: BoatRecommendationDto) {
    await handleFavoriteRecommendation(rec);
  }

  async function onCompare(rec: BoatRecommendationDto) {
    await handleCompareRecommendation(rec);
  }

  function handleSelectBoatForTravel(rec: BoatRecommendationDto) {
    selectedBoatForTravel = rec;
    showTravelModal = true;
  }
</script>

<svelte:head>
  <title>AI Recommendations — SailNexus</title>
  <meta name="description" content="Get personalized sailboat recommendations powered by advanced AI analysis" />
</svelte:head>

<FeatureGate feature="ai" fallback="lock">
<div data-testid="recommendations-page" class="min-h-screen bg-gradient-to-br from-ocean-50 via-white to-aqua-50 dark:from-gray-950 dark:via-gray-900 dark:to-ocean-950" use:pageEntrance>
  <div class="container-wide py-8">
    <PageHeader
      {connectionStatus}
      {isLoading}
      bind:realTimeUpdates
      recommendationsCount={recommendations.length}
      {lastUpdateTime}
      {recommendationResult}
      favoritesCount={favoriteRecommendations.size}
      {showPersonalizationDetails}
      onToggleFilters={() => (showFilters = !showFilters)}
      onRefresh={loadRecommendations}
      onSetPersonalizationDetails={(open) => (showPersonalizationDetails = open)}
    />

    <Tabs.Root bind:value={activeTab} class="space-y-6">
      <Tabs.List class="grid w-full grid-cols-5">
        <Tabs.Trigger data-testid="recommendations-tab-recommendations" value="recommendations" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200">
          <Target class="w-4 h-4 mr-2" />
          Recommendations
        </Tabs.Trigger>
        <Tabs.Trigger data-testid="recommendations-tab-location" value="location" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200">
          <Compass class="w-4 h-4 mr-2" />
          Location Intel
        </Tabs.Trigger>
        <Tabs.Trigger data-testid="recommendations-tab-insights" value="insights" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200">
          <Lightbulb class="w-4 h-4 mr-2" />
          Market Insights
        </Tabs.Trigger>
        <Tabs.Trigger data-testid="recommendations-tab-alternatives" value="alternatives" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200">
          <BarChart3 class="w-4 h-4 mr-2" />
          Alternatives
        </Tabs.Trigger>
        <Tabs.Trigger data-testid="recommendations-tab-context" value="context" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200">
          <Activity class="w-4 h-4 mr-2" />
          Market Context
        </Tabs.Trigger>
      </Tabs.List>

      {#if activeTab === 'recommendations'}
        <RecommendationsTab
          {isLoading}
          {error}
          {recommendations}
          {viewMode}
          {selectedRecommendations}
          {favoriteRecommendations}
          {locationScoresByBoatId}
          onLoad={loadRecommendations}
          onSetViewMode={(m) => (viewMode = m)}
          {onView}
          {onFavorite}
          {onCompare}
        />
      {/if}

      {#if activeTab === 'location'}
        <LocationTab
          {userLocation}
          {recommendations}
          onPlanTrip={() => (showTripWizard = true)}
          onSelectBoat={handleSelectBoatForTravel}
        />
      {/if}

      {#if activeTab === 'insights'}
        <InsightsTab {recommendationResult} />
      {/if}

      {#if activeTab === 'alternatives'}
        <AlternativesTab {recommendationResult} />
      {/if}

      {#if activeTab === 'context'}
        <MarketContextTab {recommendationResult} />
      {/if}
    </Tabs.Root>
  </div>
</div>

<TripPlanningWizard
  isOpen={showTripWizard}
  onClose={() => (showTripWizard = false)}
  initialBoats={recommendations.map(rec => ({
    id: rec.boatId,
    year: rec.year || 0,
    make: rec.make || '',
    model: rec.model || '',
    price: rec.price,
    city: rec.city || '',
    state: rec.state || '',
    country: rec.country || 'USA',
    latitude: rec.latitude,
    longitude: rec.longitude,
    lengthOverall: rec.lengthOverall,
    mainImageUrl: rec.mainImageUrl,
    imageCount: 1,
    dealScore: rec.dealScore || rec.recommendationScore || 0,
    lastUpdatedDate: new Date().toISOString(),
    hasPriceReduction: false,
    imageUrls: rec.mainImageUrl ? [rec.mainImageUrl] : [],
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString()
  }))}
/>

{#if showTravelModal && selectedBoatForTravel && userLocation}
  <TravelOptionsModal
    isOpen={showTravelModal}
    onClose={() => {
      showTravelModal = false;
      selectedBoatForTravel = null;
    }}
    boatId={selectedBoatForTravel.boatId}
    boatTitle="{selectedBoatForTravel.year} {selectedBoatForTravel.make} {selectedBoatForTravel.model}"
    boatLocation="{selectedBoatForTravel.city}, {selectedBoatForTravel.state}"
    {userLocation}
  />
{/if}

<Dialog.Root bind:open={showFilters}>
  <Dialog.Content class="max-w-4xl max-h-[90vh] overflow-y-auto">
    <Dialog.Header>
      <Dialog.Title>Advanced Recommendation Filters</Dialog.Title>
      <Dialog.Description>
        Fine-tune your personalized boat recommendations with advanced filtering options
      </Dialog.Description>
    </Dialog.Header>

    <div class="mt-4">
      <RecommendationFilters
        {filters}
        loading={isLoading}
        onApply={(newFilters) => {
          handleFiltersApply(newFilters);
          showFilters = false;
        }}
        onReset={() => {
          handleFiltersReset();
          showFilters = false;
        }}
      />
    </div>

    <Dialog.Footer>
      <Button.Root variant="outline" onclick={() => (showFilters = false)}>
        Cancel
      </Button.Root>
    </Dialog.Footer>
  </Dialog.Content>
</Dialog.Root>
</FeatureGate>

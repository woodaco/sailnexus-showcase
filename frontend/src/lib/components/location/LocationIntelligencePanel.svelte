<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { 
    Target,
    Map,
    Calculator,
    TrendingUp,
    Navigation,
    Users,
    DollarSign,
    Clock,
    Compass,
    Activity,
    Settings,
    RefreshCw,
    ChevronDown,
    ChevronUp,
    Eye,
    EyeOff,
    Info,
    AlertCircle,
    MapPin,
    Route,
    Star,
    Zap
  } from '@lucide/svelte';
  import { onMount, untrack } from 'svelte';
  import { browser } from '$app/environment';
  import { LocalStorageKeys } from '$lib/constants/localStorage';
  import apiService from '$lib/services/apiService';
  import type { 
    LocationScoreDto, 
    MarketHotspotDto, 
    TravelAnalysisDto,
    SeasonalLocationInsightsDto,
    UserLocationPreferencesDto 
  } from '$lib/types/locationIntelligence';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Tabs from '$lib/components/ui/tabs';
  import * as Collapsible from '$lib/components/ui/collapsible';
  import * as Select from '$lib/components/ui/select';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Progress from '$lib/components/ui/progress';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import TravelCostAnalyzer from './TravelCostAnalyzer.svelte';
  import LocationScoreCard from './LocationScoreCard.svelte';
  import TripPlanningWizard from './TripPlanningWizard.svelte';
  import MarketsTab from './panel/MarketsTab.svelte';
  import InsightsTab from './panel/InsightsTab.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    boatId?: number;
    userLocation?: { lat: number; lon: number } | null;
    compact?: boolean;
    defaultTab?: string;
  }

  let { 
    boatId, 
    userLocation = null, 
    compact = false,
    defaultTab = 'overview' 
  }: Props = $props();

  let activeTab = $state(untrack(() => defaultTab));
  let isCollapsed = $state(untrack(() => compact));
  let showTripWizard = $state(false);
  
  // Data states
  let locationScore = $state<LocationScoreDto | null>(null);
  let marketHotspots = $state<MarketHotspotDto[]>([]);
  let travelAnalysis = $state<TravelAnalysisDto | null>(null);
  let seasonalInsights = $state<SeasonalLocationInsightsDto | null>(null);
  let userPreferences = $state<UserLocationPreferencesDto | null>(null);
  
  // Loading states
  let isLoadingScore = $state(false);
  let isLoadingHotspots = $state(false);
  let isLoadingTravel = $state(false);
  let isLoadingInsights = $state(false);
  let isLoadingPreferences = $state(false);
  
  let error = $state<string | null>(null);

  onMount(() => {
    // /api/locationintelligence/* requires auth; skip outright for guests
    // so anon listing-page traffic doesn't fire 401 storms.
    const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
    if (hasAuth) {
      loadAllData();
    }
  });

  async function loadAllData() {
    await Promise.allSettled([
      loadUserPreferences(),
      boatId ? loadLocationScore() : Promise.resolve(),
      loadMarketHotspots(),
      boatId ? loadTravelAnalysis() : Promise.resolve(),
      loadSeasonalInsights()
    ]);
  }

  async function loadLocationScore() {
    if (!boatId) return;
    
    isLoadingScore = true;
    try {
      const response = await apiService.getLocationScores([boatId]);
      if (response.success && response.data && response.data[boatId]) {
        locationScore = response.data[boatId];
      }
    } catch (err) {
      logger.error('Error loading location score:', err);
    } finally {
      isLoadingScore = false;
    }
  }

  async function loadMarketHotspots() {
    isLoadingHotspots = true;
    try {
      // latitude/longitude are the keys GetMarketHotspotsRequest binds — the old
      // userLat/userLon were dropped, so hotspots were never scoped to the user.
      const params: { latitude?: number; longitude?: number } = {};
      if (userLocation) {
        params.latitude = userLocation.lat;
        params.longitude = userLocation.lon;
      }

      const response = await apiService.getMarketHotspots(params);
      if (response.success && response.data) {
        marketHotspots = response.data.items ?? [];
      }
    } catch (err) {
      logger.error('Error loading market hotspots:', err);
    } finally {
      isLoadingHotspots = false;
    }
  }

  async function loadTravelAnalysis() {
    if (!boatId) return;
    
    isLoadingTravel = true;
    try {
      const response = await apiService.getTravelAnalysis(boatId);
      if (response.success && response.data) {
        travelAnalysis = response.data;
      }
    } catch (err) {
      logger.error('Error loading travel analysis:', err);
    } finally {
      isLoadingTravel = false;
    }
  }

  async function loadSeasonalInsights() {
    isLoadingInsights = true;
    try {
      // Forward the user's coordinates so insights are scoped to their region
      // instead of always defaulting to Mid-Atlantic.
      const params: { latitude?: number; longitude?: number } = userLocation
        ? { latitude: userLocation.lat, longitude: userLocation.lon }
        : {};
      const response = await apiService.getSeasonalInsights(params);
      if (response.success && response.data) {
        seasonalInsights = response.data;
      }
    } catch (err) {
      logger.error('Error loading seasonal insights:', err);
    } finally {
      isLoadingInsights = false;
    }
  }

  async function loadUserPreferences() {
    isLoadingPreferences = true;
    try {
      const response = await apiService.getUserLocationPreferences();
      if (response.success && response.data) {
        userPreferences = response.data;
      }
    } catch (err) {
      logger.error('Error loading user preferences:', err);
    } finally {
      isLoadingPreferences = false;
    }
  }

  async function refreshAll() {
    error = null;
    await loadAllData();
  }

  function getTopMarketHotspots(): MarketHotspotDto[] {
    return marketHotspots
      .sort((a, b) => b.demandScore - a.demandScore)
      .slice(0, 3);
  }

  function formatLocationDistance(distance?: number): string {
    if (!distance) return 'Unknown';
    if (distance < 1) return `${Math.round(distance * 5280)} ft`;
    return `${Math.round(distance)} mi`;
  }

  // The effective location is whatever name (or coordinate fallback) the
  // panel is currently scoped to — surfaced so the user can see exactly
  // what region the insights are computed against.
  const effectiveLocationName = $derived.by<string | null>(() => {
    if (locationScore?.location) return locationScore.location;
    if (userPreferences?.homeCity) return userPreferences.homeCity;
    if (userLocation?.lat != null && userLocation?.lon != null) {
      return `${userLocation.lat.toFixed(3)}, ${userLocation.lon.toFixed(3)}`;
    }
    return null;
  });

  const effectiveLocationSource = $derived.by<string>(() => {
    if (locationScore?.location) return 'boat listing';
    if (userPreferences?.homeCity) return 'your home city preference';
    if (userLocation) return 'browser geolocation';
    return 'no location set';
  });
</script>

<Card.Root class={cn("w-full", compact && "max-w-md")}>
  <Card.Header class="pb-3">
    <div class="flex items-center justify-between">
      <div class="flex items-center gap-3">
        <div class="p-2 bg-gradient-to-br from-purple-100 to-pink-100 dark:from-purple-950 dark:to-pink-950 rounded-lg">
          <Compass class="w-5 h-5 text-purple-600 dark:text-purple-400" />
        </div>
        <div>
          <Card.Title class="text-lg">Location Intelligence</Card.Title>
          <Card.Description>
            Comprehensive geographic insights and travel analysis
          </Card.Description>
        </div>
      </div>
      
      <div class="flex items-center gap-2">
        <Button.Root 
          variant="outline" 
          size="sm" 
          onclick={refreshAll}
          disabled={isLoadingScore || isLoadingHotspots || isLoadingTravel}
        >
          <RefreshCw class="w-4 h-4" />
        </Button.Root>
        
        <Button.Root
          variant="outline"
          size="sm"
          onclick={() => isCollapsed = !isCollapsed}
        >
          {#if isCollapsed}
            <ChevronDown class="w-4 h-4" />
          {:else}
            <ChevronUp class="w-4 h-4" />
          {/if}
        </Button.Root>
      </div>
    </div>
  </Card.Header>

  <Collapsible.Root open={!isCollapsed}>
    <Collapsible.Content>
      <Card.Content class="space-y-6">
        <!-- Effective location strip — tells the user exactly which place
             these insights are anchored to (boat location, home city
             preference, or live coordinates) -->
        {#if effectiveLocationName}
          <div
            data-testid="effective-location-strip"
            class="flex items-center gap-2 rounded-md border border-purple-200/60 dark:border-purple-900/40 bg-purple-50/60 dark:bg-purple-950/20 px-3 py-2"
          >
            <MapPin class="w-4 h-4 text-purple-600 dark:text-purple-400 flex-shrink-0" aria-hidden="true" />
            <div class="min-w-0 flex-1">
              <div class="text-xs uppercase tracking-wide text-purple-700/80 dark:text-purple-300/80">
                Showing insights for
              </div>
              <div class="text-sm font-semibold text-purple-900 dark:text-purple-100 truncate">
                {effectiveLocationName}
              </div>
            </div>
            <span class="hidden md:inline text-xs text-purple-700/70 dark:text-purple-300/70 italic">
              source: {effectiveLocationSource}
            </span>
          </div>
        {/if}

        <!-- Quick Stats Overview -->
        <div class="grid grid-cols-2 md:grid-cols-4 gap-4">
          <div class="text-center p-3 bg-gradient-to-br from-blue-50 to-indigo-50 dark:from-blue-950/30 dark:to-indigo-950/30 rounded-lg">
            <Target class="w-6 h-6 mx-auto mb-2 text-blue-600" />
            <div class="text-lg font-bold">
              {locationScore ? Math.round(locationScore.overallScore) : '—'}
            </div>
            <div class="text-xs text-muted-foreground">Location Score</div>
          </div>
          
          <div class="text-center p-3 bg-gradient-to-br from-green-50 to-emerald-50 dark:from-green-950/30 dark:to-emerald-950/30 rounded-lg">
            <Activity class="w-6 h-6 mx-auto mb-2 text-green-600" />
            <div class="text-lg font-bold">{marketHotspots.length}</div>
            <div class="text-xs text-muted-foreground">Market Hotspots</div>
          </div>
          
          <div class="text-center p-3 bg-gradient-to-br from-orange-50 to-red-50 dark:from-orange-950/30 dark:to-red-950/30 rounded-lg">
            <DollarSign class="w-6 h-6 mx-auto mb-2 text-orange-600" />
            <div class="text-lg font-bold">
              {travelAnalysis ? formatPrice(travelAnalysis.recommendedCost) : '—'}
            </div>
            <div class="text-xs text-muted-foreground">Travel Cost</div>
          </div>
          
          <div class="text-center p-3 bg-gradient-to-br from-purple-50 to-pink-50 dark:from-purple-950/30 dark:to-pink-950/30 rounded-lg">
            <Clock class="w-6 h-6 mx-auto mb-2 text-purple-600" />
            <div class="text-lg font-bold">
              {seasonalInsights ? seasonalInsights.currentSeason : '—'}
            </div>
            <div class="text-xs text-muted-foreground">Season</div>
          </div>
        </div>

        <!-- Main Tabs -->
        <Tabs.Root bind:value={activeTab} class="w-full">
          <Tabs.List class="grid w-full grid-cols-4">
            <Tabs.Trigger value="overview">Overview</Tabs.Trigger>
            <Tabs.Trigger value="markets">Markets</Tabs.Trigger>
            <Tabs.Trigger value="travel">Travel</Tabs.Trigger>
            <Tabs.Trigger value="insights">Insights</Tabs.Trigger>
          </Tabs.List>

          <!-- Overview Tab -->
          <Tabs.Content value="overview" class="space-y-4">
            {#if boatId && locationScore}
              <!-- Location Score Summary -->
              <div class="space-y-3">
                <h4 class="font-semibold flex items-center gap-2">
                  <Target class="w-4 h-4" />
                  Location Assessment
                </h4>
                
                <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                  <div>
                    <div class="flex items-center justify-between mb-2">
                      <span class="text-sm">Overall Score</span>
                      <span class="font-semibold">{Math.round(locationScore.overallScore)}/100</span>
                    </div>
                    <Progress.Root value={locationScore.overallScore} class="h-2 bg-gradient-to-r from-blue-500 to-purple-500" />
                  </div>
                  
                  <div>
                    <div class="flex items-center justify-between mb-2">
                      <span class="text-sm">Accessibility</span>
                      <span class="font-semibold">{Math.round(locationScore.accessibilityScore)}/100</span>
                    </div>
                    <Progress.Root value={locationScore.accessibilityScore} class="h-2 bg-green-500" />
                  </div>
                </div>

                {#if locationScore.explanation}
                  <p class="text-sm text-muted-foreground">{locationScore.explanation}</p>
                {/if}

                {#if locationScore.positives && locationScore.positives.length > 0}
                  <div>
                    <h5 class="text-sm font-medium mb-2">Key Strengths</h5>
                    <div class="flex flex-wrap gap-1">
                      {#each locationScore.positives.slice(0, 3) as strength}
                        <Badge variant="secondary" class="text-xs">
                          {strength}
                        </Badge>
                      {/each}
                    </div>
                  </div>
                {/if}
              </div>
            {/if}

            <!-- Top Market Hotspots -->
            <div class="space-y-3">
              <h4 class="font-semibold flex items-center gap-2">
                <TrendingUp class="w-4 h-4" />
                Top Market Hotspots
              </h4>
              
              {#if isLoadingHotspots}
                <div class="flex items-center justify-center py-4">
                  <LoadingSpinner size="sm" />
                  <span class="ml-2 text-sm">Loading hotspots...</span>
                </div>
              {:else if getTopMarketHotspots().length > 0}
                <div class="space-y-2">
                  {#each getTopMarketHotspots() as hotspot}
                    <div class="flex items-center justify-between p-2 border rounded">
                      <div>
                        <div class="font-medium text-sm">{hotspot.location}</div>
                        <div class="text-xs text-muted-foreground">
                          {hotspot.activeListings} listings • Demand: {Math.round(hotspot.demandScore)}/100
                        </div>
                      </div>
                      <div class="text-right">
                        <div class="text-sm font-medium">{formatPrice(hotspot.averagePrice)}</div>
                        <Badge 
                          variant="outline" 
                          class={cn(
                            "text-xs",
                            hotspot.marketType === 'Hot Market' && "border-red-200 text-red-700",
                            hotspot.marketType === 'Balanced Market' && "border-yellow-200 text-yellow-700",
                            hotspot.marketType === 'Buyer\'s Market' && "border-green-200 text-green-700"
                          )}
                        >
                          {hotspot.marketType}
                        </Badge>
                      </div>
                    </div>
                  {/each}
                </div>
              {:else}
                <div class="text-center py-4 text-muted-foreground text-sm">
                  No market hotspots available
                </div>
              {/if}
            </div>

            <!-- Quick Actions -->
            <div class="space-y-3">
              <h4 class="font-semibold flex items-center gap-2">
                <Navigation class="w-4 h-4" />
                Quick Actions
              </h4>
              
              <div class="grid grid-cols-1 md:grid-cols-2 gap-2">
                <Button.Root 
                  variant="outline" 
                  onclick={() => showTripWizard = true}
                  class="h-auto py-3 flex items-center gap-2"
                >
                  <Route class="w-4 h-4" />
                  <span>Plan Trip</span>
                </Button.Root>
                
                <Button.Root 
                  variant="outline" 
                  onclick={() => activeTab = 'travel'}
                  class="h-auto py-3 flex items-center gap-2"
                >
                  <Calculator class="w-4 h-4" />
                  <span>Calculate Travel</span>
                </Button.Root>
              </div>
            </div>
          </Tabs.Content>

          <!-- Markets Tab -->
          <Tabs.Content value="markets" class="space-y-4">
            <MarketsTab {marketHotspots} isLoading={isLoadingHotspots} onReload={loadMarketHotspots} />
          </Tabs.Content>

          <!-- Travel Tab -->
          <Tabs.Content value="travel" class="space-y-4">
            {#if boatId}
              <TravelCostAnalyzer 
                {boatId} 
                userLatitude={userLocation?.lat}
                userLongitude={userLocation?.lon}
                compact={true}
                showShipping={true}
              />
            {:else}
              <div class="text-center py-8 text-muted-foreground">
                <Calculator class="w-12 h-12 mx-auto mb-4" />
                <p>Select a boat to see travel analysis</p>
              </div>
            {/if}
          </Tabs.Content>

          <!-- Insights Tab -->
          <Tabs.Content value="insights" class="space-y-4">
            <InsightsTab
              {seasonalInsights}
              {userPreferences}
              isLoading={isLoadingInsights}
              onReload={loadSeasonalInsights}
            />
          </Tabs.Content>
        </Tabs.Root>
      </Card.Content>
    </Collapsible.Content>
  </Collapsible.Root>
</Card.Root>

<!-- Trip Planning Wizard -->
<TripPlanningWizard 
  isOpen={showTripWizard}
  onClose={() => showTripWizard = false}
  initialBoats={[]}
/>
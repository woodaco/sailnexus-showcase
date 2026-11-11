<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { MapPin, Globe, Building, Search, Loader2 } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { cn } from '$lib/utils';
  import { searchMarinas as searchMarinasApi, searchLocations as searchLocationsApi } from '$lib/services/locationIntelligenceService';

  interface LocationData {
    city: string;
    state: string;
    country: string;
    marinaId?: number;
    marinaName?: string;
  }

  interface Props {
    location: LocationData;
    onchange: (location: LocationData) => void;
    disabled?: boolean;
    showMarinaSearch?: boolean;
  }

  let {
    location,
    onchange,
    disabled = false,
    showMarinaSearch = true
  }: Props = $props();

  // State
  let locationMode = $state<'manual' | 'marina' | 'location'>('manual');
  let marinaSearchQuery = $state('');
  let locationSearchQuery = $state('');
  let isSearchingMarina = $state(false);
  let isSearchingLocation = $state(false);
  let marinaResults = $state<Array<{ id: number; name: string; city: string; state: string; country: string; formattedLocation: string; listingCount: number }>>([]);
  let locationResults = $state<Array<{ city: string; state: string; country: string; formattedLocation: string; listingCount: number }>>([]);
  let showMarinaDropdown = $state(false);
  let showLocationDropdown = $state(false);
  let searchError = $state<string | null>(null);
  let searchTimeout: number | null = null;

  // Common US states
  const usStates = [
    'Alabama', 'Alaska', 'Arizona', 'Arkansas', 'California', 'Colorado', 'Connecticut', 'Delaware',
    'Florida', 'Georgia', 'Hawaii', 'Idaho', 'Illinois', 'Indiana', 'Iowa', 'Kansas', 'Kentucky',
    'Louisiana', 'Maine', 'Maryland', 'Massachusetts', 'Michigan', 'Minnesota', 'Mississippi',
    'Missouri', 'Montana', 'Nebraska', 'Nevada', 'New Hampshire', 'New Jersey', 'New Mexico',
    'New York', 'North Carolina', 'North Dakota', 'Ohio', 'Oklahoma', 'Oregon', 'Pennsylvania',
    'Rhode Island', 'South Carolina', 'South Dakota', 'Tennessee', 'Texas', 'Utah', 'Vermont',
    'Virginia', 'Washington', 'West Virginia', 'Wisconsin', 'Wyoming'
  ];

  // Common countries
  const countries = [
    'United States', 'Canada', 'United Kingdom', 'Australia', 'New Zealand',
    'France', 'Germany', 'Italy', 'Spain', 'Portugal', 'Greece', 'Croatia',
    'Netherlands', 'Sweden', 'Norway', 'Denmark', 'Mexico', 'Bahamas',
    'British Virgin Islands', 'Caribbean', 'Other'
  ];

  // Input class
  const inputClass = cn(
    "w-full px-3 py-2.5 rounded-lg border bg-background text-sm",
    "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
    "disabled:opacity-50 disabled:cursor-not-allowed border-input"
  );

  const selectClass = cn(inputClass, "appearance-none cursor-pointer");

  function updateField(field: keyof LocationData, value: string | number | undefined) {
    onchange({
      ...location,
      [field]: value
    });
  }

  function handleCityInput(e: Event) {
    const input = e.target as HTMLInputElement;
    updateField('city', input.value);
  }

  function handleStateChange(e: Event) {
    const select = e.target as HTMLSelectElement;
    updateField('state', select.value);
  }

  function handleCountryChange(e: Event) {
    const select = e.target as HTMLSelectElement;
    updateField('country', select.value);
    if (select.value !== 'United States') {
      updateField('state', '');
    }
  }

  function handleStateInput(e: Event) {
    const input = e.target as HTMLInputElement;
    updateField('state', input.value);
  }

  // Debounced search function
  function debounce(fn: (...args: unknown[]) => void, delay: number) {
    return (...args: unknown[]) => {
      if (searchTimeout) {
        clearTimeout(searchTimeout);
      }
      searchTimeout = window.setTimeout(() => fn(...args), delay);
    };
  }

  // Marina search with API integration
  async function searchMarinas() {
    if (marinaSearchQuery.length < 2) {
      marinaResults = [];
      showMarinaDropdown = false;
      return;
    }

    isSearchingMarina = true;
    searchError = null;

    try {
      marinaResults = await searchMarinasApi<typeof marinaResults[number]>(marinaSearchQuery, 20);
      showMarinaDropdown = true;
    } catch (error) {
      logger.error('Error searching marinas:', error);
      searchError = 'Failed to search marinas. Please try again.';
      marinaResults = [];
    } finally {
      isSearchingMarina = false;
    }
  }

  // Location search with API integration
  async function searchLocations() {
    if (locationSearchQuery.length < 2) {
      locationResults = [];
      showLocationDropdown = false;
      return;
    }

    isSearchingLocation = true;
    searchError = null;

    try {
      locationResults = await searchLocationsApi<typeof locationResults[number]>(locationSearchQuery, 20);
      showLocationDropdown = true;
    } catch (error) {
      logger.error('Error searching locations:', error);
      searchError = 'Failed to search locations. Please try again.';
      locationResults = [];
    } finally {
      isSearchingLocation = false;
    }
  }

  // Debounced versions
  const debouncedSearchMarinas = debounce(searchMarinas, 300);
  const debouncedSearchLocations = debounce(searchLocations, 300);

  function selectMarina(marina: typeof marinaResults[0]) {
    onchange({
      city: marina.city,
      state: marina.state,
      country: marina.country,
      marinaId: marina.id,
      marinaName: marina.name
    });
    showMarinaDropdown = false;
    marinaSearchQuery = marina.name;
  }

  function selectLocation(loc: typeof locationResults[0]) {
    onchange({
      city: loc.city,
      state: loc.state,
      country: loc.country,
      marinaId: undefined,
      marinaName: undefined
    });
    showLocationDropdown = false;
    locationSearchQuery = loc.formattedLocation;
  }

  function clearMarina() {
    onchange({
      ...location,
      marinaId: undefined,
      marinaName: undefined
    });
    marinaSearchQuery = '';
  }

  function clearLocation() {
    onchange({
      city: '',
      state: '',
      country: '',
      marinaId: undefined,
      marinaName: undefined
    });
    locationSearchQuery = '';
  }

  // Derived
  let isUSA = $derived(location.country === 'United States');
  let hasSelectedMarina = $derived(!!location.marinaId);

  // Cleanup timeout on component destroy
  $effect(() => {
    return () => {
      if (searchTimeout) {
        clearTimeout(searchTimeout);
      }
    };
  });
</script>

<div class="space-y-6">
  <!-- Mode Toggle -->
  {#if showMarinaSearch}
    <div class="grid grid-cols-3 gap-2 p-1 bg-muted rounded-lg">
      <button
        type="button"
        onclick={() => locationMode = 'manual'}
        disabled={disabled}
        class={cn(
          "flex items-center justify-center gap-2 px-3 py-2 rounded-md text-sm font-medium transition-colors",
          locationMode === 'manual'
            ? "bg-background shadow text-foreground"
            : "text-muted-foreground hover:text-foreground"
        )}
      >
        <Globe class="w-4 h-4" />
        <span class="hidden sm:inline">Enter Location</span>
        <span class="sm:hidden">Manual</span>
      </button>
      <button
        type="button"
        onclick={() => locationMode = 'location'}
        disabled={disabled}
        class={cn(
          "flex items-center justify-center gap-2 px-3 py-2 rounded-md text-sm font-medium transition-colors",
          locationMode === 'location'
            ? "bg-background shadow text-foreground"
            : "text-muted-foreground hover:text-foreground"
        )}
      >
        <Search class="w-4 h-4" />
        <span class="hidden sm:inline">Search Location</span>
        <span class="sm:hidden">Location</span>
      </button>
      <button
        type="button"
        onclick={() => locationMode = 'marina'}
        disabled={disabled}
        class={cn(
          "flex items-center justify-center gap-2 px-3 py-2 rounded-md text-sm font-medium transition-colors",
          locationMode === 'marina'
            ? "bg-background shadow text-foreground"
            : "text-muted-foreground hover:text-foreground"
        )}
      >
        <Building class="w-4 h-4" />
        <span class="hidden sm:inline">Search Marina</span>
        <span class="sm:hidden">Marina</span>
      </button>
    </div>
  {/if}

  <!-- Error Display -->
  {#if searchError}
    <div class="p-3 bg-destructive/10 border border-destructive/20 rounded-lg text-sm text-destructive">
      {searchError}
    </div>
  {/if}

  {#if locationMode === 'manual' || !showMarinaSearch}
    <!-- Manual Location Entry -->
    <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
      <!-- Country -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-1">
          <Globe class="w-4 h-4 text-muted-foreground" />
          Country <span class="text-destructive">*</span>
        </label>
        <select
          value={location.country}
          onchange={handleCountryChange}
          {disabled}
          class={selectClass}
        >
          <option value="">Select country</option>
          {#each countries as country}
            <option value={country}>{country}</option>
          {/each}
        </select>
      </div>

      <!-- State/Province -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-1">
          <MapPin class="w-4 h-4 text-muted-foreground" />
          {isUSA ? 'State' : 'State/Province'} <span class="text-destructive">*</span>
        </label>
        {#if isUSA}
          <select
            value={location.state}
            onchange={handleStateChange}
            {disabled}
            class={selectClass}
          >
            <option value="">Select state</option>
            {#each usStates as state}
              <option value={state}>{state}</option>
            {/each}
          </select>
        {:else}
          <input
            type="text"
            value={location.state}
            oninput={handleStateInput}
            {disabled}
            class={inputClass}
            placeholder="Enter state or province"
          />
        {/if}
      </div>

      <!-- City -->
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-1">
          <Building class="w-4 h-4 text-muted-foreground" />
          City <span class="text-destructive">*</span>
        </label>
        <input
          type="text"
          value={location.city}
          oninput={handleCityInput}
          {disabled}
          class={inputClass}
          placeholder="Enter city name"
        />
      </div>
    </div>

    <!-- Selected Marina (if any from previous search) -->
    {#if hasSelectedMarina}
      <Card.Root class="border-primary/20 bg-primary/5">
        <Card.Content class="p-3 flex items-center justify-between">
          <div class="flex items-center gap-2">
            <Building class="w-4 h-4 text-primary" />
            <span class="text-sm font-medium">{location.marinaName}</span>
          </div>
          <button
            type="button"
            onclick={clearMarina}
            disabled={disabled}
            class="text-xs text-muted-foreground hover:text-destructive transition-colors"
          >
            Clear marina
          </button>
        </Card.Content>
      </Card.Root>
    {/if}

  {:else if locationMode === 'location'}
    <!-- Location Search Mode -->
    <div class="space-y-4">
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-1">
          <Search class="w-4 h-4 text-muted-foreground" />
          Search for Location
        </label>
        <div class="relative">
          <input
            type="text"
            bind:value={locationSearchQuery}
            oninput={() => debouncedSearchLocations()}
            onfocus={() => { if (locationResults.length > 0) showLocationDropdown = true; }}
            {disabled}
            class={inputClass}
            placeholder="Start typing city or state name..."
          />
          {#if isSearchingLocation}
            <Loader2 class="absolute right-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground animate-spin" />
          {/if}
        </div>
      </div>

      <!-- Location Results Dropdown -->
      {#if showLocationDropdown}
        <div class="relative">
          <div class="absolute top-0 left-0 right-0 z-50 bg-card border rounded-lg shadow-lg max-h-64 overflow-y-auto">
            {#if locationResults.length > 0}
              {#each locationResults as loc (loc.formattedLocation)}
                <button
                  type="button"
                  onclick={() => selectLocation(loc)}
                  class="w-full p-3 text-left hover:bg-accent transition-colors border-b last:border-b-0"
                >
                  <div class="font-medium">{loc.formattedLocation}</div>
                  <div class="text-sm text-muted-foreground">
                    {loc.listingCount} boat{loc.listingCount !== 1 ? 's' : ''} available
                  </div>
                </button>
              {/each}
            {:else if locationSearchQuery.length >= 2 && !isSearchingLocation}
              <div class="p-4 text-center text-muted-foreground">
                <MapPin class="w-8 h-8 mx-auto mb-2 opacity-50" />
                <p class="text-sm">No locations found</p>
                <p class="text-xs mt-1">Try a different search or enter location manually</p>
              </div>
            {:else}
              <div class="p-4 text-center text-muted-foreground text-sm">
                Type at least 2 characters to search
              </div>
            {/if}
          </div>
        </div>
      {/if}

      <!-- Selected Location Display -->
      {#if location.city && location.state && location.country && locationMode === 'location'}
        <Card.Root class="border-green-200 dark:border-green-800 bg-green-50/50 dark:bg-green-950/20">
          <Card.Content class="p-4">
            <div class="flex items-start justify-between">
              <div>
                <div class="font-medium text-green-800 dark:text-green-200">
                  {location.city}, {location.state}
                </div>
                <div class="text-sm text-green-600 dark:text-green-400 mt-1">
                  {location.country}
                </div>
              </div>
              <button
                type="button"
                onclick={clearLocation}
                disabled={disabled}
                class="text-sm text-green-600 hover:text-green-800 dark:text-green-400 dark:hover:text-green-200"
              >
                Change
              </button>
            </div>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Fallback to manual entry -->
      {#if !location.city || !location.state || !location.country}
        <p class="text-xs text-muted-foreground">
          Can't find your location? <button
            type="button"
            onclick={() => locationMode = 'manual'}
            class="text-primary hover:underline"
          >
            Enter location manually
          </button>
        </p>
      {/if}
    </div>

  {:else}
    <!-- Marina Search Mode -->
    <div class="space-y-4">
      <div class="space-y-2">
        <label class="text-sm font-medium flex items-center gap-1">
          <Search class="w-4 h-4 text-muted-foreground" />
          Search for Marina
        </label>
        <div class="relative">
          <input
            type="text"
            bind:value={marinaSearchQuery}
            oninput={() => debouncedSearchMarinas()}
            onfocus={() => { if (marinaResults.length > 0) showMarinaDropdown = true; }}
            {disabled}
            class={inputClass}
            placeholder="Start typing marina name..."
          />
          {#if isSearchingMarina}
            <Loader2 class="absolute right-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground animate-spin" />
          {/if}
        </div>
      </div>

      <!-- Marina Results Dropdown -->
      {#if showMarinaDropdown}
        <div class="relative">
          <div class="absolute top-0 left-0 right-0 z-50 bg-card border rounded-lg shadow-lg max-h-64 overflow-y-auto">
            {#if marinaResults.length > 0}
              {#each marinaResults as marina (marina.id)}
                <button
                  type="button"
                  onclick={() => selectMarina(marina)}
                  class="w-full p-3 text-left hover:bg-accent transition-colors border-b last:border-b-0"
                >
                  <div class="font-medium">{marina.name}</div>
                  <div class="text-sm text-muted-foreground">
                    {marina.formattedLocation}
                  </div>
                  {#if marina.listingCount > 0}
                    <div class="text-xs text-muted-foreground mt-1">
                      {marina.listingCount} boat{marina.listingCount !== 1 ? 's' : ''} available
                    </div>
                  {/if}
                </button>
              {/each}
            {:else if marinaSearchQuery.length >= 2 && !isSearchingMarina}
              <div class="p-4 text-center text-muted-foreground">
                <Building class="w-8 h-8 mx-auto mb-2 opacity-50" />
                <p class="text-sm">No marinas found</p>
                <p class="text-xs mt-1">Try a different search or enter location manually</p>
              </div>
            {:else}
              <div class="p-4 text-center text-muted-foreground text-sm">
                Type at least 2 characters to search
              </div>
            {/if}
          </div>
        </div>
      {/if}

      <!-- Selected Marina Display -->
      {#if hasSelectedMarina}
        <Card.Root class="border-green-200 dark:border-green-800 bg-green-50/50 dark:bg-green-950/20">
          <Card.Content class="p-4">
            <div class="flex items-start justify-between">
              <div>
                <div class="font-medium text-green-800 dark:text-green-200">
                  {location.marinaName}
                </div>
                <div class="text-sm text-green-600 dark:text-green-400 mt-1">
                  {location.city}, {location.state}, {location.country}
                </div>
              </div>
              <button
                type="button"
                onclick={clearMarina}
                disabled={disabled}
                class="text-sm text-green-600 hover:text-green-800 dark:text-green-400 dark:hover:text-green-200"
              >
                Change
              </button>
            </div>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Fallback to manual entry -->
      {#if !hasSelectedMarina}
        <p class="text-xs text-muted-foreground">
          Can't find your marina? <button
            type="button"
            onclick={() => locationMode = 'manual'}
            class="text-primary hover:underline"
          >
            Enter location manually
          </button>
        </p>
      {/if}
    </div>
  {/if}

  <!-- Location Preview -->
  {#if location.city && location.state && location.country}
    <div class="flex items-center gap-2 p-3 bg-muted/50 rounded-lg">
      <MapPin class="w-4 h-4 text-primary" />
      <span class="text-sm">
        <span class="font-medium">Location:</span>
        {location.city}, {location.state}, {location.country}
        {#if location.marinaName}
          <span class="text-muted-foreground">({location.marinaName})</span>
        {/if}
      </span>
    </div>
  {/if}
</div>

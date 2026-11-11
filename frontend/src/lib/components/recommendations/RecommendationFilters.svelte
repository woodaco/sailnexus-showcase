<script lang="ts">
  import { onMount, untrack } from 'svelte';
  import * as Button from '$lib/components/ui/button';
  import Input from '$lib/components/ui/input/input.svelte';
  import Label from '$lib/components/ui/label/label.svelte';
  import * as Select from '$lib/components/ui/select';
  import * as Card from '$lib/components/ui/card';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { X, Filter, RotateCcw, Search } from '@lucide/svelte';
  import { type RecommendationFilters } from '$lib/types/recommendations';
  import { recommendationQueryState } from '$lib/stores/recommendationStore.svelte';
  import RecommendationAdvancedFilters from './RecommendationAdvancedFilters.svelte';
  import {
    boatTypes,
    emptyRecommendationFilters,
    sortOptions,
    usStates,
  } from './recommendationFiltersUtil';

  interface Props {
    filters: RecommendationFilters;
    loading?: boolean;
    onApply?: (filters: RecommendationFilters) => void;
    onReset?: () => void;
  }

  let { filters = {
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
    sortBy: 'recommendation_score',
    includeSeasonalDeals: false,
    onlyHighRated: false,
    maxTravelCost: null
  }, loading = false, onApply, onReset }: Props = $props();

  let localFilters = $state({ ...untrack(() => filters) });
  let showAdvanced = $state(false);
  let makeSearchTerm = $state('');

  // Hydrate the multi-select query store from the inbound filters prop on
  // first mount so that re-opening the filter panel shows previously
  // selected chips. Subsequent edits flow store -> localFilters on apply.
  onMount(() => {
    recommendationQueryState.hydrateFrom({
      state: untrack(() => filters.state),
      makes: untrack(() => filters.makes),
      boatTypes: untrack(() => filters.boatTypes)
    });
    // Best-effort autocomplete source for makes; failure is non-fatal and
    // the curated popularMakes list still renders.
    void recommendationQueryState.loadAvailableMakes();
  });

  function applyFilters() {
    // Merge multi-select store slices into the outgoing payload. The
    // RecommendationFilters interface still carries `state: string`
    // (single value) for back-compat with downstream callers, so we
    // emit the first selected state into that field when present.
    const merged: RecommendationFilters = {
      ...localFilters,
      state: recommendationQueryState.states[0] ?? '',
      makes: [...recommendationQueryState.makes],
      boatTypes: [...recommendationQueryState.boatTypes]
    };
    localFilters = { ...merged };
    onApply?.(merged);
  }

  function resetFilters() {
    localFilters = emptyRecommendationFilters();
    recommendationQueryState.reset();
    makeSearchTerm = '';
    onReset?.();
  }

  function toggleBoatType(type: string) {
    recommendationQueryState.toggleBoatType(type);
  }

  function toggleMake(make: string) {
    recommendationQueryState.toggleMake(make);
  }

  function toggleState(state: string) {
    recommendationQueryState.toggleState(state);
  }

  function addCustomMake() {
    const trimmed = makeSearchTerm.trim();
    if (!trimmed) return;
    if (!recommendationQueryState.makes.includes(trimmed)) {
      recommendationQueryState.toggleMake(trimmed);
    }
    makeSearchTerm = '';
  }

  function handleMakeSearchKeyDown(event: KeyboardEvent) {
    if (event.key === 'Enter') {
      event.preventDefault();
      addCustomMake();
    }
  }

  // Filtered autocomplete suggestions from the live filter-options
  // endpoint, hidden once the search box is empty so we don't dump the
  // entire dataset on the user.
  const makeSuggestions = $derived.by(() => {
    const term = makeSearchTerm.trim().toLowerCase();
    if (!term) return [] as string[];
    const selected = new Set(recommendationQueryState.makes);
    return recommendationQueryState.availableMakes
      .filter(
        (m) => m.toLowerCase().includes(term) && !selected.has(m)
      )
      .slice(0, 8);
  });

  // Keyboard event handlers for accessibility
  function handleBoatTypeKeyDown(event: KeyboardEvent, type: string) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      toggleBoatType(type);
    }
  }

  function handleMakeKeyDown(event: KeyboardEvent, make: string) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      toggleMake(make);
    }
  }

  function handleStateKeyDown(event: KeyboardEvent, state: string) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      toggleState(state);
    }
  }

  function handleRemoveKeyDown(event: KeyboardEvent, action: () => void) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      action();
    }
  }

  function removeMake(make: string) {
    if (recommendationQueryState.makes.includes(make)) {
      recommendationQueryState.toggleMake(make);
    }
  }

  function removeBoatType(type: string) {
    if (recommendationQueryState.boatTypes.includes(type)) {
      recommendationQueryState.toggleBoatType(type);
    }
  }

  function removeState(state: string) {
    if (recommendationQueryState.states.includes(state)) {
      recommendationQueryState.toggleState(state);
    }
  }

  const hasActiveFilters = $derived(localFilters.minPrice !== null ||
                       localFilters.maxPrice !== null ||
                       localFilters.location !== '' ||
                       recommendationQueryState.states.length > 0 ||
                       recommendationQueryState.boatTypes.length > 0 ||
                       recommendationQueryState.makes.length > 0 ||
                       localFilters.minYear !== null ||
                       localFilters.maxYear !== null ||
                       localFilters.minLength !== null ||
                       localFilters.maxLength !== null ||
                       localFilters.includeSeasonalDeals ||
                       localFilters.onlyHighRated ||
                       localFilters.maxTravelCost !== null);
</script>

<Card.Root class="w-full">
  <Card.Header>
    <Card.Title class="flex items-center justify-between">
      <div class="flex items-center gap-2">
        <Filter class="w-5 h-5" />
        Filter Recommendations
        {#if hasActiveFilters}
          <Badge variant="secondary" class="ml-2">
            {[
              recommendationQueryState.boatTypes.length,
              recommendationQueryState.makes.length,
              recommendationQueryState.states.length,
              localFilters.minPrice ? 1 : 0,
              localFilters.maxPrice ? 1 : 0,
              localFilters.location ? 1 : 0,
              localFilters.minYear ? 1 : 0,
              localFilters.maxYear ? 1 : 0,
              localFilters.minLength ? 1 : 0,
              localFilters.maxLength ? 1 : 0,
              localFilters.includeSeasonalDeals ? 1 : 0,
              localFilters.onlyHighRated ? 1 : 0,
              localFilters.maxTravelCost ? 1 : 0
            ].reduce((a, b) => a + b, 0)} active
          </Badge>
        {/if}
      </div>
      
      <div class="flex items-center gap-2">
        <Button.Root 
          variant="ghost" 
          size="sm"
          type="button"
          onclick={() => showAdvanced = !showAdvanced}
        >
          Advanced {showAdvanced ? '▲' : '▼'}
        </Button.Root>
        
        <Button.Root 
          variant="outline" 
          size="sm" 
          type="button"
          onclick={resetFilters}
          disabled={!hasActiveFilters}
        >
          <RotateCcw class="w-4 h-4 mr-1" />
          Reset
        </Button.Root>
      </div>
    </Card.Title>
  </Card.Header>

  <Card.Content class="space-y-6" role="form" aria-label="Recommendation filters form">
    <!-- Basic Filters -->
    <div class="grid grid-cols-1 md:grid-cols-3 lg:grid-cols-4 gap-4">
      <!-- Price Range -->
      <div class="space-y-2">
        <Label>Min Price</Label>
        <Input 
          type="number" 
          placeholder="$0"
          bind:value={localFilters.minPrice}
        />
      </div>
      
      <div class="space-y-2">
        <Label>Max Price</Label>
        <Input 
          type="number" 
          placeholder="No limit"
          bind:value={localFilters.maxPrice}
        />
      </div>

      <!-- Location -->
      <div class="space-y-2">
        <Label>Location</Label>
        <Input 
          placeholder="City, Marina, or Region"
          bind:value={localFilters.location}
        />
      </div>

      <!-- State (multi-select). Spans the remaining column on the basic
           grid; the chip cluster wraps onto its own row on small viewports. -->
      <div class="space-y-2 md:col-span-3 lg:col-span-1">
        <Label id="states-label">States</Label>
        <div class="flex flex-wrap gap-1" role="group" aria-labelledby="states-label">
          {#each usStates as st}
            <Badge
              variant={recommendationQueryState.states.includes(st) ? 'default' : 'outline'}
              class="cursor-pointer hover:bg-primary/20 transition-colors focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1 text-xs"
              role="button"
              tabindex={0}
              aria-pressed={recommendationQueryState.states.includes(st)}
              aria-label={`${recommendationQueryState.states.includes(st) ? 'Remove' : 'Add'} ${st} state filter`}
              onclick={() => toggleState(st)}
              onkeydown={(event) => handleStateKeyDown(event, st)}
            >
              {st}
            </Badge>
          {/each}
        </div>
      </div>
    </div>

    <!-- Selected States -->
    {#if recommendationQueryState.states.length > 0}
      <div class="space-y-2">
        <Label id="selected-states-label">Selected States</Label>
        <div class="flex flex-wrap gap-2" role="group" aria-labelledby="selected-states-label">
          {#each recommendationQueryState.states as st}
            <Badge
              variant="secondary"
              class="cursor-pointer focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1"
              role="button"
              tabindex={0}
              aria-label={`Remove ${st} from selected states`}
            >
              {st}
              <X
                class="w-3 h-3 ml-1 focus:outline-none"
                role="button"
                tabindex={-1}
                aria-label={`Remove ${st}`}
                onclick={() => removeState(st)}
                onkeydown={(event) => handleRemoveKeyDown(event, () => removeState(st))}
              />
            </Badge>
          {/each}
        </div>
      </div>
    {/if}

    <!-- Boat Type Selection (canonical multi-select enum) -->
    <div class="space-y-3">
      <Label id="boat-types-label">Boat Types</Label>
      <div class="flex flex-wrap gap-2" role="group" aria-labelledby="boat-types-label">
        {#each boatTypes as type}
          <Badge
            variant={recommendationQueryState.boatTypes.includes(type) ? 'default' : 'outline'}
            class="cursor-pointer hover:bg-primary/20 transition-colors focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1"
            role="button"
            tabindex={0}
            aria-pressed={recommendationQueryState.boatTypes.includes(type)}
            aria-label={`${recommendationQueryState.boatTypes.includes(type) ? 'Remove' : 'Add'} ${type} boat type filter`}
            onclick={() => toggleBoatType(type)}
            onkeydown={(event) => handleBoatTypeKeyDown(event, type)}
          >
            {type}
            {#if recommendationQueryState.boatTypes.includes(type)}
              <X
                class="w-3 h-3 ml-1 focus:outline-none"
                role="button"
                tabindex={-1}
                aria-label={`Remove ${type} filter`}
                onclick={(e) => { e.stopPropagation(); removeBoatType(type); }}
                onkeydown={(event: KeyboardEvent) => { event.stopPropagation(); handleRemoveKeyDown(event, () => removeBoatType(type)); }}
              />
            {/if}
          </Badge>
        {/each}
      </div>
    </div>

    <!-- Makes (multi-select with autocomplete + free-text fallback) -->
    <div class="space-y-3">
      <Label id="makes-search-label" for="makes-search-input">Makes</Label>
      <Input
        id="makes-search-input"
        placeholder={recommendationQueryState.makesLoading
          ? 'Loading make list...'
          : 'Search or add a make (press Enter)'}
        bind:value={makeSearchTerm}
        onkeydown={handleMakeSearchKeyDown}
        aria-controls="makes-suggestion-list"
        aria-expanded={makeSuggestions.length > 0}
      />
      {#if makeSuggestions.length > 0}
        <div
          id="makes-suggestion-list"
          class="flex flex-wrap gap-2"
          role="listbox"
          aria-label="Make suggestions"
        >
          {#each makeSuggestions as suggestion}
            <Badge
              variant="outline"
              class="cursor-pointer hover:bg-primary/20 transition-colors focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1"
              role="option"
              tabindex={0}
              aria-selected={false}
              aria-label={`Add ${suggestion} to makes`}
              onclick={() => { toggleMake(suggestion); makeSearchTerm = ''; }}
              onkeydown={(event) => {
                if (event.key === 'Enter' || event.key === ' ') {
                  event.preventDefault();
                  toggleMake(suggestion);
                  makeSearchTerm = '';
                }
              }}
            >
              {suggestion}
            </Badge>
          {/each}
        </div>
      {/if}

      {#if recommendationQueryState.makes.length > 0}
        <div class="flex flex-wrap gap-2" role="group" aria-label="Selected makes">
          {#each recommendationQueryState.makes as make}
            <Badge
              variant="secondary"
              class="cursor-pointer focus:outline-none focus:ring-2 focus:ring-primary focus:ring-offset-1"
              role="button"
              tabindex={0}
              aria-label={`Remove ${make} from selected makes`}
            >
              {make}
              <X
                class="w-3 h-3 ml-1 focus:outline-none"
                role="button"
                tabindex={-1}
                aria-label={`Remove ${make}`}
                onclick={() => removeMake(make)}
                onkeydown={(event) => handleRemoveKeyDown(event, () => removeMake(make))}
              />
            </Badge>
          {/each}
        </div>
      {/if}
    </div>

    {#if showAdvanced}
      <RecommendationAdvancedFilters
        bind:filters={localFilters}
        onToggleMake={toggleMake}
        onMakeKeyDown={handleMakeKeyDown}
      />
    {/if}

    <!-- Sort and Results -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4 pt-4 border-t">
      <div class="space-y-2">
        <Label>Sort By</Label>
        <Select.Root bind:value={localFilters.sortBy} type="single">
          <Select.Trigger>
            <Select.Value />
          </Select.Trigger>
          <Select.Content>
            {#each sortOptions as option}
              <Select.Item value={option.value}>{option.label}</Select.Item>
            {/each}
          </Select.Content>
        </Select.Root>
      </div>

      <div class="space-y-2">
        <Label>Results per Page</Label>
        <Select.Root value={localFilters.count.toString()} onValueChange={(value: string) => localFilters.count = parseInt(value || '20', 10)} type="single">
          <Select.Trigger>
            <Select.Value />
          </Select.Trigger>
          <Select.Content>
            <Select.Item value="10">10 boats</Select.Item>
            <Select.Item value="20">20 boats</Select.Item>
            <Select.Item value="50">50 boats</Select.Item>
            <Select.Item value="100">100 boats</Select.Item>
          </Select.Content>
        </Select.Root>
      </div>
    </div>

    <!-- Apply Filters Button -->
    <div class="flex justify-end pt-4 border-t">
      <Button.Root 
        onclick={applyFilters}
        disabled={loading}
        type="button"
        class="min-w-32"
      >
        {#if loading}
          <div class="animate-spin rounded-full h-4 w-4 border-b-2 border-white mr-2"></div>
        {:else}
          <Search class="w-4 h-4 mr-2" />
        {/if}
        Apply Filters
      </Button.Root>
    </div>
  </Card.Content>
</Card.Root>

<style>
  /* Custom styles for better filter UI */
  :global(.recommendation-filters .badge:hover) {
    transform: scale(1.05);
    transition: transform 0.2s ease;
  }
  
  :global(.recommendation-filters .slider-thumb) {
    background: hsl(var(--primary));
  }
</style>
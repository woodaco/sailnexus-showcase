<script lang="ts">
  import { Card, CardHeader, CardContent, CardFooter } from '$lib/components/ui/card';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import {
    Bell,
    BellOff,
    Play,
    Clock,
    ExternalLink,
    Tag,
    DollarSign,
    Ruler,
    Sailboat,
    Hash
  } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import {
    listingRequestToUrlParams,
    boatModelCriteriaToUrlParams,
    parseListingSearchCriteria,
    parseModelSearchCriteria
  } from '$lib/utils/savedSearchConversion';
  import type { SavedSearchDto } from '$lib/services/apiService';

  interface Props {
    search: SavedSearchDto;
    onToggleAlert: (search: SavedSearchDto) => void;
    onRunSearch: (search: SavedSearchDto) => void;
    onUpdateFrequency: (search: SavedSearchDto, frequency: string) => void;
  }

  let { search, onToggleAlert, onRunSearch, onUpdateFrequency }: Props = $props();

  // Navigate to the underlying listings/boats page with the saved search's
  // full filter criteria applied. Uses the shared conversion helpers so
  // every field the user saved (including accommodations, rig/keel, dims,
  // deals, etc.) round-trips through the target page's URL deserializer.
  function viewMatches() {
    const params = search.searchType === 'models'
      ? boatModelCriteriaToUrlParams(parseModelSearchCriteria(search.searchCriteria))
      : listingRequestToUrlParams(parseListingSearchCriteria(search.searchCriteria));
    const basePath = search.searchType === 'models' ? '/app/boats' : '/app/boat-listings';
    goto(`${basePath}?${params.toString()}`);
  }

  function formatRelativeDate(dateStr: string | undefined | null): string {
    if (!dateStr) return 'Never';
    const date = new Date(dateStr);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffSecs = Math.floor(diffMs / 1000);
    const diffMins = Math.floor(diffSecs / 60);
    const diffHours = Math.floor(diffMins / 60);
    const diffDays = Math.floor(diffHours / 24);

    if (diffSecs < 60) return 'just now';
    if (diffMins < 60) return `${diffMins} min${diffMins === 1 ? '' : 's'} ago`;
    if (diffHours < 24) return `${diffHours} hour${diffHours === 1 ? '' : 's'} ago`;
    if (diffDays < 30) return `${diffDays} day${diffDays === 1 ? '' : 's'} ago`;
    return date.toLocaleDateString();
  }

  /** Fields read from either searchCriteria or boatModelCriteria for badge display. */
  interface CriteriaBadgeFields {
    make?: string;
    makes?: string[];
    model?: string;
    minPrice?: number;
    maxPrice?: number;
    minLength?: number;
    maxLength?: number;
  }

  function getCriteriaBadges(search: SavedSearchDto): Array<{ label: string; value: string }> {
    const badges: Array<{ label: string; value: string }> = [];
    const parsed = search.searchType === 'models'
      ? parseModelSearchCriteria(search.searchCriteria)
      : parseListingSearchCriteria(search.searchCriteria);
    const criteria: CriteriaBadgeFields = parsed as unknown as CriteriaBadgeFields;

    if (criteria.make || criteria.makes?.length) {
      const make = criteria.make || criteria.makes?.[0];
      if (make) badges.push({ label: 'Make', value: make });
    }
    if (criteria.model) {
      badges.push({ label: 'Model', value: criteria.model });
    }
    if (criteria.minPrice != null || criteria.maxPrice != null) {
      const min = criteria.minPrice != null ? `$${Number(criteria.minPrice).toLocaleString()}` : '';
      const max = criteria.maxPrice != null ? `$${Number(criteria.maxPrice).toLocaleString()}` : '';
      if (min && max) {
        badges.push({ label: 'Price', value: `${min} - ${max}` });
      } else if (min) {
        badges.push({ label: 'Price', value: `${min}+` });
      } else if (max) {
        badges.push({ label: 'Price', value: `Up to ${max}` });
      }
    }
    if (criteria.minLength != null || criteria.maxLength != null) {
      const min = criteria.minLength != null ? `${criteria.minLength}'` : '';
      const max = criteria.maxLength != null ? `${criteria.maxLength}'` : '';
      if (min && max) {
        badges.push({ label: 'Length', value: `${min} - ${max}` });
      } else if (min) {
        badges.push({ label: 'Length', value: `${min}+` });
      } else if (max) {
        badges.push({ label: 'Length', value: `Up to ${max}` });
      }
    }

    return badges;
  }

  let criteriaBadges = $derived(getCriteriaBadges(search));
  let currentFrequency = $derived(search.alertFrequency === 168 ? 'weekly' : 'daily');
</script>

<Card class="relative overflow-hidden hover:shadow-depth-2 transition-all duration-300" data-testid="saved-search-alert-card">
  <CardHeader class="pb-2">
    <div class="flex items-start justify-between gap-2">
      <div class="flex-1 min-w-0">
        <div class="flex items-center gap-2 flex-wrap">
          <h3 class="text-base font-semibold text-neutral-900 dark:text-white truncate" title={search.name}>
            {search.name}
          </h3>
          <Badge variant="secondary" class="text-xs shrink-0">
            {search.searchType === 'models' ? 'Models' : 'Listings'}
          </Badge>
        </div>
      </div>
      <button type="button"
        onclick={() => onToggleAlert(search)}
        class="p-1.5 rounded-lg transition-colors {search.alertEnabled
          ? 'text-ocean-600 dark:text-ocean-400 hover:bg-ocean-100 dark:hover:bg-ocean-900/30'
          : 'text-neutral-500 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
        title={search.alertEnabled ? 'Disable alerts' : 'Enable alerts'}
        aria-label={search.alertEnabled ? 'Disable alerts for this search' : 'Enable alerts for this search'}
        aria-pressed={search.alertEnabled}
        data-testid="toggle-alert-btn"
      >
        {#if search.alertEnabled}
          <Bell class="w-5 h-5" />
        {:else}
          <BellOff class="w-5 h-5" />
        {/if}
      </button>
    </div>
  </CardHeader>

  <CardContent class="space-y-3">
    <!-- Criteria Badges -->
    {#if criteriaBadges.length > 0}
      <div class="flex flex-wrap gap-1.5">
        {#each criteriaBadges as badge}
          <span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-neutral-100 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300">
            {#if badge.label === 'Make'}
              <Sailboat class="w-3 h-3" />
            {:else if badge.label === 'Model'}
              <Tag class="w-3 h-3" />
            {:else if badge.label === 'Price'}
              <DollarSign class="w-3 h-3" />
            {:else if badge.label === 'Length'}
              <Ruler class="w-3 h-3" />
            {/if}
            {badge.value}
          </span>
        {/each}
      </div>
    {:else}
      <p class="text-xs text-neutral-500 dark:text-neutral-400 italic">No filters -- matches all {search.searchType}</p>
    {/if}

    <!-- Frequency Selector -->
    {#if search.alertEnabled}
      <div class="flex items-center gap-2">
        <Clock class="w-3.5 h-3.5 text-neutral-400" />
        <select
          value={currentFrequency}
          onchange={(e) => onUpdateFrequency(search, (e.target as HTMLSelectElement).value)}
          class="text-xs px-2 py-1 rounded-md border border-neutral-200 dark:border-neutral-700 bg-neutral-50 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300"
          data-testid="frequency-select"
        >
          <option value="daily">Daily</option>
          <option value="weekly">Weekly</option>
        </select>
      </div>
    {/if}

    <!-- Stats Row -->
    <div class="flex items-center gap-4 text-xs text-neutral-500 dark:text-neutral-400">
      {#if search.lastRunDate}
        <span class="flex items-center gap-1" title={new Date(search.lastRunDate).toLocaleString()}>
          <Clock class="w-3 h-3" />
          {formatRelativeDate(search.lastRunDate)}
        </span>
      {/if}
      <span class="flex items-center gap-1">
        <Hash class="w-3 h-3" />
        {search.resultCount} results
      </span>
    </div>
  </CardContent>

  <CardFooter class="pt-2 border-t border-neutral-100 dark:border-neutral-800 flex items-center gap-1">
    <Button
      onclick={viewMatches}
      variant="ghost"
      size="sm"
      icon={ExternalLink}
      class="text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/20"
      data-testid="view-matches-btn"
      title="Open this search on the listings page"
    >
      View Matches
    </Button>
    <Button
      onclick={() => onRunSearch(search)}
      variant="ghost"
      size="sm"
      icon={Play}
      class="text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-800/60"
      data-testid="run-search-btn"
      title="Re-run this search on the server (updates last run date and new match count)"
    >
      Refresh
    </Button>
  </CardFooter>
</Card>

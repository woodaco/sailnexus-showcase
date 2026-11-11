<script lang="ts">
  import { onMount } from 'svelte';
  import { goto } from '$app/navigation';
  import {
    Search, Trash2, Play, ChevronDown, ChevronRight, Bell, BellOff,
    Bookmark, Loader2, AlertCircle, X, Edit3, Copy,
    Clock, TrendingUp, Zap, Calendar, CalendarDays, MoreVertical
  } from '@lucide/svelte';
  import * as AlertDialog from '$lib/components/ui/alert-dialog';
  import * as Button from '$lib/components/ui/button';
  import * as DropdownMenu from '$lib/components/ui/dropdown-menu';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import { apiService, type SavedSearchDto } from '$lib/services/apiService';
  import type { BoatSearchRequest, BoatModelSearchCriteria, BoatListingSearchRequest } from '$lib/types/boat';
  import {
    listingRequestToUrlParams,
    boatModelCriteriaToUrlParams,
    parseListingSearchCriteria,
    parseModelSearchCriteria
  } from '$lib/utils/savedSearchConversion';
  import { fade, slide } from 'svelte/transition';
  import { notifications } from '$lib/stores/toastStore.svelte';

  interface Props {
    searchType?: 'listings' | 'boats';
    currentFilters?: BoatSearchRequest;
    onApplySearch?: (filters: BoatSearchRequest | BoatModelSearchCriteria | BoatListingSearchRequest) => void;
    onEditSearch?: (search: SavedSearchDto) => void;
    collapsed?: boolean;
  }

  let {
    searchType = 'listings',
    currentFilters,
    onApplySearch,
    onEditSearch,
    collapsed = false
  }: Props = $props();

  // State
  let savedSearches = $state<SavedSearchDto[]>([]);
  let isLoading = $state(true);
  let error = $state<string | null>(null);
  // svelte-ignore state_referenced_locally
  let isCollapsed = $state(collapsed);
  let deletingId = $state<number | null>(null);
  let runningId = $state<number | null>(null);
  let togglingAlertId = $state<number | null>(null);

  // AlertDialog state for delete confirmation
  let showDeleteSearchDialog = $state(false);
  let pendingDeleteSearchId = $state<number | null>(null);

  // Calculate relative time
  function getRelativeTime(dateString: string | undefined): string {
    if (!dateString) return 'Never';

    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / 60000);
    const diffHours = Math.floor(diffMs / 3600000);
    const diffDays = Math.floor(diffMs / 86400000);

    if (diffMins < 1) return 'Just now';
    if (diffMins < 60) return `${diffMins}m ago`;
    if (diffHours < 24) return `${diffHours}h ago`;
    if (diffDays < 7) return `${diffDays}d ago`;

    return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
  }

  function getFrequencyLabel(frequency: number | undefined): string {
    if (!frequency) return 'Daily';
    if (frequency === 1) return 'Hourly';
    if (frequency === 24) return 'Daily';
    if (frequency === 168) return 'Weekly';
    return `Every ${frequency}h`;
  }

  function getFrequencyIcon(frequency: number | undefined) {
    if (!frequency || frequency === 24) return Calendar;
    if (frequency === 1) return Zap;
    if (frequency === 168) return CalendarDays;
    return Clock;
  }

  onMount(async () => {
    await loadSavedSearches();
  });

  async function loadSavedSearches() {
    isLoading = true;
    error = null;

    try {
      const response = await apiService.getSavedSearches();
      if (response.success && response.data) {
        const backendSearchType = searchType === 'boats' ? 'models' : 'listings';
        const items = response.data.items ?? [];
        savedSearches = items.filter(s =>
          s.searchType === backendSearchType || !s.searchType
        );
      } else {
        error = response.error || 'Failed to load saved searches';
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load saved searches';
    } finally {
      isLoading = false;
    }
  }

  async function runSearch(search: SavedSearchDto) {
    // Parse the wire-format JSON-blob criteria into a typed object.
    const isModels = search.searchType === 'models';
    const criteria = isModels
      ? parseModelSearchCriteria(search.searchCriteria)
      : parseListingSearchCriteria(search.searchCriteria);

    runningId = search.id;

    try {
      // Apply filters directly if callback provided (in-place apply on same page)
      if (onApplySearch) {
        onApplySearch(criteria);
      } else {
        // Navigate with URL params — uses the shared savedSearchConversion
        // helpers so every filter field round-trips through the same
        // serializer the target page uses to read its own URL.
        const params = isModels
          ? boatModelCriteriaToUrlParams(criteria as BoatModelSearchCriteria)
          : listingRequestToUrlParams(criteria as BoatListingSearchRequest);
        const basePath = isModels ? '/app/boats' : '/app/boat-listings';
        goto(`${basePath}?${params.toString()}`);
      }
    } finally {
      runningId = null;
    }
  }

  function deleteSearch(id: number) {
    pendingDeleteSearchId = id;
    showDeleteSearchDialog = true;
  }

  async function confirmDeleteSearch() {
    if (pendingDeleteSearchId === null) return;
    const id = pendingDeleteSearchId;
    showDeleteSearchDialog = false;
    pendingDeleteSearchId = null;

    deletingId = id;
    try {
      const response = await apiService.deleteSavedSearch(id);
      if (response.success) {
        savedSearches = savedSearches.filter(s => s.id !== id);
        notifications.add({
          type: 'success',
          title: 'Search Deleted',
          message: 'Your saved search has been removed'
        });
      } else {
        error = response.error || 'Failed to delete search';
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to delete search';
    } finally {
      deletingId = null;
    }
  }

  async function toggleAlerts(search: SavedSearchDto) {
    togglingAlertId = search.id;
    const isModels = search.searchType === 'models';
    try {
      const response = await apiService.updateSavedSearch(search.id, {
        name: search.name,
        searchCriteria: isModels ? undefined : parseListingSearchCriteria(search.searchCriteria),
        boatModelCriteria: isModels ? parseModelSearchCriteria(search.searchCriteria) : undefined,
        notificationEnabled: !search.alertEnabled,
        alertFrequency: search.alertFrequency || 24,
        searchType: search.searchType
      });
      if (response.success && response.data) {
        // Update local state
        savedSearches = savedSearches.map(s =>
          s.id === search.id ? { ...s, alertEnabled: !s.alertEnabled } : s
        );
        notifications.add({
          type: 'success',
          title: search.alertEnabled ? 'Alerts Disabled' : 'Alerts Enabled',
          message: search.alertEnabled
            ? 'You will no longer receive email alerts for this search'
            : 'You will now receive email alerts for new matches'
        });
      }
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Update Failed',
        message: 'Failed to update alert settings'
      });
    } finally {
      togglingAlertId = null;
    }
  }

  async function duplicateSearch(search: SavedSearchDto) {
    const isModels = search.searchType === 'models';
    try {
      const response = await apiService.createSavedSearch({
        name: `${search.name} (Copy)`,
        searchCriteria: isModels ? undefined : parseListingSearchCriteria(search.searchCriteria),
        boatModelCriteria: isModels ? parseModelSearchCriteria(search.searchCriteria) : undefined,
        notificationEnabled: search.alertEnabled ?? false,
        alertFrequency: search.alertFrequency || 24,
        searchType: search.searchType || (searchType === 'boats' ? 'models' : 'listings')
      });
      if (response.success && response.data) {
        savedSearches = [...savedSearches, response.data];
        notifications.add({
          type: 'success',
          title: 'Search Duplicated',
          message: 'A copy of your search has been created'
        });
      }
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Duplicate Failed',
        message: 'Failed to duplicate search'
      });
    }
  }

  function getFilterSummary(search: SavedSearchDto): string {
    const criteria: BoatListingSearchRequest | BoatModelSearchCriteria =
      search.searchType === 'models'
        ? parseModelSearchCriteria(search.searchCriteria)
        : parseListingSearchCriteria(search.searchCriteria);
    if (!criteria || Object.keys(criteria).length === 0) return 'No filters';

    const parts: string[] = [];

    if ('query' in criteria && criteria.query) parts.push(`"${criteria.query}"`);

    // Price range (only for listings)
    if ('minPrice' in criteria || 'maxPrice' in criteria) {
      const minPrice = 'minPrice' in criteria ? criteria.minPrice : undefined;
      const maxPrice = 'maxPrice' in criteria ? criteria.maxPrice : undefined;
      if (minPrice || maxPrice) {
        const min = minPrice ? `$${(minPrice / 1000).toFixed(0)}k` : '';
        const max = maxPrice ? `$${(maxPrice / 1000).toFixed(0)}k` : '';
        parts.push(min && max ? `${min}-${max}` : min || `<${max}`);
      }
    }

    // Length range
    if (criteria.minLength || criteria.maxLength) {
      const min = criteria.minLength || '';
      const max = criteria.maxLength || '';
      parts.push(min && max ? `${min}-${max}ft` : min ? `>${min}ft` : `<${max}ft`);
    }

    // Makes
    if (criteria.makes?.length) {
      parts.push(criteria.makes.slice(0, 2).join(', ') + (criteria.makes.length > 2 ? '...' : ''));
    }

    // Location (only for listings — structured city/state/country)
    if ('city' in criteria && criteria.city) parts.push(criteria.city);
    else if ('state' in criteria && criteria.state) parts.push(criteria.state);
    else if ('country' in criteria && criteria.country) parts.push(criteria.country);

    if ('designers' in criteria && criteria.designers && criteria.designers.length > 0) parts.push(criteria.designers[0]);

    return parts.length > 0 ? parts.slice(0, 3).join(' · ') : 'All boats';
  }

  function toggleCollapse() {
    isCollapsed = !isCollapsed;
  }

  // Check if search has new results
  function hasNewResults(search: SavedSearchDto): boolean {
    // This would need backend support to track "previousResultCount"
    // For now, we'll show new badge for searches run in last 24 hours with results
    if (!search.lastRunDate) return false;
    const lastRun = new Date(search.lastRunDate);
    const hoursSinceRun = (Date.now() - lastRun.getTime()) / 3600000;
    return hoursSinceRun < 24 && search.resultCount > 0;
  }
</script>

<div class="saved-searches-sidebar bg-card/50 backdrop-blur-sm rounded-xl border border-border/50 overflow-hidden">
  <!-- Header -->
  <button type="button"
    onclick={toggleCollapse}
    class="w-full flex items-center justify-between p-3 hover:bg-accent/50 transition-colors"
  >
    <div class="flex items-center gap-2">
      <div class="p-1.5 bg-primary/10 rounded-lg">
        <Bookmark class="w-4 h-4 text-primary" />
      </div>
      <span class="font-semibold text-sm">Saved Searches</span>
      {#if savedSearches.length > 0}
        <Badge variant="secondary" class="text-xs px-1.5 py-0.5 bg-primary/10 text-primary">
          {savedSearches.length}
        </Badge>
      {/if}
    </div>
    {#if isCollapsed}
      <ChevronRight class="w-4 h-4 text-muted-foreground" />
    {:else}
      <ChevronDown class="w-4 h-4 text-muted-foreground" />
    {/if}
  </button>

  <!-- Content -->
  {#if !isCollapsed}
    <div class="px-2 pb-2" transition:slide={{ duration: 200 }}>
      {#if isLoading}
        <div class="flex items-center justify-center py-8">
          <Loader2 class="w-5 h-5 animate-spin text-primary" />
        </div>
      {:else if error}
        <div class="flex items-center gap-2 p-3 text-sm text-destructive bg-destructive/10 rounded-lg border border-destructive/20">
          <AlertCircle class="w-4 h-4 flex-shrink-0" />
          <span class="truncate flex-1">{error}</span>
          <button type="button"
            onclick={() => error = null}
            class="hover:bg-destructive/20 rounded p-0.5"
            aria-label="Dismiss error"
          >
            <X class="w-4 h-4" />
          </button>
        </div>
      {:else if savedSearches.length === 0}
        <div class="text-center py-8 px-4">
          <div class="w-12 h-12 mx-auto mb-3 bg-primary/10 rounded-full flex items-center justify-center">
            <Search class="w-6 h-6 text-primary/50" />
          </div>
          <p class="text-sm font-medium text-foreground/80">No saved searches yet</p>
          <p class="text-xs text-muted-foreground mt-1">
            Apply filters and save them for quick access and email alerts
          </p>
        </div>
      {:else}
        <div class="space-y-1.5 mt-1">
          {#each savedSearches as search (search.id)}
            <div
              class="group relative p-2.5 rounded-lg bg-background/50 hover:bg-accent/30 border border-transparent hover:border-border/50 transition-all duration-200"
              transition:fade={{ duration: 150 }}
            >
              <!-- Main Content Row -->
              <div class="flex items-start gap-2">
                <!-- Search Info (clickable) -->
                <button type="button"
                  onclick={() => runSearch(search)}
                  class="flex-1 text-left min-w-0"
                  disabled={runningId === search.id}
                >
                  <div class="flex items-center gap-1.5">
                    <span class="font-medium text-sm truncate text-foreground/90 group-hover:text-foreground">
                      {search.name}
                    </span>
                    {#if hasNewResults(search)}
                      <Badge variant="default" class="text-[10px] px-1.5 py-0 bg-green-500 text-white animate-pulse">
                        New
                      </Badge>
                    {/if}
                  </div>
                  <p class="text-xs text-muted-foreground truncate mt-0.5">
                    {getFilterSummary(search)}
                  </p>
                </button>

                <!-- Quick Actions -->
                <div class="flex items-center gap-0.5 opacity-0 group-hover:opacity-100 transition-opacity">
                  <!-- Run Button -->
                  <Button.Root
                    variant="ghost"
                    size="sm"
                    onclick={() => runSearch(search)}
                    disabled={runningId === search.id}
                    class="h-7 w-7 p-0 hover:bg-primary/10 hover:text-primary"
                    title="Run search"
                    aria-label="Run search"
                  >
                    {#if runningId === search.id}
                      <Loader2 class="w-3.5 h-3.5 animate-spin" />
                    {:else}
                      <Play class="w-3.5 h-3.5" />
                    {/if}
                  </Button.Root>

                  <!-- More Actions Dropdown -->
                  <DropdownMenu.Root>
                    <DropdownMenu.Trigger>
                      {#snippet child({ props })}
                        <Button.Root
                          {...props}
                          variant="ghost"
                          size="sm"
                          class="h-7 w-7 p-0"
                          aria-label="More actions"
                        >
                          <MoreVertical class="w-3.5 h-3.5" />
                        </Button.Root>
                      {/snippet}
                    </DropdownMenu.Trigger>
                    <DropdownMenu.Content align="end" class="w-48">
                      {#if onEditSearch}
                        <DropdownMenu.Item onclick={() => onEditSearch(search)}>
                          <Edit3 class="w-4 h-4 mr-2" />
                          Edit
                        </DropdownMenu.Item>
                      {/if}
                      <DropdownMenu.Item onclick={() => duplicateSearch(search)}>
                        <Copy class="w-4 h-4 mr-2" />
                        Duplicate
                      </DropdownMenu.Item>
                      <DropdownMenu.Item onclick={() => toggleAlerts(search)} disabled={togglingAlertId === search.id}>
                        {#if search.alertEnabled}
                          <BellOff class="w-4 h-4 mr-2" />
                          Disable Alerts
                        {:else}
                          <Bell class="w-4 h-4 mr-2" />
                          Enable Alerts
                        {/if}
                      </DropdownMenu.Item>
                      <DropdownMenu.Separator />
                      <DropdownMenu.Item
                        onclick={() => deleteSearch(search.id)}
                        class="text-destructive focus:text-destructive"
                        disabled={deletingId === search.id}
                      >
                        <Trash2 class="w-4 h-4 mr-2" />
                        Delete
                      </DropdownMenu.Item>
                    </DropdownMenu.Content>
                  </DropdownMenu.Root>
                </div>
              </div>

              <!-- Metadata Row -->
              <div class="flex items-center gap-3 mt-2 text-[10px]">
                <!-- Alert Status -->
                {#if search.alertEnabled}
                  {@const FrequencyIcon = getFrequencyIcon(search.alertFrequency)}
                  <div class="flex items-center gap-1 text-green-600 dark:text-green-400">
                    <FrequencyIcon class="w-3 h-3" />
                    <span>{getFrequencyLabel(search.alertFrequency)}</span>
                  </div>
                {:else}
                  <div class="flex items-center gap-1 text-muted-foreground">
                    <BellOff class="w-3 h-3" />
                    <span>No alerts</span>
                  </div>
                {/if}

                <!-- Result Count -->
                <div class="flex items-center gap-1 text-muted-foreground">
                  <TrendingUp class="w-3 h-3" />
                  <span>{search.resultCount} result{search.resultCount !== 1 ? 's' : ''}</span>
                </div>

                <!-- Last Run -->
                <div class="flex items-center gap-1 text-muted-foreground ml-auto">
                  <Clock class="w-3 h-3" />
                  <span>{getRelativeTime(search.lastRunDate)}</span>
                </div>
              </div>
            </div>
          {/each}
        </div>
      {/if}

      <!-- Footer Actions -->
      {#if !isLoading && savedSearches.length > 0}
        <div class="mt-3 pt-2 border-t border-border/30">
          <Button.Root
            variant="ghost"
            size="sm"
            onclick={loadSavedSearches}
            class="w-full text-xs text-muted-foreground hover:text-foreground"
          >
            <Search class="w-3 h-3 mr-1.5" />
            Refresh Searches
          </Button.Root>
        </div>
      {/if}
    </div>
  {/if}
</div>

<AlertDialog.Root bind:open={showDeleteSearchDialog}>
  <AlertDialog.Content>
    <AlertDialog.Header>
      <AlertDialog.Title>Delete saved search?</AlertDialog.Title>
      <AlertDialog.Description>This will permanently remove this saved search and any associated email alerts. This action cannot be undone.</AlertDialog.Description>
    </AlertDialog.Header>
    <AlertDialog.Footer>
      <AlertDialog.Cancel>Cancel</AlertDialog.Cancel>
      <AlertDialog.Action onclick={confirmDeleteSearch} class="bg-destructive text-destructive-foreground hover:bg-destructive/90">Delete</AlertDialog.Action>
    </AlertDialog.Footer>
  </AlertDialog.Content>
</AlertDialog.Root>

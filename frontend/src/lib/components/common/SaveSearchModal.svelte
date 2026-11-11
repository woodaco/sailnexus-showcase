<script lang="ts">
  import { untrack } from 'svelte';
  import Modal from '../ui/Modal.svelte';
  import Input from '../ui/Input.svelte';
  import Button from '../ui/Button.svelte';
  import {
    Bookmark, Bell, BellOff, Filter, Loader2, Edit3, Clock, Zap,
    Calendar, CalendarDays, Lock, AlertTriangle, Check
  } from '@lucide/svelte';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import { apiService } from '$lib/services/apiService';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { filterStore, type FilterState } from '$lib/stores/filterStore.svelte';
  import { goto } from '$app/navigation';
  import { logger } from '$lib/utils/logger';
  import {
    computeFilterChips,
    groupFilterChips,
    type FilterChip
  } from '$lib/utils/urlFilterSync';
  import {
    listingRequestToFilterState,
    boatModelCriteriaToFilterState,
    parseListingSearchCriteria,
    parseModelSearchCriteria
  } from '$lib/utils/savedSearchConversion';
  import type { BoatListingSearchRequest, BoatModelSearchCriteria } from '$lib/types/boat';
  import type { SavedSearchDto } from '$lib/services/apiService';

  // Frequency values are hours, matching backend's AlertFrequency int.
  const frequencyOptions = [
    { value: 1,   label: 'Immediate', description: 'Check every hour', icon: Zap },
    { value: 24,  label: 'Daily',     description: 'Once per day',     icon: Calendar },
    { value: 168, label: 'Weekly',    description: 'Once per week',    icon: CalendarDays }
  ];

  interface Props {
    open?: boolean;
    /**
     * Which saved-search type is being edited. Determines which criteria
     * shape we send to the backend.
     */
    mode: 'listings' | 'models';
    editMode?: boolean;
    existingSearch?: SavedSearchDto | null;
    onclose?: () => void;
    onsave?: (savedSearch: SavedSearchDto) => void;
  }

  let {
    open = $bindable(false),
    mode,
    editMode = false,
    existingSearch = null,
    onclose,
    onsave
  }: Props = $props();

  let searchName = $state('');
  let notificationsEnabled = $state(true);
  let alertFrequency = $state(24);
  let saving = $state(false);
  let error = $state('');

  /**
   * Snapshot of the filter state that will be saved. In new-save mode this
   * mirrors `filterStore.state`; in edit mode it's hydrated from the
   * existing saved search's criteria so the user edits a local copy
   * without clobbering the live page filters.
   */
  let displayState = $state<Partial<FilterState> | null>(null);

  let usage = $derived(subscriptionStore.usage);
  let savedSearchesUsed = $derived(usage?.savedSearchesUsed ?? 0);
  let maxSavedSearches = $derived(usage != null ? (usage.maxSavedSearches ?? -1) : -1);
  let canUseSMS = $derived(usage?.canUseSMS ?? false);
  let hasReachedLimit = $derived(!editMode && maxSavedSearches !== -1 && savedSearchesUsed >= maxSavedSearches);
  let usagePercent = $derived(
    maxSavedSearches === -1 ? 0 :
    maxSavedSearches === 0 ? 100 :
    Math.min(100, Math.round((savedSearchesUsed / maxSavedSearches) * 100))
  );
  // Immediate/hourly frequency requires Pro tier (SMS feature indicates Pro access)
  let canUseImmediateFrequency = $derived(canUseSMS);

  function handleUpgrade() {
    open = false;
    onclose?.();
    goto('/checkout?plan=pro');
  }

  // Re-initialize form fields when the modal opens. untrack() avoids
  // resetting user edits if the parent's savedSearches list reactively
  // updates while the modal is open.
  $effect(() => {
    if (!open) return;
    untrack(() => {
      if (editMode && existingSearch) {
        searchName = existingSearch.name;
        notificationsEnabled = existingSearch.alertEnabled ?? false;
        alertFrequency = existingSearch.alertFrequency ?? 24;
        // Hydrate a local snapshot from the saved criteria
        if (mode === 'models') {
          displayState = boatModelCriteriaToFilterState(parseModelSearchCriteria(existingSearch.searchCriteria));
        } else {
          displayState = listingRequestToFilterState(parseListingSearchCriteria(existingSearch.searchCriteria));
        }
      } else {
        searchName = '';
        notificationsEnabled = true;
        alertFrequency = 24;
        // New save: mirror the live filterStore state
        displayState = { ...filterStore.state };
      }
      error = '';
    });
  });

  // Keep the new-save snapshot in sync with filterStore so that any
  // filter changes made while the modal sits on screen are reflected in
  // the summary.
  $effect(() => {
    if (!open || editMode) return;
    displayState = { ...filterStore.state };
  });

  let chips = $derived<FilterChip[]>(displayState ? computeFilterChips(displayState) : []);
  let groupedChips = $derived(groupFilterChips(chips));
  let hasActiveFilters = $derived(chips.length > 0);

  async function handleSave() {
    if (!searchName.trim()) {
      error = 'Please enter a name for your search';
      return;
    }

    saving = true;
    error = '';

    try {
      const request: {
        name: string;
        searchCriteria?: BoatListingSearchRequest;
        boatModelCriteria?: BoatModelSearchCriteria;
        notificationEnabled: boolean;
        alertFrequency: number;
        searchType: 'listings' | 'models';
      } = {
        name: searchName.trim(),
        notificationEnabled: notificationsEnabled,
        alertFrequency: notificationsEnabled ? alertFrequency : 24,
        searchType: mode
      };

      // Build the criteria payload.
      // - Edit mode: reuse the existing criteria so nothing is lost
      // - New save mode: pull the complete, authoritative request object
      //   from filterStore (every field the user can set is mapped there).
      if (editMode && existingSearch) {
        if (mode === 'models') {
          request.boatModelCriteria = parseModelSearchCriteria(existingSearch.searchCriteria);
        } else {
          request.searchCriteria = parseListingSearchCriteria(existingSearch.searchCriteria);
        }
      } else {
        if (mode === 'models') {
          request.boatModelCriteria = filterStore.toBoatModelCriteria;
        } else {
          request.searchCriteria = filterStore.toListingSearchRequest;
        }
      }

      const response = editMode && existingSearch
        ? await apiService.updateSavedSearch(existingSearch.id, request)
        : await apiService.createSavedSearch(request);

      if (response.success && response.data) {
        notifications.add({
          type: 'success',
          title: editMode ? 'Search Updated' : 'Search Saved',
          message: `"${searchName}" has been ${editMode ? 'updated' : 'saved'} successfully`,
          duration: 8000
        });
        onsave?.(response.data as SavedSearchDto);
        handleClose();
      } else {
        error = response.error || 'Failed to save search';
        notifications.add({ type: 'error', title: 'Save Failed', message: error });
      }
    } catch (err) {
      logger.error('Failed to save search', err);
      error = 'An unexpected error occurred';
      notifications.add({ type: 'error', title: 'Save Failed', message: error });
    } finally {
      saving = false;
    }
  }

  function handleClose() {
    open = false;
    onclose?.();
  }
</script>

<Modal
  bind:open
  title={editMode ? 'Edit Saved Search' : 'Save Search'}
  size="md"
  onclose={handleClose}
>
  {#snippet children()}
    <div class="space-y-5">
      <!-- Usage Progress (hide in edit mode and for unlimited plans) -->
      {#if !editMode && maxSavedSearches !== -1}
        <div class="p-3 rounded-lg bg-muted/40 border border-border/60" data-testid="usage-progress">
          {#if maxSavedSearches === 0}
            <div class="flex items-start gap-2">
              <Lock class="w-4 h-4 text-purple-500 dark:text-purple-400 shrink-0 mt-0.5" />
              <div>
                <div class="text-sm font-semibold text-foreground mb-0.5">Saved Searches</div>
                <p class="text-xs text-muted-foreground">This feature is only available with a Pro subscription</p>
              </div>
            </div>
          {:else}
            <div class="flex items-center justify-between text-sm mb-1.5">
              <span class="text-muted-foreground">Saved Searches</span>
              <span class="font-semibold text-foreground">{savedSearchesUsed} / {maxSavedSearches}</span>
            </div>
            <div class="h-1.5 bg-muted rounded-full overflow-hidden">
              <div
                class="h-full rounded-full transition-all duration-300
                  {usagePercent >= 90 ? 'bg-red-500' : usagePercent >= 70 ? 'bg-amber-500' : 'bg-emerald-500'}"
                style="width: {usagePercent}%"
              ></div>
            </div>
            {#if hasReachedLimit}
              <div class="mt-2 flex items-center gap-2 text-xs text-amber-600 dark:text-amber-400" data-testid="limit-reached" role="alert">
                <AlertTriangle class="w-3.5 h-3.5" />
                <span>You've reached your saved search limit</span>
              </div>
            {/if}
          {/if}
        </div>
      {/if}

      <!-- Search Type Badge -->
      <div class="flex items-center gap-2">
        <span class="inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold
          {mode === 'listings'
            ? 'bg-ocean-100 text-ocean-700 dark:bg-ocean-900/40 dark:text-ocean-200 border border-ocean-200 dark:border-ocean-800'
            : 'bg-aqua-100 text-aqua-700 dark:bg-aqua-900/40 dark:text-aqua-200 border border-aqua-200 dark:border-aqua-800'}">
          <Bookmark class="w-3.5 h-3.5" />
          {mode === 'listings' ? 'Boat Listings' : 'Boat Specifications'}
        </span>
      </div>

      <!-- Name Input -->
      <div>
        <Input
          bind:value={searchName}
          label="Search Name"
          placeholder="e.g., 40ft Bluewater Cruisers Under $100K"
          required
          error={error && !searchName.trim() ? error : ''}
          icon={editMode ? Edit3 : Bookmark}
        />
      </div>

      <!-- Email Notifications Card (solid surface - no translucent gradient) -->
      <div
        class="rounded-xl border border-border bg-card/80 dark:bg-neutral-900/60 shadow-sm overflow-hidden"
        data-testid="notifications-card"
      >
        <!-- Toggle Row -->
        <button
          type="button"
          onclick={() => notificationsEnabled = !notificationsEnabled}
          class="w-full flex items-start gap-3 p-4 text-left hover:bg-muted/30 transition-colors"
          aria-pressed={notificationsEnabled}
          data-testid="notifications-toggle"
        >
          <div class="shrink-0 w-10 h-10 rounded-lg flex items-center justify-center
            {notificationsEnabled
              ? 'bg-ocean-500/15 text-ocean-600 dark:text-ocean-300'
              : 'bg-muted text-muted-foreground'}">
            {#if notificationsEnabled}
              <Bell class="w-5 h-5" />
            {:else}
              <BellOff class="w-5 h-5" />
            {/if}
          </div>
          <div class="flex-1 min-w-0">
            <div class="text-sm font-semibold text-foreground">Email Notifications</div>
            <div class="text-xs text-muted-foreground mt-0.5">
              Get notified when new boats match your search criteria
            </div>
          </div>
          <!-- Toggle switch -->
          <div class="shrink-0 mt-0.5">
            <div class="relative inline-flex h-6 w-11 items-center rounded-full transition-colors
              {notificationsEnabled ? 'bg-ocean-500' : 'bg-neutral-300 dark:bg-neutral-600'}">
              <span class="inline-block h-5 w-5 transform rounded-full bg-white shadow transition-transform
                {notificationsEnabled ? 'translate-x-[22px]' : 'translate-x-0.5'}"></span>
            </div>
          </div>
        </button>

        <!-- Frequency Selector -->
        {#if notificationsEnabled}
          <div class="border-t border-border px-4 pt-3 pb-4">
            <div class="flex items-center gap-2 text-xs font-semibold text-muted-foreground uppercase tracking-wide mb-2.5">
              <Clock class="w-3.5 h-3.5" />
              Alert Frequency
            </div>
            <div class="grid grid-cols-3 gap-2" data-testid="notification-frequency">
              {#each frequencyOptions as option}
                {@const OptionIcon = option.icon}
                {@const isImmediate = option.value === 1}
                {@const isLocked = isImmediate && !canUseImmediateFrequency}
                {#if isLocked}
                  <button
                    type="button"
                    onclick={handleUpgrade}
                    class="relative flex flex-col items-center gap-1 p-2.5 rounded-lg border-2 border-dashed
                      border-purple-300/60 dark:border-purple-600/50 hover:border-purple-400 dark:hover:border-purple-500
                      hover:bg-purple-50/50 dark:hover:bg-purple-950/30 transition-all group"
                  >
                    <Lock class="absolute top-1.5 right-1.5 w-3 h-3 text-purple-500 dark:text-purple-400" />
                    <Zap class="w-4 h-4 text-purple-500 dark:text-purple-400" />
                    <span class="text-xs font-semibold text-purple-700 dark:text-purple-300">{option.label}</span>
                    <span class="text-[10px] text-purple-500 dark:text-purple-400">Pro Feature</span>
                  </button>
                {:else}
                  {@const isSelected = alertFrequency === option.value}
                  <button
                    type="button"
                    onclick={() => alertFrequency = option.value}
                    aria-pressed={isSelected}
                    class="relative flex flex-col items-center gap-1 p-2.5 rounded-lg border-2 transition-all
                      {isSelected
                        ? 'border-ocean-500 bg-ocean-50 dark:bg-ocean-900/40 shadow-sm'
                        : 'border-border bg-background/40 hover:border-ocean-300 dark:hover:border-ocean-700 hover:bg-muted/30'}"
                  >
                    {#if isSelected}
                      <div class="absolute top-1 right-1 w-3.5 h-3.5 rounded-full bg-ocean-500 flex items-center justify-center">
                        <Check class="w-2.5 h-2.5 text-white" />
                      </div>
                    {/if}
                    <OptionIcon class="w-4 h-4 {isSelected ? 'text-ocean-600 dark:text-ocean-300' : 'text-muted-foreground'}" />
                    <span class="text-xs font-semibold {isSelected ? 'text-ocean-700 dark:text-ocean-200' : 'text-foreground'}">
                      {option.label}
                    </span>
                    <span class="text-[10px] text-muted-foreground">{option.description}</span>
                  </button>
                {/if}
              {/each}
            </div>
          </div>
        {/if}
      </div>

      <!-- Filter Criteria Summary (grouped by section) -->
      <div class="rounded-xl border border-border bg-card/60 dark:bg-neutral-900/40 overflow-hidden">
        <div class="flex items-center justify-between px-4 py-3 bg-muted/30 border-b border-border">
          <div class="flex items-center gap-2">
            <Filter class="w-4 h-4 text-ocean-500 dark:text-ocean-400" />
            <span class="text-sm font-semibold text-foreground">Filter Criteria</span>
            <span class="inline-flex items-center justify-center min-w-[1.5rem] h-5 px-1.5 text-xs font-semibold
              {hasActiveFilters
                ? 'bg-ocean-500 text-white'
                : 'bg-muted text-muted-foreground'} rounded-full">
              {chips.length}
            </span>
          </div>
          {#if hasActiveFilters}
            <span class="text-xs text-muted-foreground">{groupedChips.length} section{groupedChips.length === 1 ? '' : 's'}</span>
          {/if}
        </div>

        {#if hasActiveFilters}
          <div class="divide-y divide-border max-h-72 overflow-y-auto" data-testid="filter-criteria-groups">
            {#each groupedChips as group (group.category)}
              <div class="px-4 py-2.5">
                <div class="flex items-center gap-2 mb-1.5">
                  <span class="text-[10px] font-bold uppercase tracking-wider text-muted-foreground">
                    {group.category}
                  </span>
                  <span class="flex-1 h-px bg-border"></span>
                </div>
                <div class="flex flex-wrap gap-1.5">
                  {#each group.chips as chip (chip.id)}
                    <span
                      class="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-medium
                        bg-ocean-50 text-ocean-700 border border-ocean-200
                        dark:bg-ocean-900/40 dark:text-ocean-200 dark:border-ocean-800"
                    >
                      {chip.label}
                    </span>
                  {/each}
                </div>
              </div>
            {/each}
          </div>
        {:else}
          <div class="px-4 py-8 text-center">
            <Filter class="w-8 h-8 mx-auto mb-2 text-muted-foreground/40" />
            <p class="text-sm text-muted-foreground">No filters applied</p>
            <p class="text-xs text-muted-foreground/70 mt-1">
              This search will match all {mode === 'listings' ? 'listings' : 'boat models'}.
              Close this dialog and apply filters first for a more targeted alert.
            </p>
          </div>
        {/if}
      </div>

      <!-- Error Message (non-name errors) -->
      {#if error && searchName.trim()}
        <div class="flex items-start gap-2 p-3 bg-red-50 dark:bg-red-950/40 border border-red-200 dark:border-red-900 rounded-lg" role="alert">
          <AlertTriangle class="w-4 h-4 text-red-500 mt-0.5 shrink-0" />
          <p class="text-sm text-red-700 dark:text-red-300">{error}</p>
        </div>
      {/if}
    </div>
  {/snippet}

  {#snippet footer()}
    <Button variant="ghost" onclick={handleClose} disabled={saving}>
      Cancel
    </Button>
    {#if hasReachedLimit}
      <Button
        variant="primary"
        onclick={handleUpgrade}
        data-testid="upgrade-prompt"
        class="bg-gradient-to-r from-purple-600 to-indigo-600 hover:from-purple-700 hover:to-indigo-700"
      >
        <Zap class="w-4 h-4 mr-2" />
        Upgrade to Pro
      </Button>
    {:else}
      <Button
        variant="primary"
        onclick={handleSave}
        disabled={saving || !searchName.trim()}
        data-testid="save-search-submit"
        class="bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600"
      >
        {#if saving}
          <Loader2 class="w-4 h-4 mr-2 animate-spin" />
          Saving...
        {:else}
          <Bookmark class="w-4 h-4 mr-2" />
          {editMode ? 'Update Search' : 'Save Search'}
        {/if}
      </Button>
    {/if}
  {/snippet}
</Modal>

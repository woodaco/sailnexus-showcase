<script lang="ts">
  import { untrack } from 'svelte';
  import { Ship, Search, Check, X, AlertCircle, Loader2, Plus, ChevronRight } from '@lucide/svelte';
  import type { BoatModelSuggestionDto, BoatModelMatchRequest } from '$lib/services/apiService';
  import { apiService } from '$lib/services/apiService';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import { fade, slide } from 'svelte/transition';

  interface Props {
    onmatch: (boat: BoatModelSuggestionDto | null) => void;
    oncreatenew: (data: { make: string; model: string }) => void;
    initialMake?: string;
    initialModel?: string;
    disabled?: boolean;
  }

  let {
    onmatch,
    oncreatenew,
    initialMake = '',
    initialModel = '',
    disabled = false
  }: Props = $props();

  // State
  let make = $state(untrack(() => initialMake));
  let model = $state(untrack(() => initialModel));
  let suggestions = $state<BoatModelSuggestionDto[]>([]);
  let isLoading = $state(false);
  let error = $state<string | null>(null);
  let showDropdown = $state(false);
  let selectedMatch = $state<BoatModelSuggestionDto | null>(null);
  let debounceTimer = $state<ReturnType<typeof setTimeout> | null>(null);

  // Derived
  let hasInput = $derived(make.length >= 2 && model.length >= 1);
  let canSearch = $derived(hasInput && !isLoading && !disabled);

  // Functions
  function debounceSearch() {
    if (debounceTimer) {
      clearTimeout(debounceTimer);
    }

    if (!hasInput) {
      suggestions = [];
      showDropdown = false;
      return;
    }

    debounceTimer = setTimeout(() => {
      fetchSuggestions();
    }, 300);
  }

  async function fetchSuggestions() {
    if (!hasInput) return;

    isLoading = true;
    error = null;

    try {
      const request: BoatModelMatchRequest = {
        make: make.trim(),
        model: model.trim(),
        maxSuggestions: 5
      };

      const response = await apiService.getBoatModelSuggestions(request);

      if (response.success && response.data) {
        suggestions = response.data;
        showDropdown = suggestions.length > 0 || hasInput;
      } else {
        suggestions = [];
        showDropdown = hasInput;
        if (response.error) {
          error = response.error;
        }
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to fetch suggestions';
      suggestions = [];
      showDropdown = hasInput;
    } finally {
      isLoading = false;
    }
  }

  function selectMatch(suggestion: BoatModelSuggestionDto) {
    selectedMatch = suggestion;
    showDropdown = false;
    make = suggestion.make;
    model = suggestion.model;
    onmatch(suggestion);
  }

  function clearSelection() {
    selectedMatch = null;
    make = '';
    model = '';
    suggestions = [];
    onmatch(null);
  }

  function handleCreateNew() {
    showDropdown = false;
    oncreatenew({ make: make.trim(), model: model.trim() });
  }

  function getConfidenceColor(score: number): string {
    if (score >= 0.8) return 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400';
    if (score >= 0.6) return 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400';
    return 'bg-orange-100 text-orange-800 dark:bg-orange-900/30 dark:text-orange-400';
  }

  function getConfidenceLabel(score: number): string {
    if (score >= 0.8) return 'High';
    if (score >= 0.6) return 'Medium';
    return 'Low';
  }

  function handleMakeInput(e: Event) {
    make = (e.target as HTMLInputElement).value;
    if (selectedMatch) {
      selectedMatch = null;
      onmatch(null);
    }
    debounceSearch();
  }

  function handleModelInput(e: Event) {
    model = (e.target as HTMLInputElement).value;
    if (selectedMatch) {
      selectedMatch = null;
      onmatch(null);
    }
    debounceSearch();
  }

  function handleInputFocus() {
    if (hasInput && suggestions.length > 0) {
      showDropdown = true;
    }
  }

  function handleClickOutside(e: MouseEvent) {
    const target = e.target as HTMLElement;
    if (!target.closest('.boat-matcher-container')) {
      showDropdown = false;
    }
  }

  $effect(() => {
    if (typeof window !== 'undefined') {
      document.addEventListener('click', handleClickOutside);
      return () => {
        document.removeEventListener('click', handleClickOutside);
      };
    }
  });
</script>

<div class="boat-matcher-container space-y-4">
  <!-- Selected Match Display -->
  {#if selectedMatch}
    <div transition:slide>
    <Card.Root class="border-green-200 dark:border-green-800 bg-green-50/50 dark:bg-green-950/20">
      <Card.Content class="p-4">
        <div class="flex items-center justify-between">
          <div class="flex items-center gap-3">
            <div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
              <Check class="w-5 h-5 text-green-600 dark:text-green-400" />
            </div>
            <div>
              <div class="font-semibold text-green-800 dark:text-green-200">
                {selectedMatch.fullName}
              </div>
              <div class="text-sm text-green-600 dark:text-green-400 flex items-center gap-2">
                <span>Matched</span>
                {#if selectedMatch.normalizationNote}
                  <span class="text-xs">({selectedMatch.normalizationNote})</span>
                {/if}
              </div>
            </div>
          </div>
          <Button.Root
            variant="ghost"
            size="sm"
            onclick={clearSelection}
            disabled={disabled}
            class="text-green-600 hover:text-green-800 dark:text-green-400 dark:hover:text-green-200"
          >
            <X class="w-4 h-4 mr-1" />
            Change
          </Button.Root>
        </div>

        <!-- Matched boat specs preview -->
        <div class="mt-3 pt-3 border-t border-green-200 dark:border-green-800 grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm">
          {#if selectedMatch.lengthOverall}
            <div>
              <span class="text-green-600 dark:text-green-400">Length:</span>
              <span class="font-medium ml-1">{selectedMatch.lengthOverall}' </span>
            </div>
          {/if}
          {#if selectedMatch.yearIntroduced}
            <div>
              <span class="text-green-600 dark:text-green-400">Years:</span>
              <span class="font-medium ml-1">
                {selectedMatch.yearIntroduced}{selectedMatch.yearDiscontinued ? `-${selectedMatch.yearDiscontinued}` : '+'}
              </span>
            </div>
          {/if}
          {#if selectedMatch.designer}
            <div>
              <span class="text-green-600 dark:text-green-400">Designer:</span>
              <span class="font-medium ml-1">{selectedMatch.designer}</span>
            </div>
          {/if}
          {#if selectedMatch.rigType}
            <div>
              <span class="text-green-600 dark:text-green-400">Rig:</span>
              <span class="font-medium ml-1">{selectedMatch.rigType}</span>
            </div>
          {/if}
        </div>
      </Card.Content>
    </Card.Root>
    </div>
  {:else}
    <!-- Input Fields -->
    <div class="relative">
      <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <!-- Make Input -->
        <div class="space-y-2">
          <label for="make-input" class="text-sm font-medium text-foreground">
            Make <span class="text-destructive">*</span>
          </label>
          <div class="relative">
            <Ship class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" />
            <input
              id="make-input"
              type="text"
              value={make}
              oninput={handleMakeInput}
              onfocus={handleInputFocus}
              disabled={disabled}
              placeholder="e.g., Catalina, Beneteau"
              class={cn(
                "w-full pl-10 pr-4 py-2.5 rounded-lg border bg-background",
                "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
                "disabled:opacity-50 disabled:cursor-not-allowed",
                error ? "border-destructive" : "border-input"
              )}
            />
          </div>
        </div>

        <!-- Model Input -->
        <div class="space-y-2">
          <label for="model-input" class="text-sm font-medium text-foreground">
            Model <span class="text-destructive">*</span>
          </label>
          <div class="relative">
            <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground" />
            <input
              id="model-input"
              type="text"
              value={model}
              oninput={handleModelInput}
              onfocus={handleInputFocus}
              disabled={disabled}
              placeholder="e.g., 380, Oceanis 41"
              class={cn(
                "w-full pl-10 pr-4 py-2.5 rounded-lg border bg-background",
                "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
                "disabled:opacity-50 disabled:cursor-not-allowed",
                error ? "border-destructive" : "border-input"
              )}
            />
            {#if isLoading}
              <Loader2 class="absolute right-3 top-1/2 -translate-y-1/2 w-4 h-4 text-muted-foreground animate-spin" />
            {/if}
          </div>
        </div>
      </div>

      <!-- Suggestions Dropdown -->
      {#if showDropdown}
        <div
          class="absolute z-50 w-full mt-2 bg-card border border-border rounded-lg shadow-lg overflow-hidden"
          transition:slide={{ duration: 200 }}
        >
          {#if suggestions.length > 0}
            <div class="max-h-80 overflow-y-auto">
              <div class="p-2 text-xs font-medium text-muted-foreground uppercase tracking-wider border-b">
                Matching Boat Models
              </div>
              {#each suggestions as suggestion (suggestion.boatId)}
                <button
                  type="button"
                  onclick={() => selectMatch(suggestion)}
                  class={cn(
                    "w-full p-3 text-left hover:bg-accent transition-colors",
                    "flex items-start gap-3 border-b last:border-b-0"
                  )}
                >
                  <!-- Thumbnail or Icon -->
                  <div class="flex-shrink-0">
                    {#if suggestion.primaryImageUrl}
                      <img
                        src={suggestion.primaryImageUrl}
                        alt={suggestion.fullName}
                        class="w-12 h-12 rounded-lg object-cover"
                      />
                    {:else}
                      <div class="w-12 h-12 rounded-lg bg-muted flex items-center justify-center">
                        <Ship class="w-6 h-6 text-muted-foreground" />
                      </div>
                    {/if}
                  </div>

                  <!-- Details -->
                  <div class="flex-1 min-w-0">
                    <div class="flex items-center justify-between gap-2">
                      <span class="font-medium truncate">{suggestion.fullName}</span>
                      <Badge class={cn("text-xs flex-shrink-0", getConfidenceColor(suggestion.confidenceScore))}>
                        {Math.round(suggestion.confidenceScore * 100)}% {getConfidenceLabel(suggestion.confidenceScore)}
                      </Badge>
                    </div>

                    <div class="text-sm text-muted-foreground mt-0.5 flex flex-wrap gap-x-3 gap-y-0.5">
                      {#if suggestion.lengthOverall}
                        <span>{suggestion.lengthOverall}'</span>
                      {/if}
                      {#if suggestion.yearIntroduced}
                        <span>{suggestion.yearIntroduced}{suggestion.yearDiscontinued ? `-${suggestion.yearDiscontinued}` : '+'}</span>
                      {/if}
                      {#if suggestion.designer}
                        <span>{suggestion.designer}</span>
                      {/if}
                    </div>

                    {#if suggestion.normalizationNote}
                      <div class="text-xs text-primary mt-1 flex items-center gap-1">
                        <AlertCircle class="w-3 h-3" />
                        {suggestion.normalizationNote}
                      </div>
                    {/if}
                  </div>

                  <ChevronRight class="w-4 h-4 text-muted-foreground flex-shrink-0" />
                </button>
              {/each}
            </div>
          {/if}

          <!-- Create New Option -->
          {#if hasInput}
            <button
              type="button"
              onclick={handleCreateNew}
              class={cn(
                "w-full p-3 text-left hover:bg-accent transition-colors",
                "flex items-center gap-3 border-t bg-muted/30"
              )}
            >
              <div class="w-12 h-12 rounded-lg bg-primary/10 flex items-center justify-center">
                <Plus class="w-6 h-6 text-primary" />
              </div>
              <div class="flex-1">
                <div class="font-medium text-primary">Create New Boat Model</div>
                <div class="text-sm text-muted-foreground">
                  "{make} {model}" not in database - add it now
                </div>
              </div>
              <ChevronRight class="w-4 h-4 text-primary" />
            </button>
          {/if}

          {#if !hasInput && suggestions.length === 0}
            <div class="p-4 text-center text-muted-foreground text-sm">
              Start typing make and model to see suggestions
            </div>
          {/if}
        </div>
      {/if}
    </div>

    <!-- Error Display -->
    {#if error}
      <div class="flex items-center gap-2 text-sm text-destructive" transition:fade>
        <AlertCircle class="w-4 h-4" />
        {error}
      </div>
    {/if}

    <!-- Helper Text -->
    <p class="text-xs text-muted-foreground">
      Start typing to search for existing boat models. We'll help correct common misspellings like "Catilna" to "Catalina".
    </p>
  {/if}
</div>

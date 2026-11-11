<script lang="ts">
  import { Search, X, Calendar, Ship, ChevronDown } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { type JourneyEventCategoryValue } from '$lib/types/journey';
  import { JOURNEY_FILTER_CHIP_CATEGORIES } from './journeyConstants';

  const filters = $derived(journeyStore.filters);

  // Single canonical source of category id / label / color — see
  // `journeyConstants.ts::JOURNEY_CATEGORY_META`. Previously this array was
  // re-declared inline here AND in JourneyInsightsView's `categoryDisplayLabels`
  // + `colorMap`, which caused label drift ("Broker" vs "Broker contact") —
  // T-0454.
  const chips = JOURNEY_FILTER_CHIP_CATEGORIES;

  // Distinct boats referenced in the event feed — used to populate the
  // "By boat" multiselect dropdown. Sorted by title.
  const distinctBoats = $derived.by(() => {
    const seen = new Map<number, string>();
    for (const e of journeyStore.events) {
      const id = e.boat?.boatListingId;
      if (id == null) continue;
      if (!seen.has(id)) seen.set(id, e.boat?.title ?? `Boat #${id}`);
    }
    return [...seen.entries()]
      .map(([id, title]) => ({ id, title }))
      .sort((a, b) => a.title.localeCompare(b.title));
  });

  // Advanced filter panel visibility — collapsed by default so the filter
  // bar stays compact for users who only need the category chips.
  let showAdvanced = $state(false);

  // Date range presets: clicking one sets from/to in one action.
  const datePresets = [
    { label: 'Last 7 days', days: 7 },
    { label: 'Last 30 days', days: 30 },
    { label: 'Last 90 days', days: 90 },
    { label: 'Last year', days: 365 }
  ];

  function applyDatePreset(days: number) {
    const to = new Date();
    const from = new Date();
    from.setDate(from.getDate() - days);
    journeyStore.setFilters({
      dateFrom: from.toISOString().slice(0, 10),
      dateTo: to.toISOString().slice(0, 10)
    });
  }

  function toggleCategory(cat: JourneyEventCategoryValue) {
    const next = new Set(filters.categories);
    if (next.has(cat)) next.delete(cat);
    else next.add(cat);
    journeyStore.setFilters({ categories: next });
  }

  function toggleBoat(boatId: number) {
    const next = new Set(filters.boatIds);
    if (next.has(boatId)) next.delete(boatId);
    else next.add(boatId);
    journeyStore.setFilters({ boatIds: next });
  }

  function clearAll() {
    journeyStore.setFilters({
      categories: new Set(),
      types: new Set(),
      boatIds: new Set(),
      dateFrom: null,
      dateTo: null,
      text: ''
    });
  }

  const anyActive = $derived(
    filters.categories.size > 0 ||
      filters.types.size > 0 ||
      filters.boatIds.size > 0 ||
      filters.text.length > 0 ||
      filters.dateFrom != null ||
      filters.dateTo != null
  );

  const activeAdvancedCount = $derived(
    (filters.boatIds.size > 0 ? 1 : 0) +
      (filters.dateFrom != null || filters.dateTo != null ? 1 : 0)
  );
</script>

<div
  class="rounded-2xl border border-border/60 dark:border-neutral-700/50
    bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-4"
  data-testid="journey-filter-bar"
>
  <!-- Text + advanced toggle + clear -->
  <div class="flex items-center gap-2 mb-3">
    <div class="relative flex-1">
      <Search
        class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-600 dark:text-neutral-400 pointer-events-none"
      />
      <input
        type="search"
        placeholder="Search entries…"
        value={filters.text}
        oninput={(e) => journeyStore.setFilters({ text: e.currentTarget.value })}
        class="w-full pl-9 pr-3 py-2 rounded-lg border border-border/60 dark:border-neutral-700/50
          bg-background dark:bg-neutral-950 text-sm
          focus:outline-none focus:ring-2 focus:ring-ocean-500/40"
      />
    </div>
    <button
      type="button"
      onclick={() => (showAdvanced = !showAdvanced)}
      class="flex items-center gap-1.5 px-3 py-2 rounded-lg text-xs font-medium
        {activeAdvancedCount > 0
          ? 'bg-ocean-500 text-white'
          : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}
        transition-colors"
      aria-expanded={showAdvanced}
    >
      Advanced
      {#if activeAdvancedCount > 0}
        <span class="px-1.5 rounded-full bg-white/25 text-[10px] font-bold">{activeAdvancedCount}</span>
      {/if}
      <ChevronDown class="w-3.5 h-3.5 transition-transform {showAdvanced ? 'rotate-180' : ''}" />
    </button>
    {#if anyActive}
      <button
        type="button"
        onclick={clearAll}
        class="flex items-center gap-1.5 px-3 py-2 rounded-lg
          text-xs font-medium text-neutral-600 dark:text-neutral-400
          hover:text-red-600 dark:hover:text-red-400
          hover:bg-red-50 dark:hover:bg-red-950/30 transition-colors"
      >
        <X class="w-3.5 h-3.5" />
        Clear
      </button>
    {/if}
  </div>

  <!-- Category chips -->
  <div class="flex flex-wrap gap-1.5">
    {#each chips as chip}
      {@const active = filters.categories.has(chip.id)}
      <button
        type="button"
        onclick={() => toggleCategory(chip.id)}
        aria-pressed={active}
        class="px-3 py-1.5 rounded-full text-xs font-medium
          transition-all duration-200
          {active
            ? chip.chipActiveClass
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {chip.label}
      </button>
    {/each}
  </div>

  <!-- Advanced filter panel: date range + boat multiselect.
       Collapsed by default so the filter bar stays compact. -->
  {#if showAdvanced}
    <div class="mt-4 pt-4 border-t border-border/40 dark:border-neutral-800/50 space-y-4">
      <!-- Date range -->
      <div>
        <div class="flex items-center gap-2 mb-2">
          <Calendar class="w-3.5 h-3.5 text-neutral-600 dark:text-neutral-400" />
          <span class="text-[11px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
            Date range
          </span>
        </div>
        <div class="flex flex-wrap items-center gap-2">
          {#each datePresets as preset}
            <button
              type="button"
              onclick={() => applyDatePreset(preset.days)}
              class="px-2.5 py-1 rounded-lg text-[11px] font-medium
                bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400
                hover:bg-ocean-100 dark:hover:bg-ocean-950/50 hover:text-ocean-700 dark:hover:text-ocean-300
                transition-colors"
            >
              {preset.label}
            </button>
          {/each}
          <div class="flex items-center gap-1.5 ml-auto">
            <input
              type="date"
              value={filters.dateFrom ?? ''}
              onchange={(e) => journeyStore.setFilters({ dateFrom: e.currentTarget.value || null })}
              class="px-2 py-1 rounded-lg text-[11px] border border-border/60 dark:border-neutral-700/50 bg-background dark:bg-neutral-950"
              aria-label="From date"
            />
            <span class="text-[11px] text-neutral-700 dark:text-neutral-300">→</span>
            <input
              type="date"
              value={filters.dateTo ?? ''}
              onchange={(e) => journeyStore.setFilters({ dateTo: e.currentTarget.value || null })}
              class="px-2 py-1 rounded-lg text-[11px] border border-border/60 dark:border-neutral-700/50 bg-background dark:bg-neutral-950"
              aria-label="To date"
            />
          </div>
        </div>
      </div>

      <!-- By boat multiselect -->
      {#if distinctBoats.length > 0}
        <div>
          <div class="flex items-center gap-2 mb-2">
            <Ship class="w-3.5 h-3.5 text-neutral-600 dark:text-neutral-400" />
            <span class="text-[11px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              By boat
              {#if filters.boatIds.size > 0}
                <span class="text-ocean-600 dark:text-ocean-400">· {filters.boatIds.size} selected</span>
              {/if}
            </span>
          </div>
          <div class="flex flex-wrap gap-1.5 max-h-32 overflow-y-auto">
            {#each distinctBoats as boat}
              {@const active = filters.boatIds.has(boat.id)}
              <button
                type="button"
                onclick={() => toggleBoat(boat.id)}
                class="px-2.5 py-1 rounded-full text-[11px] font-medium transition-all
                  {active
                    ? 'bg-violet-500 text-white shadow-depth-1'
                    : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
                aria-pressed={active}
              >
                {boat.title}
              </button>
            {/each}
          </div>
        </div>
      {/if}
    </div>
  {/if}
</div>

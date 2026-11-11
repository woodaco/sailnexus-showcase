<script lang="ts">
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import JourneyEventCard from './JourneyEventCard.svelte';
  import type { JourneyEvent } from '$lib/types/journey';
  import { JourneyEventType } from '$lib/types/journey';
  import { fly } from 'svelte/transition';
  import { Filter, LayoutList, Ship } from '@lucide/svelte';

  // "Significant only" mode — hides raw BoatViewed / BoatViewedRepeat /
  // NotificationReceived / NotificationOpened events so the Explorer persona
  // (5–50 events, most of which are views) sees only the moments that mattered.
  let significantOnly = $state(false);

  // Sort order — newest first is default; oldest first helps users read the
  // voyage as a narrative from the beginning.
  let sortOrder = $state<'newest' | 'oldest'>('newest');

  // Grouping mode — by day (chronological story) vs by boat (Shortlister
  // persona comparing candidates side by side).
  let groupingMode = $state<'day' | 'boat'>('day');

  const SIGNIFICANT_HIDDEN_TYPES = new Set<number>([
    JourneyEventType.BoatViewed,
    JourneyEventType.BoatViewedRepeat,
    JourneyEventType.NotificationReceived,
    JourneyEventType.NotificationOpened
  ]);

  const events = $derived.by(() => {
    const all = journeyStore.visibleEvents;
    const filtered = significantOnly
      ? all.filter((e) => !SIGNIFICANT_HIDDEN_TYPES.has(e.type))
      : all;
    if (sortOrder === 'oldest') {
      return filtered
        .slice()
        .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime());
    }
    return filtered;
  });

  const hiddenCount = $derived(
    significantOnly
      ? journeyStore.visibleEvents.filter((e) => SIGNIFICANT_HIDDEN_TYPES.has(e.type)).length
      : 0
  );

  // By-boat grouping: collects events into buckets keyed by boatListingId.
  // Events without a boat context go into a shared "Other" bucket at the end.
  interface BoatGroup {
    key: string;
    title: string;
    thumbnail: string | null;
    events: JourneyEvent[];
    latestTimestamp: string;
  }

  const groupedByBoat = $derived.by<BoatGroup[]>(() => {
    if (groupingMode !== 'boat') return [];
    const map = new Map<string, BoatGroup>();
    for (const e of events) {
      const id = e.boat?.boatListingId != null ? `boat:${e.boat.boatListingId}` : 'other';
      const title = e.boat?.title ?? (id === 'other' ? 'Other activity' : `Boat #${e.boat?.boatListingId}`);
      if (!map.has(id)) {
        map.set(id, {
          key: id,
          title,
          thumbnail: e.boat?.thumbnailUrl ?? null,
          events: [],
          latestTimestamp: e.timestamp
        });
      }
      const g = map.get(id)!;
      g.events.push(e);
      if (e.timestamp > g.latestTimestamp) g.latestTimestamp = e.timestamp;
    }
    // Sort by most-recent activity first, "Other" always last.
    return [...map.values()].sort((a, b) => {
      if (a.key === 'other') return 1;
      if (b.key === 'other') return -1;
      return a.latestTimestamp < b.latestTimestamp ? 1 : -1;
    });
  });

  // Group events by calendar day (UTC), newest day first.
  const groupedByDay = $derived.by(() => {
    const groups = new Map<string, { label: string; events: typeof events }>();
    for (const e of events) {
      const key = e.timestamp.slice(0, 10); // YYYY-MM-DD
      if (!groups.has(key)) {
        const d = new Date(e.timestamp);
        const label = d.toLocaleDateString(undefined, {
          weekday: 'long',
          year: 'numeric',
          month: 'long',
          day: 'numeric'
        });
        groups.set(key, { label, events: [] });
      }
      groups.get(key)!.events.push(e);
    }
    // Newest day first.
    return [...groups.entries()]
      .sort(([a], [b]) => (a < b ? 1 : -1))
      .map(([key, value]) => ({ key, ...value }));
  });

  const voyageDayNumber = $derived.by(() => {
    const chrono = journeyStore.chronological;
    if (chrono.length === 0) return (key: string) => 1;
    const firstDayMs = new Date(chrono[0].timestamp.slice(0, 10)).getTime();
    return (key: string) => {
      const dayMs = new Date(key).getTime();
      return Math.max(1, Math.floor((dayMs - firstDayMs) / 86_400_000) + 1);
    };
  });
</script>

<div class="space-y-4" data-testid="journey-logbook-view">
  <!-- T-0454: filter bar lives once at the page level (above the ribbon),
       shared with the timeline. The Logbook reads the same filter state
       from journeyStore so removing it here doesn't lose any functionality. -->

  <!-- Logbook toolbar: significant-only + sort order + grouping mode.
       Dense single row so power users can reshape the view in two clicks. -->
  <div class="flex items-center justify-between gap-3 px-1 flex-wrap">
    <label class="flex items-center gap-2 cursor-pointer select-none">
      <div
        class="relative w-9 h-5 rounded-full transition-colors
          {significantOnly ? 'bg-ocean-500' : 'bg-neutral-300 dark:bg-neutral-700'}"
      >
        <input
          type="checkbox"
          bind:checked={significantOnly}
          class="sr-only"
          aria-label="Show only significant entries"
        />
        <div
          class="absolute top-0.5 left-0.5 w-4 h-4 rounded-full bg-white shadow
            transition-transform {significantOnly ? 'translate-x-4' : ''}"
        ></div>
      </div>
      <span class="flex items-center gap-1.5 text-xs font-medium text-neutral-700 dark:text-neutral-300">
        <Filter class="w-3.5 h-3.5" />
        Significant only
      </span>
    </label>

    <div class="flex items-center gap-3">
      {#if significantOnly && hiddenCount > 0}
        <span class="text-[11px] text-neutral-600 dark:text-neutral-400 italic">
          {hiddenCount} view{hiddenCount === 1 ? '' : 's'} hidden
        </span>
      {/if}

      <!-- Sort order toggle -->
      <div class="inline-flex rounded-lg border border-border/60 dark:border-neutral-700/50 overflow-hidden">
        <button
          type="button"
          onclick={() => (sortOrder = 'newest')}
          class="px-2.5 py-1 text-[11px] font-medium transition-colors
            {sortOrder === 'newest' ? 'bg-ocean-500 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
        >
          Newest
        </button>
        <button
          type="button"
          onclick={() => (sortOrder = 'oldest')}
          class="px-2.5 py-1 text-[11px] font-medium transition-colors border-l border-border/60 dark:border-neutral-700/50
            {sortOrder === 'oldest' ? 'bg-ocean-500 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
        >
          Oldest
        </button>
      </div>

      <!-- Grouping mode toggle -->
      <div class="inline-flex rounded-lg border border-border/60 dark:border-neutral-700/50 overflow-hidden">
        <button
          type="button"
          onclick={() => (groupingMode = 'day')}
          title="Group by day"
          class="px-2 py-1 transition-colors
            {groupingMode === 'day' ? 'bg-ocean-500 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
          aria-label="Group by day"
        >
          <LayoutList class="w-3.5 h-3.5" />
        </button>
        <button
          type="button"
          onclick={() => (groupingMode = 'boat')}
          title="Group by boat"
          class="px-2 py-1 transition-colors border-l border-border/60 dark:border-neutral-700/50
            {groupingMode === 'boat' ? 'bg-ocean-500 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
          aria-label="Group by boat"
        >
          <Ship class="w-3.5 h-3.5" />
        </button>
      </div>
    </div>
  </div>

  {#if events.length === 0}
    <div
      class="rounded-2xl border border-border/60 dark:border-neutral-700/50
        bg-card dark:bg-neutral-900/60 p-12 text-center"
    >
      <p class="text-neutral-600 dark:text-neutral-400">
        No log entries match your filters. Try widening the date range or clearing categories.
      </p>
    </div>
  {:else if groupingMode === 'boat'}
    {#each groupedByBoat as group, gi (group.key)}
      <div in:fly={{ y: 10, duration: 300, delay: Math.min(gi * 40, 300) }}>
        <div
          class="sticky top-0 z-10 bg-background/90 dark:bg-neutral-950/90 backdrop-blur-sm
            py-2 mb-2 flex items-center gap-3"
        >
          {#if group.thumbnail}
            <img src={group.thumbnail} alt={group.title} class="w-10 h-10 rounded-lg object-cover ring-1 ring-border/60 dark:ring-neutral-700/50" loading="lazy" />
          {:else}
            <div class="w-10 h-10 rounded-lg bg-gradient-to-br from-ocean-500/20 to-aqua-500/20 flex items-center justify-center">
              <Ship class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
            </div>
          {/if}
          <div class="flex-1 min-w-0">
            <div class="text-sm font-bold text-neutral-900 dark:text-white truncate">{group.title}</div>
            <div class="text-[10px] text-neutral-600 dark:text-neutral-400">
              {group.events.length} {group.events.length === 1 ? 'entry' : 'entries'}
            </div>
          </div>
        </div>
        <div class="space-y-2 mb-6">
          {#each group.events as event, ei (event.id)}
            <div in:fly={{ x: -10, duration: 280, delay: ei * 25 }}>
              <JourneyEventCard {event} index={ei} />
            </div>
          {/each}
        </div>
      </div>
    {/each}
  {:else}
    {#each groupedByDay as group, gi (group.key)}
      <div in:fly={{ y: 10, duration: 300, delay: Math.min(gi * 40, 300) }}>
        <div
          class="journey-day-header sticky top-0 z-10 bg-background/90 dark:bg-neutral-950/90 backdrop-blur-sm
            py-2 mb-2 text-[11px] text-ocean-700 dark:text-ocean-400 font-semibold"
        >
          <span class="tabular-nums">Day {voyageDayNumber(group.key)}</span>
          <span class="mx-2 text-neutral-300 dark:text-neutral-700">·</span>
          <span>{group.label}</span>
          <span class="mx-2 text-neutral-300 dark:text-neutral-700">·</span>
          <span class="text-neutral-600 dark:text-neutral-400 normal-case">
            {group.events.length} {group.events.length === 1 ? 'entry' : 'entries'}
          </span>
        </div>
        <div class="space-y-2">
          {#each group.events as event, ei (event.id)}
            <div in:fly={{ x: -10, duration: 280, delay: ei * 25 }}>
              <JourneyEventCard {event} index={ei} />
            </div>
          {/each}
        </div>
      </div>
    {/each}

    {#if journeyStore.nextCursor}
      <div class="pt-4 flex justify-center">
        <button type="button"
          onclick={() => journeyStore.loadMore()}
          disabled={journeyStore.loadingMore}
          class="px-6 py-2.5 rounded-xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 hover:bg-neutral-50 dark:hover:bg-neutral-800
            text-sm font-medium text-neutral-700 dark:text-neutral-300
            transition-colors disabled:opacity-50"
        >
          {journeyStore.loadingMore ? 'Loading…' : 'Load more log entries'}
        </button>
      </div>
    {/if}
  {/if}
</div>

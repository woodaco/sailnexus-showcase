<script lang="ts">
  /**
   * Rich detail panel for a single journey event. Opens when any event card
   * is clicked in the logbook, a waypoint is clicked on the globe, or a
   * thread entry is activated. Shows:
   *   - Full title, timestamp (relative + absolute)
   *   - Boat thumbnail + clickable link (if boat-bound)
   *   - Location with inline mini-map coordinates
   *   - Metadata key/value pairs (human-readable)
   *   - Related events at the same port or for the same boat
   *   - "Jump on globe" button → scrubs cursor to event time + centers map
   *   - "Open boat listing" button → navigates to boat detail page
   *
   * Rendered as a fixed overlay via a portal-style fixed element. Escape
   * closes it; clicking outside the panel closes it.
   */

  import { onMount, onDestroy } from 'svelte';
  import { fly, fade, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import { goto } from '$app/navigation';
    import { lookupIcon } from './journeyIconLookup';
  import { X, MapPin, Clock, Navigation, ExternalLink, Sailboat, Circle } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import type { JourneyEvent } from '$lib/types/journey';
  import { JourneyEventCategory } from '$lib/types/journey';
  import { focusTrap } from '$lib/actions/focusTrap';

  const event = $derived<JourneyEvent | null>(
    journeyStore.events.find((e) => e.id === journeyStore.selectedEventId) ?? null
  );

  const relatedEvents = $derived.by(() => {
    if (!event) return [] as JourneyEvent[];
    const all = journeyStore.events;
    const byBoat = event.boat?.boatListingId
      ? all.filter((e) => e.id !== event.id && e.boat?.boatListingId === event.boat?.boatListingId)
      : [];
    const byPort = event.location?.displayName
      ? all.filter(
          (e) =>
            e.id !== event.id &&
            !byBoat.some((b) => b.id === e.id) &&
            e.location?.displayName === event.location?.displayName
        )
      : [];
    return [...byBoat.slice(0, 5), ...byPort.slice(0, 3)];
  });

  const absoluteTime = $derived(
    event ? new Date(event.timestamp).toLocaleString(undefined, {
      weekday: 'long',
      year: 'numeric',
      month: 'long',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    }) : ''
  );

  const relativeTime = $derived(event ? formatRelative(event.timestamp) : '');

  const metadataEntries = $derived.by(() => {
    if (!event) return [] as Array<{ key: string; label: string; value: string }>;
    const entries: Array<{ key: string; label: string; value: string }> = [];
    for (const [k, v] of Object.entries(event.metadata ?? {})) {
      if (v == null || v === '' || v === 0 || v === false) continue;
      entries.push({ key: k, label: humanizeKey(k), value: humanizeValue(k, v) });
    }
    return entries;
  });

  function iconFor(name: string): typeof Circle {
    return lookupIcon(name, Circle);
  }

  function categoryBubbleClass(c: number): string {
    switch (c) {
      case JourneyEventCategory.Sighting:
        return 'bg-gradient-to-br from-sky-500 to-cyan-500';
      case JourneyEventCategory.Interest:
        return 'bg-gradient-to-br from-rose-500 to-pink-500';
      case JourneyEventCategory.Hail:
        return 'bg-gradient-to-br from-orange-500 to-red-500';
      case JourneyEventCategory.Boarding:
        return 'bg-gradient-to-br from-emerald-500 to-teal-500';
      case JourneyEventCategory.SeaTrial:
        return 'bg-gradient-to-br from-teal-500 to-cyan-500';
      case JourneyEventCategory.Provisioning:
        return 'bg-gradient-to-br from-violet-500 to-purple-500';
      case JourneyEventCategory.Commendation:
      case JourneyEventCategory.Commitment:
        return 'bg-gradient-to-br from-amber-500 to-yellow-500';
      default:
        return 'bg-gradient-to-br from-slate-500 to-slate-600';
    }
  }

  function humanizeKey(key: string): string {
    return key
      .replace(/([A-Z])/g, ' $1')
      .replace(/[_-]/g, ' ')
      .replace(/^./, (c) => c.toUpperCase())
      .trim();
  }

  function humanizeValue(key: string, value: unknown): string {
    if (typeof value === 'number') {
      if (key.toLowerCase().includes('price') || key.toLowerCase().includes('amount') || key.toLowerCase().includes('payment')) {
        return `$${value.toLocaleString()}`;
      }
      if (key.toLowerCase().includes('percent') || key === 'pct') {
        return `${value}%`;
      }
      return value.toLocaleString();
    }
    if (typeof value === 'boolean') return value ? 'Yes' : 'No';
    return String(value);
  }

  function formatRelative(iso: string): string {
    const diffMs = Date.now() - new Date(iso).getTime();
    if (diffMs < 60_000) return 'just now';
    const mins = Math.floor(diffMs / 60_000);
    if (mins < 60) return `${mins} minute${mins === 1 ? '' : 's'} ago`;
    const hours = Math.floor(mins / 60);
    if (hours < 24) return `${hours} hour${hours === 1 ? '' : 's'} ago`;
    const days = Math.floor(hours / 24);
    if (days < 7) return `${days} day${days === 1 ? '' : 's'} ago`;
    const weeks = Math.floor(days / 7);
    if (weeks < 5) return `${weeks} week${weeks === 1 ? '' : 's'} ago`;
    const months = Math.floor(days / 30);
    if (months < 12) return `${months} month${months === 1 ? '' : 's'} ago`;
    return `${Math.floor(days / 365)} year${Math.floor(days / 365) === 1 ? '' : 's'} ago`;
  }

  function close() {
    journeyStore.selectEvent(null);
  }

  function jumpOnGlobe() {
    if (!event) return;
    // Scrub to this event's timestamp so the sailboat animates to it.
    journeyStore.scrubTo(new Date(event.timestamp).getTime());
    // Scroll the page up so the globe is visible.
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
    // Dispatch a custom event the globe listens for to pan itself.
    if (typeof window !== 'undefined') {
      window.dispatchEvent(new CustomEvent('journey:pan-to-event', { detail: { eventId: event.id } }));
    }
  }

  function openBoat() {
    if (event?.boat?.boatListingId) {
      goto(`/app/boat-listings/${event.boat.boatListingId}`);
      close();
    }
  }

  function selectRelated(e: JourneyEvent) {
    journeyStore.selectEvent(e.id);
  }

  let modalEl = $state<HTMLDivElement | null>(null);
  let closeBtnEl = $state<HTMLButtonElement | null>(null);
  let previouslyFocused: HTMLElement | null = null;
  // Tracks open/close transitions so we only capture the previously-focused
  // element ONCE per open (not on every selectedEventId change — important
  // because the user can click "Related entries" inside the modal which
  // swaps the selected event without closing the modal).
  let wasOpen = false;

  function handleKey(e: KeyboardEvent) {
    if (!event) return;
    if (e.key === 'Escape') {
      e.preventDefault();
      close();
      return;
    }
    if (e.key === 'Tab' && modalEl) {
      // Simple focus trap: keep Tab cycling within the modal.
      const focusable = modalEl.querySelectorAll<HTMLElement>(
        'button, [href], input, select, textarea, [tabindex]:not([tabindex="-1"])'
      );
      if (focusable.length === 0) return;
      const first = focusable[0];
      const last = focusable[focusable.length - 1];
      const active = document.activeElement as HTMLElement | null;
      if (e.shiftKey && active === first) {
        e.preventDefault();
        last.focus();
      } else if (!e.shiftKey && active === last) {
        e.preventDefault();
        first.focus();
      } else if (active && !modalEl.contains(active)) {
        // Focus escaped somehow — pull it back.
        e.preventDefault();
        first.focus();
      }
    }
  }

  // Auto-focus the close button when the modal opens, and restore focus to
  // the previously-focused element when it closes. Only acts on open/close
  // transitions so navigating between related events inside the modal
  // doesn't trample the real previous-focus.
  $effect(() => {
    const isOpen = event != null;
    if (isOpen && !wasOpen) {
      previouslyFocused = document.activeElement as HTMLElement | null;
      queueMicrotask(() => closeBtnEl?.focus());
    } else if (!isOpen && wasOpen && previouslyFocused) {
      previouslyFocused.focus();
      previouslyFocused = null;
    }
    wasOpen = isOpen;
  });

  onMount(() => {
    window.addEventListener('keydown', handleKey);
  });

  onDestroy(() => {
    window.removeEventListener('keydown', handleKey);
  });
</script>

{#if event}
  {@const Icon = iconFor(event.icon)}
  <div
    class="fixed inset-0 z-[700] flex items-end md:items-center justify-center p-0 md:p-4"
    in:fade={{ duration: 200 }}
    out:fade={{ duration: 150 }}
  >
    <!-- Backdrop -->
    <button
      type="button"
      class="absolute inset-0 bg-slate-950/70 backdrop-blur-sm"
      aria-label="Close event detail"
      onclick={close}
    ></button>

    <!-- Panel -->
    <div
      bind:this={modalEl}
      role="dialog"
      aria-modal="true"
      aria-labelledby="journey-event-detail-title"
      class="relative w-full md:max-w-2xl max-h-[92vh] overflow-y-auto
        rounded-t-3xl md:rounded-3xl
        bg-card dark:bg-neutral-900 border border-border/60 dark:border-neutral-700/50
        shadow-2xl"
      in:fly={{ y: 30, duration: 320, easing: cubicOut }}
      out:fly={{ y: 20, duration: 180 }}
      data-testid="journey-event-detail-modal"
      use:focusTrap={true}
    >
      <!-- Header -->
      <div class="relative p-5 md:p-6 border-b border-border/60 dark:border-neutral-800/60">
        <button
          bind:this={closeBtnEl}
          type="button"
          onclick={close}
          class="absolute top-4 right-4 p-2 rounded-lg
            text-neutral-500 hover:text-neutral-900 dark:text-neutral-400 dark:hover:text-white
            hover:bg-neutral-100 dark:hover:bg-neutral-800 transition-colors
            focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
          aria-label="Close"
        >
          <X class="w-5 h-5" />
        </button>

        <div class="flex items-start gap-4 pr-10">
          <div
            class="shrink-0 w-14 h-14 rounded-2xl flex items-center justify-center text-white shadow-depth-2 {categoryBubbleClass(
              event.category
            )}"
          >
            <Icon class="w-7 h-7" />
          </div>
          <div class="flex-1 min-w-0">
            <h2
              id="journey-event-detail-title"
              class="text-xl md:text-2xl font-bold text-neutral-900 dark:text-white leading-tight"
              style="font-family: 'Cal Sans', Inter, sans-serif;"
            >
              {event.title}
            </h2>
            {#if event.subtitle}
              <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">{event.subtitle}</p>
            {/if}
            <div class="flex flex-wrap items-center gap-3 mt-2 text-xs text-neutral-600 dark:text-neutral-400">
              <span class="flex items-center gap-1">
                <Clock class="w-3 h-3" />
                {relativeTime}
              </span>
              <span class="text-neutral-600 dark:text-neutral-400">·</span>
              <span class="font-mono tabular-nums">{absoluteTime}</span>
            </div>
          </div>
        </div>
      </div>

      <!-- Body -->
      <div class="p-5 md:p-6 space-y-5">
        {#if event.description}
          <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">
            {event.description}
          </p>
        {/if}

        <!-- Boat context -->
        {#if event.boat}
          <div
            class="rounded-2xl border border-border/60 dark:border-neutral-700/50
              bg-neutral-50/60 dark:bg-neutral-800/40 p-4"
          >
            <div class="flex items-center gap-2 mb-3">
              <Sailboat class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
              <span class="text-[10px] uppercase tracking-wider font-bold text-neutral-600 dark:text-neutral-400">
                The vessel
              </span>
            </div>
            <div class="flex items-center gap-4">
              {#if event.boat.thumbnailUrl}
                <img
                  src={event.boat.thumbnailUrl}
                  alt={event.boat.title ?? 'Boat'}
                  class="w-24 h-24 rounded-xl object-cover border border-border/60 dark:border-neutral-700/50"
                  loading="lazy"
                />
              {:else}
                <div class="w-24 h-24 rounded-xl bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-950/40 dark:to-aqua-950/40 flex items-center justify-center">
                  <Sailboat class="w-10 h-10 text-ocean-500 dark:text-ocean-400" />
                </div>
              {/if}
              <div class="flex-1 min-w-0">
                <h4 class="font-bold text-neutral-900 dark:text-white text-sm truncate">
                  {event.boat.title ?? 'Unnamed vessel'}
                </h4>
                <div class="text-xs text-neutral-600 dark:text-neutral-400 space-y-0.5 mt-1">
                  {#if event.boat.make || event.boat.model}
                    <div>{[event.boat.make, event.boat.model].filter(Boolean).join(' ')}</div>
                  {/if}
                  {#if event.boat.year}
                    <div>{event.boat.year}</div>
                  {/if}
                  {#if event.boat.lengthFeet}
                    <div>{event.boat.lengthFeet} ft</div>
                  {/if}
                  {#if event.boat.price}
                    <div class="font-mono font-bold text-ocean-600 dark:text-ocean-400 tabular-nums">
                      ${Number(event.boat.price).toLocaleString()}
                    </div>
                  {/if}
                </div>
              </div>
            </div>
            <button
              type="button"
              onclick={openBoat}
              class="mt-3 w-full inline-flex items-center justify-center gap-2 px-4 py-2 rounded-xl
                bg-gradient-to-r from-ocean-600 to-aqua-500 hover:from-ocean-700 hover:to-aqua-600
                text-white text-sm font-semibold shadow-ocean transition-all duration-300
                hover:scale-[1.01] active:scale-[0.99]"
            >
              <ExternalLink class="w-4 h-4" />
              Open boat listing
            </button>
          </div>
        {/if}

        <!-- Location -->
        {#if event.location?.displayName || event.location?.latitude != null}
          <div
            class="rounded-2xl border border-border/60 dark:border-neutral-700/50
              bg-neutral-50/60 dark:bg-neutral-800/40 p-4"
          >
            <div class="flex items-center gap-2 mb-2">
              <MapPin class="w-4 h-4 text-rose-500 dark:text-rose-400" />
              <span class="text-[10px] uppercase tracking-wider font-bold text-neutral-600 dark:text-neutral-400">
                Port of record
              </span>
            </div>
            {#if event.location?.displayName}
              <div class="font-semibold text-neutral-900 dark:text-white text-sm">
                {event.location.displayName}
              </div>
            {/if}
            {#if event.location?.country}
              <div class="text-xs text-neutral-600 dark:text-neutral-400">{event.location.country}</div>
            {/if}
            {#if event.location?.latitude != null && event.location?.longitude != null}
              <div class="mt-2 font-mono text-[11px] text-neutral-600 dark:text-neutral-400 tabular-nums">
                {event.location.latitude.toFixed(4)}°, {event.location.longitude.toFixed(4)}°
              </div>
            {/if}
            <button
              type="button"
              onclick={jumpOnGlobe}
              class="mt-3 w-full inline-flex items-center justify-center gap-2 px-4 py-2 rounded-xl
                bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700
                text-neutral-700 dark:text-neutral-300 text-sm font-semibold transition-colors"
            >
              <Navigation class="w-4 h-4" />
              Show on globe
            </button>
          </div>
        {/if}

        <!-- Metadata -->
        {#if metadataEntries.length > 0}
          <div>
            <div class="text-[10px] uppercase tracking-wider font-bold text-neutral-600 dark:text-neutral-400 mb-2">
              Details
            </div>
            <div class="grid grid-cols-2 gap-2">
              {#each metadataEntries as m (m.key)}
                <div
                  class="rounded-lg border border-border/60 dark:border-neutral-800/60
                    bg-neutral-50/60 dark:bg-neutral-800/40 p-2.5"
                >
                  <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
                    {m.label}
                  </div>
                  <div class="text-sm font-mono font-semibold text-neutral-900 dark:text-white tabular-nums truncate">
                    {m.value}
                  </div>
                </div>
              {/each}
            </div>
          </div>
        {/if}

        <!-- Related events -->
        {#if relatedEvents.length > 0}
          <div>
            <div class="text-[10px] uppercase tracking-wider font-bold text-neutral-600 dark:text-neutral-400 mb-2">
              Related log entries
            </div>
            <div class="space-y-1.5">
              {#each relatedEvents as rel (rel.id)}
                {@const RelIcon = iconFor(rel.icon)}
                <button
                  type="button"
                  onclick={() => selectRelated(rel)}
                  class="group w-full text-left flex items-center gap-3 px-3 py-2 rounded-xl
                    bg-neutral-50/60 dark:bg-neutral-800/40 hover:bg-ocean-50 dark:hover:bg-ocean-950/30
                    border border-border/60 dark:border-neutral-800/60 hover:border-ocean-400
                    transition-all duration-200"
                >
                  <div class="w-7 h-7 rounded-lg flex items-center justify-center text-white shrink-0 {categoryBubbleClass(rel.category)}">
                    <RelIcon class="w-3.5 h-3.5" />
                  </div>
                  <div class="flex-1 min-w-0">
                    <div class="text-xs font-semibold text-neutral-900 dark:text-white truncate">
                      {rel.title}
                    </div>
                    {#if rel.subtitle}
                      <div class="text-[10px] text-neutral-600 dark:text-neutral-400 truncate">
                        {rel.subtitle}
                      </div>
                    {/if}
                  </div>
                  <span class="text-[10px] text-neutral-600 dark:text-neutral-400 font-mono tabular-nums shrink-0">
                    {formatRelative(rel.timestamp)}
                  </span>
                </button>
              {/each}
            </div>
          </div>
        {/if}
      </div>
    </div>
  </div>
{/if}

<script lang="ts">
  import type { JourneyEvent } from '$lib/types/journey';
  import { JourneyEventCategory } from '$lib/types/journey';
  import { Circle, Globe, MapPin } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { lookupIcon } from './journeyIconLookup';
  import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';

  let { event, index = 0, compact = false }: { event: JourneyEvent; index?: number; compact?: boolean } = $props();

  // Resolve the Lucide icon component by name with a graceful fallback.
  const IconComponent = $derived(lookupIcon(event.icon, Circle));

  const accentClass = $derived(categoryAccentClass(event.category));
  const iconBubbleClass = $derived(categoryIconBubbleClass(event.category));

  const timeAgo = $derived(formatRelative(event.timestamp));
  const absoluteTime = $derived(formatAbsolute(event.timestamp));

  function categoryAccentClass(c: number): string {
    switch (c) {
      case JourneyEventCategory.Sighting:
        return 'journey-card-accent-sighting';
      case JourneyEventCategory.Interest:
        return 'journey-card-accent-interest';
      case JourneyEventCategory.Hail:
        return 'journey-card-accent-hail';
      case JourneyEventCategory.Boarding:
        return 'journey-card-accent-boarding';
      case JourneyEventCategory.SeaTrial:
        return 'journey-card-accent-sea-trial';
      case JourneyEventCategory.Provisioning:
        return 'journey-card-accent-provisioning';
      case JourneyEventCategory.Commendation:
        return 'journey-card-accent-commendation';
      case JourneyEventCategory.Commitment:
        return 'journey-card-accent-commendation';
      default:
        return 'journey-card-accent-system';
    }
  }

  // Tailwind JIT cannot process dynamically interpolated class names, so we use a
  // fixed set of utility classes (defined in app.css) keyed by category rather than
  // attempting to build classes from event.gradientFrom / event.gradientTo. The
  // raw gradient tokens are still used later by the globe waypoint markers.
  function categoryIconBubbleClass(c: number): string {
    switch (c) {
      case JourneyEventCategory.Sighting:
        return 'journey-bubble-sighting';
      case JourneyEventCategory.Interest:
        return 'journey-bubble-interest';
      case JourneyEventCategory.Hail:
        return 'journey-bubble-hail';
      case JourneyEventCategory.Boarding:
        return 'journey-bubble-boarding';
      case JourneyEventCategory.SeaTrial:
        return 'journey-bubble-sea-trial';
      case JourneyEventCategory.Provisioning:
        return 'journey-bubble-provisioning';
      case JourneyEventCategory.Commendation:
        return 'journey-bubble-commendation';
      case JourneyEventCategory.Commitment:
        return 'journey-bubble-commendation';
      default:
        return 'journey-bubble-system';
    }
  }

  function formatRelative(iso: string): string {
    const diffMs = Date.now() - new Date(iso).getTime();
    if (diffMs < 60_000) return 'just now';
    const mins = Math.floor(diffMs / 60_000);
    if (mins < 60) return `${mins}m ago`;
    const hours = Math.floor(mins / 60);
    if (hours < 24) return `${hours}h ago`;
    const days = Math.floor(hours / 24);
    if (days < 7) return `${days}d ago`;
    const weeks = Math.floor(days / 7);
    if (weeks < 5) return `${weeks}w ago`;
    const months = Math.floor(days / 30);
    if (months < 12) return `${months}mo ago`;
    return `${Math.floor(days / 365)}y ago`;
  }

  function formatAbsolute(iso: string): string {
    const d = new Date(iso);
    return d.toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      year: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    });
  }

  function activate() {
    // Open the rich detail modal rather than navigating away. The modal
    // provides a deeper-context view (boat, related events, metadata) and
    // a "Show on globe" action that pans the hero map to the waypoint.
    journeyStore.selectEvent(event.id);
  }

  function showOnGlobe(e: MouseEvent) {
    // Stop the click from bubbling up to the card's activate() handler —
    // otherwise we'd both pan the globe AND open the modal, which is a
    // double-action that feels off.
    e.stopPropagation();
    if (typeof window === 'undefined') return;
    if (event.location?.latitude == null || event.location?.longitude == null) return;
    // The globe listens for this custom event and flies to the waypoint.
    window.dispatchEvent(
      new CustomEvent('journey:pan-to-event', { detail: { eventId: event.id } })
    );
    // Scroll the page back to the top so the user actually sees the globe
    // react to their action (the logbook is typically below the fold).
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  const hasCoordinates = $derived(
    event.location?.latitude != null && event.location?.longitude != null
  );
</script>

<div class="group relative" data-testid="journey-event-card" data-event-id={event.id}>
<button
  type="button"
  onclick={activate}
  class="w-full text-left overflow-hidden rounded-2xl
    bg-card dark:bg-neutral-900/60 backdrop-blur-sm
    border border-border/60 dark:border-neutral-700/50
    shadow-depth-1 hover:shadow-depth-3
    transition-all duration-300 hover:scale-[1.005]
    focus-visible:ring-2 focus-visible:ring-ocean-500 focus-visible:outline-none"
  style="animation-delay: {index * 40}ms;"
>
  <!-- Category accent bar -->
  <div class="h-1 {accentClass}"></div>

  <div class="p-4 md:p-5 flex gap-4">
    <!-- Icon bubble -->
    <div
      class="shrink-0 w-12 h-12 rounded-xl flex items-center justify-center
        shadow-depth-1 text-white {iconBubbleClass}"
    >
      <IconComponent class="w-5 h-5" />
    </div>

    <!-- Body -->
    <div class="flex-1 min-w-0">
      <div class="flex items-start justify-between gap-3">
        <h4 class="text-base md:text-lg font-semibold text-neutral-900 dark:text-white leading-tight">
          <GlossaryText text={event.title ?? ''} />
        </h4>
        <time
          class="shrink-0 text-xs font-medium text-neutral-600 dark:text-neutral-400 tabular-nums"
          title={absoluteTime}
          datetime={event.timestamp}
        >
          {timeAgo}
        </time>
      </div>

      {#if event.subtitle}
        <p class="mt-1 text-sm text-neutral-600 dark:text-neutral-400 truncate">
          <GlossaryText text={event.subtitle ?? ''} />
        </p>
      {/if}

      {#if !compact && event.description}
        <p class="mt-2 text-sm text-neutral-600 dark:text-neutral-400 leading-relaxed">
          {event.description}
        </p>
      {/if}

      {#if !compact && event.location?.displayName}
        <div class="mt-2 inline-flex items-center gap-1.5 text-xs text-neutral-600 dark:text-neutral-400">
          <MapPin class="w-3 h-3" />
          <span>{event.location.displayName}</span>
        </div>
      {/if}
    </div>

    {#if !compact && event.boat?.thumbnailUrl}
      <div class="shrink-0 w-20 h-20 rounded-lg overflow-hidden ring-1 ring-border/60 dark:ring-neutral-700/50">
        <img
          src={event.boat.thumbnailUrl}
          alt={event.boat.title ?? 'Boat'}
          class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-300"
          loading="lazy"
        />
      </div>
    {/if}
  </div>
</button>
{#if !compact && hasCoordinates}
  <!-- "Show on globe" hover action — sibling of the card button (not nested)
       to avoid invalid-HTML button-in-button structures. Absolute positioned
       on the wrapping .group div so it hovers over the card's top-right. -->
  <button
    type="button"
    onclick={showOnGlobe}
    title="Show on the globe"
    aria-label="Show on the globe"
    class="absolute top-2 right-2 z-10 flex items-center gap-1 px-2 py-1 rounded-lg
      bg-ocean-700 hover:bg-ocean-800 text-white text-xs font-semibold
      shadow-depth-1 hover:shadow-depth-2
      opacity-0 group-hover:opacity-100 focus-visible:opacity-100
      transition-opacity duration-200"
  >
    <Globe class="w-3 h-3" />
    <span>Globe</span>
  </button>
{/if}
</div>

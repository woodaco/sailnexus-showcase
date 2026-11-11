<script lang="ts">
  /**
   * Persistent "Now showing" strip between the globe and the event ribbon.
   * Narrates whichever event the playback cursor is sitting on — event title,
   * real date, location, and an "Open →" button into the boat thread.
   *
   * This is what makes playback feel like a story instead of a screensaver.
   * Updates every RAF frame during playback; on idle it shows the most recent
   * event as a resting state.
   */

  import { ArrowRight, MapPin, Clock, Circle } from '@lucide/svelte';
    import { lookupIcon } from './journeyIconLookup';
  import { goto } from '$app/navigation';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JourneyEventCategory, type JourneyEventCategoryValue } from '$lib/types/journey';

  const event = $derived(journeyStore.eventAtCursor);
  const idx = $derived(journeyStore.cursorEventIndex);
  const totalEvents = $derived(journeyStore.chronological.length);
  const legFrac = $derived(journeyStore.legProgress);

  const categoryLabel = $derived.by(() => {
    if (!event) return '';
    return categoryLabelFor(event.category);
  });

  function categoryLabelFor(cat: JourneyEventCategoryValue): string {
    switch (cat) {
      case JourneyEventCategory.Sighting: return 'Sighted';
      case JourneyEventCategory.Interest: return 'Anchored';
      case JourneyEventCategory.Hail: return 'Hailed';
      case JourneyEventCategory.Boarding: return 'Boarded';
      case JourneyEventCategory.SeaTrial: return 'Sea trial';
      case JourneyEventCategory.Provisioning: return 'Provisioned';
      case JourneyEventCategory.Commitment: return 'Committed';
      case JourneyEventCategory.Commendation: return 'Earned';
      case JourneyEventCategory.System: return 'System';
      default: return 'Logged';
    }
  }

  const EventIcon = $derived(event ? lookupIcon(event.icon, Circle) : Circle);

  const relativeDate = $derived.by(() => {
    if (!event) return '';
    const then = new Date(event.timestamp).getTime();
    const now = Date.now();
    const diffMs = now - then;
    const days = Math.floor(diffMs / 86_400_000);
    if (days < 1) return 'today';
    if (days < 7) return `${days} day${days === 1 ? '' : 's'} ago`;
    if (days < 30) return `${Math.floor(days / 7)} week${days < 14 ? '' : 's'} ago`;
    if (days < 365) return `${Math.floor(days / 30)} month${days < 60 ? '' : 's'} ago`;
    return `${Math.floor(days / 365)} year${days < 730 ? '' : 's'} ago`;
  });

  const absoluteDate = $derived.by(() => {
    if (!event) return '';
    return new Date(event.timestamp).toLocaleDateString(undefined, {
      month: 'short',
      day: 'numeric',
      year: 'numeric'
    });
  });

  const location = $derived(
    event?.location?.displayName ?? event?.location?.marinaName ?? event?.location?.city ?? null
  );

  function openEvent() {
    if (!event) return;
    if (event.actionUrl) {
      goto(event.actionUrl);
    } else {
      journeyStore.selectEvent(event.id);
    }
  }
</script>

{#if event}
  <div
    class="rounded-2xl border border-ocean-500/20
      bg-gradient-to-r from-slate-950/90 via-ocean-950/70 to-slate-950/90
      backdrop-blur-md shadow-depth-2 overflow-hidden
      transition-all duration-300"
    data-testid="journey-now-showing-panel"
    aria-live="polite"
    aria-atomic="true"
  >
    <div class="grid grid-cols-[auto_1fr_auto] gap-3 md:gap-4 items-center px-3 py-2.5 md:px-4 md:py-3">
      <!-- Thumbnail or icon chip -->
      <div
        class="relative shrink-0 w-14 h-14 md:w-16 md:h-16 rounded-xl overflow-hidden
          border border-ocean-400/30
          bg-gradient-to-br from-ocean-700/40 to-aqua-700/40
          flex items-center justify-center"
      >
        {#if event.boat?.thumbnailUrl}
          <img
            src={event.boat.thumbnailUrl}
            alt={event.boat.title ?? 'boat'}
            class="w-full h-full object-cover"
            loading="lazy"
          />
        {:else}
          <EventIcon class="w-6 h-6 text-ocean-200" />
        {/if}
        <div
          class="absolute inset-0 ring-1 ring-inset ring-white/5 rounded-xl pointer-events-none"
        ></div>
      </div>

      <!-- Caption -->
      <div class="min-w-0">
        <div class="flex items-center gap-2 mb-0.5">
          <span class="text-xs uppercase tracking-[0.18em] text-aqua-200 font-bold">
            {categoryLabel}
          </span>
          {#if totalEvents > 0}
            <span class="text-xs text-ocean-200 font-mono tabular-nums">
              · entry {idx + 1} of {totalEvents}
            </span>
          {/if}
        </div>
        <p class="text-sm md:text-base font-semibold text-white truncate">
          {event.title}
        </p>
        <div class="flex items-center gap-3 mt-0.5 text-xs text-ocean-100">
          <span class="inline-flex items-center gap-1">
            <Clock class="w-3 h-3" />
            <span class="whitespace-nowrap">
              <span class="text-ocean-200">{relativeDate}</span>
              <span class="text-ocean-200"> · {absoluteDate}</span>
            </span>
          </span>
          {#if location}
            <span class="inline-flex items-center gap-1 truncate">
              <MapPin class="w-3 h-3" />
              <span class="truncate">{location}</span>
            </span>
          {/if}
        </div>
      </div>

      <!-- Open button -->
      <button
        type="button"
        onclick={openEvent}
        class="group inline-flex items-center gap-1.5 px-3 py-2 rounded-lg
          bg-white/5 hover:bg-white/10 border border-white/10 hover:border-ocean-400/40
          text-ocean-100 hover:text-white text-xs font-semibold
          transition-all duration-200
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
        aria-label={`Open details for ${event.title}`}
      >
        <span class="hidden sm:inline">Open</span>
        <ArrowRight class="w-3.5 h-3.5 transition-transform duration-200 group-hover:translate-x-0.5" />
      </button>
    </div>

    <!-- Leg progress wisp: subtle bar at the bottom tracing how far along the
         current leg the cursor sits. Subliminal cue during playback. -->
    <div class="h-0.5 bg-ocean-950/60">
      <div
        class="h-full bg-gradient-to-r from-aqua-400 via-ocean-400 to-sunset-400 transition-[width] duration-100"
        style:width={`${legFrac * 100}%`}
      ></div>
    </div>
  </div>
{/if}

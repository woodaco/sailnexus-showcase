<script lang="ts">
  /**
   * Active Pursuits cockpit strip — a horizontal rail that renders above the
   * hero globe when any boats are currently `Pursuing`. For each pursuit it
   * shows the boat, days in status, the most recent event, and a contextual
   * next-best-action button (contact broker → schedule showing → request
   * survey → financing) derived from the events already in the timeline.
   *
   * This is the Pursuer persona's cockpit. For users with zero pursuits the
   * strip renders nothing — personas with fewer events see the usual hero.
   */

  import { fly } from 'svelte/transition';
  import { Target, Calendar, ClipboardList, Phone, Banknote, ChevronRight } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { JourneyEventType } from '$lib/types/journey';

  interface PursuitCard {
    boatListingId: number;
    title: string;
    thumbnailUrl: string | null;
    lastEventTimestamp: string;
    lastEventTitle: string;
    nextAction: { label: string; icon: typeof Target; url: string };
    eventCount: number;
    daysSinceFirstEvent: number;
  }

  // Group events by boat and surface the ones that are meaningful for
  // cockpit display. "Active pursuit" is currently inferred from the
  // presence of an InterestStatusChanged → Pursuing event since we don't
  // carry the UserFavorite.Status through the journey feed yet. Falls back
  // to "any boat with a broker inquiry or showing request in the last 60
  // days" so the strip has something to show on older data.
  const pursuits = $derived.by<PursuitCard[]>(() => {
    const events = journeyStore.events;
    if (events.length === 0) return [];

    // Per-boat state accumulator.
    const byBoat = new Map<number, {
      title: string;
      thumb: string | null;
      firstTs: string;
      lastTs: string;
      lastTitle: string;
      count: number;
      hasInquiry: boolean;
      hasShowingRequest: boolean;
      hasShowingCompleted: boolean;
      hasSurveyRequest: boolean;
      hasFinancingInquiry: boolean;
      isPursuing: boolean;
    }>();

    for (const e of events) {
      const id = e.boat?.boatListingId;
      if (id == null) continue;
      const existing = byBoat.get(id) ?? {
        title: e.boat?.title ?? 'Boat listing',
        thumb: e.boat?.thumbnailUrl ?? null,
        firstTs: e.timestamp,
        lastTs: e.timestamp,
        lastTitle: e.title,
        count: 0,
        hasInquiry: false,
        hasShowingRequest: false,
        hasShowingCompleted: false,
        hasSurveyRequest: false,
        hasFinancingInquiry: false,
        isPursuing: false
      };
      existing.count += 1;
      if (e.timestamp > existing.lastTs) {
        existing.lastTs = e.timestamp;
        existing.lastTitle = e.title;
      }
      if (e.timestamp < existing.firstTs) existing.firstTs = e.timestamp;
      if (e.type === JourneyEventType.BrokerInquirySent) existing.hasInquiry = true;
      if (e.type === JourneyEventType.ShowingRequested) existing.hasShowingRequest = true;
      if (e.type === JourneyEventType.ShowingCompleted) existing.hasShowingCompleted = true;
      if (e.type === JourneyEventType.SurveyRequested) existing.hasSurveyRequest = true;
      if (e.type === JourneyEventType.FinancingInquirySent) existing.hasFinancingInquiry = true;
      if (e.type === JourneyEventType.InterestStatusChanged) {
        // Status metadata is serialized as a number under `status` (see
        // FavoriteCollector). 1 = Pursuing. Anything else is a different state.
        const st = (e.metadata?.status ?? e.metadata?.newStatus) as unknown;
        if (st === 1 || st === 'Pursuing') existing.isPursuing = true;
      }
      byBoat.set(id, existing);
    }

    const cards: PursuitCard[] = [];
    const now = Date.now();
    for (const [boatId, state] of byBoat.entries()) {
      // A pursuit is: explicitly marked Pursuing OR has a committing event
      // (broker inquiry / showing / survey / financing) without being Passed.
      const isPursuit = state.isPursuing
        || state.hasInquiry
        || state.hasShowingRequest
        || state.hasSurveyRequest
        || state.hasFinancingInquiry;
      if (!isPursuit) continue;

      // Compute the next-best-action based on which committing events are
      // missing. The progression is: contact → showing → survey → financing.
      let nextAction: PursuitCard['nextAction'];
      const detailUrl = `/app/boat-listings/${boatId}`;
      if (!state.hasInquiry) {
        nextAction = { label: 'Contact broker', icon: Phone, url: `${detailUrl}#contact` };
      } else if (!state.hasShowingRequest) {
        nextAction = { label: 'Schedule showing', icon: Calendar, url: `${detailUrl}#showing` };
      } else if (!state.hasShowingCompleted) {
        nextAction = { label: 'View showing', icon: Calendar, url: detailUrl };
      } else if (!state.hasSurveyRequest) {
        nextAction = { label: 'Request survey', icon: ClipboardList, url: `${detailUrl}#survey` };
      } else if (!state.hasFinancingInquiry) {
        nextAction = { label: 'Explore financing', icon: Banknote, url: `${detailUrl}#financing` };
      } else {
        nextAction = { label: 'Open boat', icon: ChevronRight, url: detailUrl };
      }

      const firstMs = new Date(state.firstTs).getTime();
      const days = Math.max(1, Math.floor((now - firstMs) / 86_400_000));

      cards.push({
        boatListingId: boatId,
        title: state.title,
        thumbnailUrl: state.thumb,
        lastEventTimestamp: state.lastTs,
        lastEventTitle: state.lastTitle,
        nextAction,
        eventCount: state.count,
        daysSinceFirstEvent: days
      });
    }

    // Most recently active first.
    return cards.sort((a, b) => (a.lastEventTimestamp < b.lastEventTimestamp ? 1 : -1));
  });

  function openBoat(card: PursuitCard) {
    goto(card.nextAction.url);
  }
</script>

{#if pursuits.length > 0}
  <section
    class="rounded-3xl border border-rose-200/50 dark:border-rose-800/40
      bg-gradient-to-br from-rose-50/80 via-white to-orange-50/60
      dark:from-rose-950/30 dark:via-neutral-950 dark:to-orange-950/20
      shadow-depth-1 p-5 mb-4"
    in:fly={{ y: -10, duration: 350 }}
    data-testid="journey-active-pursuits-strip"
  >
    <div class="flex items-center justify-between mb-3">
      <div class="flex items-center gap-2">
        <div class="w-7 h-7 rounded-lg bg-rose-500/20 dark:bg-rose-500/30 flex items-center justify-center">
          <Target class="w-4 h-4 text-rose-600 dark:text-rose-400" />
        </div>
        <div>
          <h2
            class="text-sm font-bold text-neutral-900 dark:text-white"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            Active pursuits
          </h2>
          <p class="text-[11px] text-neutral-600 dark:text-neutral-400">
            {pursuits.length} {pursuits.length === 1 ? 'boat' : 'boats'} you're actively tracking
          </p>
        </div>
      </div>
    </div>

    <div class="flex gap-3 overflow-x-auto pb-1">
      {#each pursuits as card, i (card.boatListingId)}
        {@const ActionIcon = card.nextAction.icon}
        <button
          type="button"
          onclick={() => openBoat(card)}
          aria-label={`Open boat: ${card.title}`}
          class="shrink-0 w-[280px] text-left rounded-2xl border border-border/60
            dark:border-neutral-700/50 bg-card dark:bg-neutral-900/70
            hover:border-rose-300 dark:hover:border-rose-600/60
            hover:shadow-depth-2 transition-all p-3 group"
          in:fly={{ x: 10, duration: 280, delay: i * 40 }}
        >
          <div class="flex items-center gap-3 mb-2">
            <div class="shrink-0 w-14 h-14 rounded-xl overflow-hidden bg-neutral-200 dark:bg-neutral-800">
              {#if card.thumbnailUrl}
                <img src={card.thumbnailUrl} alt={card.title} class="w-full h-full object-cover" loading="lazy" />
              {:else}
                <div class="w-full h-full flex items-center justify-center text-neutral-400">
                  <Target class="w-5 h-5" />
                </div>
              {/if}
            </div>
            <div class="flex-1 min-w-0">
              <h3 class="text-sm font-bold text-neutral-900 dark:text-white truncate">
                {card.title}
              </h3>
              <div class="flex items-center gap-1.5 mt-0.5">
                <span class="text-[10px] px-1.5 py-0.5 rounded-full bg-rose-100 dark:bg-rose-950/50 text-rose-700 dark:text-rose-300 font-semibold">
                  Pursuing
                </span>
                <span class="text-[10px] text-neutral-600 dark:text-neutral-400">
                  · {card.daysSinceFirstEvent}d · {card.eventCount} entries
                </span>
              </div>
            </div>
          </div>
          <div class="text-[11px] text-neutral-600 dark:text-neutral-400 truncate mb-2">
            Latest: {card.lastEventTitle}
          </div>
          <div
            class="flex items-center justify-between gap-2 pt-2 border-t border-border/40 dark:border-neutral-800/50"
          >
            <div class="flex items-center gap-1.5 text-xs font-semibold text-rose-600 dark:text-rose-400">
              <ActionIcon class="w-3.5 h-3.5" />
              <span>{card.nextAction.label}</span>
            </div>
            <ChevronRight class="w-4 h-4 text-neutral-400 group-hover:text-rose-500 transition-colors" />
          </div>
        </button>
      {/each}
    </div>
  </section>
{/if}

<script lang="ts">
  /**
   * "The Boats" — the merged Threads + Dream Boats view.
   *
   * Defaults to Following (the thread browser, gently filterable to
   * Pursuing / Shortlisted / Passed). Switches to Dreams for dream-boat
   * matches the user is hunting for. One place to answer "which boats am I
   * tracking?" in every sense.
   */

  import { fly } from 'svelte/transition';
  import {
    Ship,
    Share2,
    Sparkles,
    BookmarkPlus,
    ArrowRight,
    Phone,
    Calendar,
    ClipboardList,
    Banknote,
    CheckCircle2
  } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import {
    JOURNEY_STAGE_DISPLAY,
    JourneyEventType,
    InterestStatus,
    type JourneyThread
  } from '$lib/types/journey';
  import JourneyEventCard from './JourneyEventCard.svelte';
  import JourneyDreamBoatsView from './JourneyDreamBoatsView.svelte';

  type BoatsSubtab = 'following' | 'pursuing' | 'shortlist' | 'passed' | 'dreams';

  let subtab = $state<BoatsSubtab>('following');

  const threads = $derived(journeyStore.threads);
  const selectedKey = $derived(journeyStore.selectedThreadKey);
  const pursuitIds = $derived(journeyStore.activePursuitBoatIds);

  const latestStatusByBoat = $derived.by<Map<number, number>>(() => {
    const map = new Map<number, number>();
    const chrono = journeyStore.events
      .slice()
      .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime());
    for (const e of chrono) {
      if (e.type !== JourneyEventType.InterestStatusChanged) continue;
      const bid = e.boat?.boatListingId;
      if (bid == null) continue;
      const md = e.metadata as Record<string, unknown> | undefined;
      const raw = md?.status ?? md?.newStatus;
      const n = typeof raw === 'number'
        ? raw
        : typeof raw === 'string'
          ? ((InterestStatus as Record<string, number>)[raw] ?? -1)
          : -1;
      if (n >= 0) map.set(bid, n);
    }
    return map;
  });

  function boatIdOf(t: JourneyThread): number | null {
    const m = /^boat:(\d+)$/.exec(t.threadKey);
    return m ? parseInt(m[1], 10) : null;
  }

  const segmentedThreads = $derived.by(() => {
    const boatThreads = threads.filter((t) => t.threadKind === 'boat');
    return {
      all: threads,
      pursuing: boatThreads.filter((t) => {
        const id = boatIdOf(t);
        return id != null && pursuitIds.has(id);
      }),
      shortlist: boatThreads.filter((t) => {
        const id = boatIdOf(t);
        if (id == null) return false;
        const s = latestStatusByBoat.get(id);
        return !pursuitIds.has(id) && (s === undefined || s === InterestStatus.Watching);
      }),
      passed: boatThreads.filter((t) => {
        const id = boatIdOf(t);
        if (id == null) return false;
        return latestStatusByBoat.get(id) === InterestStatus.Passed;
      })
    };
  });

  const visibleThreads = $derived.by<JourneyThread[]>(() => {
    switch (subtab) {
      case 'pursuing': return segmentedThreads.pursuing;
      case 'shortlist': return segmentedThreads.shortlist;
      case 'passed': return segmentedThreads.passed;
      default: return segmentedThreads.all;
    }
  });

  const selectedThread = $derived.by<JourneyThread | null>(() => {
    if (!selectedKey) return null;
    return threads.find((t) => t.threadKey === selectedKey) ?? null;
  });

  const selectedEvents = $derived.by(() => {
    if (!selectedThread) return [];
    const ids = new Set(selectedThread.eventIds);
    return journeyStore.events.filter((e) => ids.has(e.id));
  });

  function stageLabelFor(code: number | null | undefined): string {
    if (code == null) return 'Unknown stage';
    return JOURNEY_STAGE_DISPLAY.find((d) => d.code === code)?.name ?? 'Unknown stage';
  }

  function selectThread(key: string) {
    journeyStore.selectThread(selectedKey === key ? null : key);
  }

  function nextBestAction(thread: JourneyThread): { label: string; icon: typeof Phone; url: string } | null {
    if (thread.threadKind !== 'boat') return null;
    const id = boatIdOf(thread);
    if (id == null) return null;
    const threadEventIds = new Set(thread.eventIds);
    const threadEvents = journeyStore.events.filter((e) => threadEventIds.has(e.id));
    const types = new Set(threadEvents.map((e) => e.type));
    const detailUrl = `/app/boat-listings/${id}`;
    if (!types.has(JourneyEventType.BoatFavorited)) return { label: 'Favorite this boat', icon: BookmarkPlus, url: detailUrl };
    if (!types.has(JourneyEventType.BrokerInquirySent)) return { label: 'Contact the broker', icon: Phone, url: `${detailUrl}#contact` };
    if (!types.has(JourneyEventType.ShowingRequested)) return { label: 'Schedule a showing', icon: Calendar, url: `${detailUrl}#showing` };
    if (!types.has(JourneyEventType.ShowingCompleted)) return { label: 'Prep for the showing', icon: Calendar, url: detailUrl };
    if (!types.has(JourneyEventType.SurveyRequested)) return { label: 'Request a survey', icon: ClipboardList, url: `${detailUrl}#survey` };
    if (!types.has(JourneyEventType.FinancingInquirySent)) return { label: 'Explore financing', icon: Banknote, url: `${detailUrl}#financing` };
    return { label: 'All steps complete', icon: CheckCircle2, url: detailUrl };
  }

  function takeAction(thread: JourneyThread, e: MouseEvent | KeyboardEvent) {
    e.stopPropagation();
    const action = nextBestAction(thread);
    if (action) goto(action.url);
  }

  const subtabs: Array<{ id: BoatsSubtab; label: string; icon: typeof Ship; count: () => number }> = [
    { id: 'following', label: 'Following', icon: Ship, count: () => segmentedThreads.all.length },
    { id: 'pursuing', label: 'Pursuing', icon: ArrowRight, count: () => segmentedThreads.pursuing.length },
    { id: 'shortlist', label: 'Shortlist', icon: BookmarkPlus, count: () => segmentedThreads.shortlist.length },
    { id: 'passed', label: 'Passed', icon: Share2, count: () => segmentedThreads.passed.length },
    { id: 'dreams', label: 'Dreams', icon: Sparkles, count: () => journeyStore.dreamBoats.length }
  ];
</script>

<div class="space-y-4" data-testid="journey-boats-view">
  <div
    class="inline-flex flex-wrap items-center gap-1 p-1 rounded-xl
      bg-card/80 dark:bg-neutral-900/60 border border-border/60 dark:border-neutral-700/50
      shadow-depth-1"
    role="tablist"
  >
    {#each subtabs as tab}
      {@const count = tab.count()}
      <button
        type="button"
        role="tab"
        aria-selected={subtab === tab.id}
        onclick={() => (subtab = tab.id)}
        class="flex items-center gap-2 px-3 py-1.5 rounded-lg text-xs font-semibold
          transition-colors
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none
          {subtab === tab.id
            ? 'bg-gradient-to-r from-ocean-600 to-aqua-500 text-white shadow-ocean-lg'
            : 'text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
      >
        <tab.icon class="w-3.5 h-3.5" />
        <span>{tab.label}</span>
        <span
          class="px-1.5 py-0.5 rounded-md text-[10px] tabular-nums
            {subtab === tab.id ? 'bg-white/20 text-white' : 'bg-neutral-200/60 dark:bg-neutral-800/60 text-neutral-600 dark:text-neutral-400'}"
        >{count}</span>
      </button>
    {/each}
  </div>

  {#if subtab === 'dreams'}
    <JourneyDreamBoatsView />
  {:else if visibleThreads.length === 0}
    <div class="rounded-2xl border border-border/60 dark:border-neutral-700/50 bg-card dark:bg-neutral-900/60 p-12 text-center">
      <Ship class="w-10 h-10 mx-auto text-neutral-300 dark:text-neutral-700 mb-3" />
      <p class="text-neutral-600 dark:text-neutral-400">
        {#if subtab === 'pursuing'}
          No boats are marked Pursuing yet. Flip a favorite's interest status when you're ready to commit.
        {:else if subtab === 'shortlist'}
          Your shortlist is empty. Favorite boats to start tracking them here.
        {:else if subtab === 'passed'}
          No boats have been passed on. Mark ones you've ruled out so your shortlist stays focused.
        {:else}
          No boats are being followed yet — they'll appear here as you favorite, inquire, or otherwise engage.
        {/if}
      </p>
    </div>
  {:else}
    <div class="grid grid-cols-1 md:grid-cols-2 gap-3">
      {#each visibleThreads as thread, i (thread.threadKey)}
        {@const isBoat = thread.threadKind === 'boat'}
        {@const isSelected = selectedKey === thread.threadKey}
        {@const action = nextBestAction(thread)}
        {@const threadBoatId = boatIdOf(thread) ?? -1}
        {@const isActivePursuit = threadBoatId >= 0 && pursuitIds.has(threadBoatId)}
        <div class="group relative">
          <button
            type="button"
            onclick={() => selectThread(thread.threadKey)}
            class="w-full text-left rounded-2xl border p-4
              bg-card dark:bg-neutral-900/60 backdrop-blur-sm
              transition-all duration-300 hover:shadow-depth-2
              focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ocean-400
              {isSelected
                ? 'border-ocean-500 shadow-ocean-lg ring-2 ring-ocean-200 dark:ring-ocean-800'
                : isActivePursuit
                  ? 'border-rose-300 dark:border-rose-700/60 shadow-depth-1 ring-1 ring-rose-200/60 dark:ring-rose-900/40'
                  : 'border-border/60 dark:border-neutral-700/50 shadow-depth-1'}"
            in:fly={{ y: 10, duration: 300, delay: Math.min(i * 40, 400) }}
          >
            {#if isActivePursuit}
              <div
                class="absolute -top-2 left-4 px-2 py-0.5 rounded-full
                  bg-gradient-to-r from-rose-500 to-orange-500 text-white
                  text-[9px] font-bold uppercase tracking-wider
                  shadow-[0_2px_8px_rgba(244,63,94,0.45)]"
              >Active pursuit</div>
            {/if}
            <div class="flex items-start gap-3">
              <div
                class="shrink-0 w-11 h-11 rounded-xl flex items-center justify-center
                  {isBoat
                    ? 'bg-gradient-to-br from-violet-500 to-purple-500'
                    : 'bg-gradient-to-br from-aqua-500 to-cyan-500'}
                  text-white shadow-depth-1"
              >
                {#if isBoat}<Ship class="w-5 h-5" />{:else}<BookmarkPlus class="w-5 h-5" />{/if}
              </div>
              <div class="flex-1 min-w-0">
                <div class="flex items-center justify-between gap-2">
                  <h4 class="font-bold text-neutral-900 dark:text-white truncate">{thread.title}</h4>
                  <ArrowRight
                    class="w-4 h-4 shrink-0 text-ocean-500 transition-transform duration-200
                      {isSelected ? 'rotate-90' : 'group-hover:translate-x-0.5'}"
                  />
                </div>
                <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-0.5 line-clamp-2">{thread.summary}</p>
                <div class="flex items-center gap-2 mt-2">
                  <span
                    class="px-2 py-0.5 rounded-full text-[10px] font-semibold
                      bg-gradient-to-r from-ocean-600 to-aqua-500 text-white"
                  >{stageLabelFor(thread.stageCode)}</span>
                  <span class="text-[10px] text-neutral-600 dark:text-neutral-400">
                    {thread.eventCount} {thread.eventCount === 1 ? 'entry' : 'entries'}
                  </span>
                </div>

                {#if action}
                  {@const ActionIcon = action.icon}
                  <div
                    class="mt-3 inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg
                      bg-ocean-500/10 dark:bg-ocean-500/20 text-ocean-700 dark:text-ocean-300
                      text-[11px] font-semibold
                      hover:bg-ocean-500 hover:text-white
                      cursor-pointer transition-colors"
                    onclick={(e) => takeAction(thread, e)}
                    role="button"
                    tabindex="0"
                    onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); takeAction(thread, e); } }}
                  >
                    <ActionIcon class="w-3 h-3" />
                    <span>{action.label}</span>
                  </div>
                {/if}
              </div>
            </div>
          </button>
        </div>
      {/each}
    </div>

    {#if selectedThread}
      <div
        class="rounded-2xl border border-ocean-500/40 dark:border-ocean-700/40
          bg-gradient-to-br from-ocean-50/40 to-aqua-50/30
          dark:from-ocean-950/30 dark:to-aqua-950/20
          shadow-depth-2 p-4 md:p-5"
        in:fly={{ y: 10, duration: 300 }}
      >
        <div class="flex items-center justify-between mb-4">
          <h3 class="text-base font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
            {selectedThread.title}
          </h3>
          <button
            type="button"
            onclick={() => journeyStore.selectThread(null)}
            class="text-xs text-neutral-700 dark:text-neutral-300 hover:text-neutral-900 dark:hover:text-neutral-100 transition-colors"
          >Close</button>
        </div>
        <div class="space-y-2">
          {#each selectedEvents as event (event.id)}
            <JourneyEventCard {event} compact />
          {/each}
        </div>
      </div>
    {/if}
  {/if}
</div>

<script lang="ts">
  /**
   * Compact voyage preview for the dashboard Overview tab. Replaces the old
   * `ActivityTimelineWidget` in-place — same slot, same vibe, but the timeline
   * is now the user's voyage: stage pill, miles/ports/days/entries stats, a
   * few recent log entries, and a prominent CTA to the full /app/voyage page.
   *
   * The component loads its own data from the journey store so the parent
   * Overview tab doesn't need to know about voyage internals.
   */

  import { onMount } from 'svelte';
  import { goto } from '$app/navigation';
  import { fly } from 'svelte/transition';
    import { lookupIcon } from './journeyIconLookup';
  import { Compass, Anchor, Waves, MapPin, ArrowRight, Sailboat, Loader2, Award, Circle, Target } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import {
    JOURNEY_STAGE_DISPLAY,
    JourneyEventCategory,
    JourneyEventType
  } from '$lib/types/journey';

  const ONE_DAY_MS = 86_400_000;

  // Only load if we don't already have events (dashboard may be revisited).
  onMount(() => {
    if (journeyStore.events.length === 0 && !journeyStore.loading) {
      void journeyStore.load();
    }
    journeyStore.subscribeToLiveEvents();
  });

  const events = $derived(journeyStore.events);
  const loading = $derived(journeyStore.loading);
  const currentStage = $derived(journeyStore.currentStage);
  const milesSailed = $derived(journeyStore.totalNauticalMiles);
  const portsVisited = $derived(journeyStore.distinctPorts);
  const daysAtSea = $derived(journeyStore.daysAtSea);

  // Pursuit-mode stats — iteration 2 addition. When the user has at least one
  // active pursuit the dashboard preview flips from a generic "voyage stats"
  // rail to a Pursuer-focused readout showing how many boats they're actively
  // tracking + how many showings are upcoming.
  const pursuitCount = $derived(journeyStore.activePursuitBoatIds.size);
  const upcomingShowingsCount = $derived.by(() => {
    // Count ShowingRequested/Confirmed events tied to pursuit boats whose
    // timestamp is today or in the future.
    const nowMs = Date.now();
    const pursuitIds = journeyStore.activePursuitBoatIds;
    return events.filter((e) => {
      if (
        e.type !== JourneyEventType.ShowingRequested &&
        e.type !== JourneyEventType.ShowingConfirmed
      ) return false;
      if (!e.boat?.boatListingId || !pursuitIds.has(e.boat.boatListingId)) return false;
      return new Date(e.timestamp).getTime() >= nowMs - ONE_DAY_MS; // last 24h counts as upcoming
    }).length;
  });
  const pursuitMode = $derived(pursuitCount > 0);

  const activeStage = $derived(
    currentStage != null
      ? JOURNEY_STAGE_DISPLAY.find((s) => s.code === currentStage) ?? JOURNEY_STAGE_DISPLAY[0]
      : JOURNEY_STAGE_DISPLAY[0]
  );

  const stageIcon = $derived(lookupIcon(activeStage.icon, Compass));

  const recentEvents = $derived(events.slice(0, 5));

  // Find the nearest locked milestone with meaningful progress to show as a "next up" hook.
  const nextMilestone = $derived.by(() => {
    const locked = journeyStore.milestones.filter((m) => !m.isUnlocked && m.target > 0);
    return locked
      .map((m) => ({ m, pct: m.progress / m.target }))
      .sort((a, b) => b.pct - a.pct)[0]?.m ?? null;
  });

  function categoryColor(c: number): string {
    switch (c) {
      case JourneyEventCategory.Sighting:
        return 'bg-ocean-500';
      case JourneyEventCategory.Interest:
        return 'bg-rose-500';
      case JourneyEventCategory.Hail:
        return 'bg-orange-500';
      case JourneyEventCategory.Boarding:
        return 'bg-emerald-500';
      case JourneyEventCategory.SeaTrial:
        return 'bg-teal-500';
      case JourneyEventCategory.Provisioning:
        return 'bg-violet-500';
      case JourneyEventCategory.Commendation:
      case JourneyEventCategory.Commitment:
        return 'bg-amber-500';
      default:
        return 'bg-slate-500';
    }
  }

  function iconFor(name: string): typeof Circle {
    return lookupIcon(name, Circle);
  }

  function relativeTime(iso: string): string {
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

  function openVoyage() {
    goto('/app/voyage');
  }
</script>

<div
  class="relative overflow-hidden rounded-2xl border border-border/60 dark:border-neutral-700/50
    bg-gradient-to-br from-card via-card to-ocean-50/40
    dark:from-neutral-900/80 dark:via-neutral-900/70 dark:to-ocean-950/40
    shadow-depth-2 hover:shadow-depth-3 transition-all duration-500"
  data-testid="voyage-preview-card"
>
  <!-- Accent gradient bar -->
  <div class="h-1 bg-gradient-to-r from-ocean-500 via-aqua-400 to-ocean-500"></div>

  <!-- Ambient wave decoration -->
  <svg
    class="absolute inset-x-0 bottom-0 w-full h-24 pointer-events-none opacity-[0.07] dark:opacity-[0.12]"
    viewBox="0 0 1200 200"
    preserveAspectRatio="none"
    aria-hidden="true"
  >
    <path
      d="M0,100 C150,180 300,20 450,100 C600,180 750,20 900,100 C1050,180 1200,20 1200,100 L1200,200 L0,200 Z"
      fill="currentColor"
      class="text-ocean-500"
    />
    <path
      d="M0,120 C150,200 300,40 450,120 C600,200 750,40 900,120 C1050,200 1200,40 1200,120 L1200,200 L0,200 Z"
      fill="currentColor"
      class="text-aqua-500"
      opacity="0.6"
    />
  </svg>

  <div class="relative p-5 md:p-6">
    <!-- Header -->
    <div class="flex items-start justify-between gap-3 mb-4">
      <div class="flex items-start gap-3">
        <div
          class="w-12 h-12 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-500
            text-white flex items-center justify-center shadow-ocean-lg shrink-0"
        >
          <Compass class="w-6 h-6" />
        </div>
        <div>
          <div class="flex items-center gap-2">
            <span class="text-[10px] uppercase tracking-[0.15em] text-ocean-600 dark:text-ocean-400 font-semibold">
              The Voyage
            </span>
            <span class="text-[10px] text-neutral-600 dark:text-neutral-400">·</span>
            <span class="text-[10px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400">
              Your journey
            </span>
          </div>
          <h3
            class="text-xl md:text-2xl font-bold text-neutral-900 dark:text-white"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {activeStage.name}
          </h3>
          <p class="text-xs text-neutral-600 dark:text-neutral-400 leading-tight">
            {activeStage.tagline}
          </p>
        </div>
      </div>

      <button
        type="button"
        onclick={openVoyage}
        class="group inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg
          bg-gradient-to-r from-ocean-600 to-aqua-500 hover:from-ocean-700 hover:to-aqua-600
          text-white text-xs font-semibold shadow-ocean transition-all duration-300
          hover:scale-[1.03] active:scale-[0.97]
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none shrink-0"
        data-testid="open-voyage-button"
      >
        Open full voyage
        <ArrowRight class="w-3.5 h-3.5 transition-transform duration-300 group-hover:translate-x-0.5" />
      </button>
    </div>

    {#if loading && events.length === 0}
      <div class="flex items-center justify-center py-10">
        <Loader2 class="w-6 h-6 text-ocean-500 animate-spin" />
      </div>
    {:else if events.length === 0}
      <div class="text-center py-8">
        <div
          class="w-14 h-14 mx-auto rounded-2xl bg-gradient-to-br from-ocean-100 to-aqua-100
            dark:from-ocean-950/50 dark:to-aqua-950/50 flex items-center justify-center mb-3"
        >
          <Sailboat class="w-7 h-7 text-ocean-600 dark:text-ocean-400" />
        </div>
        <p class="text-sm text-neutral-700 dark:text-neutral-300 font-medium">
          No voyage yet
        </p>
        <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
          Favorite a boat or contact a broker to plot your first waypoint.
        </p>
      </div>
    {:else}
      <!-- Pursuit-mode banner — shown above the stats grid when the user has
           at least one boat in active pursuit. Iteration 2 Pursuer persona
           nudge: the dashboard preview tells them what to do next, not just
           how far they've sailed. -->
      {#if pursuitMode}
        <div
          class="mb-3 p-3 rounded-xl bg-gradient-to-r from-rose-500/90 to-orange-500/90
            text-white shadow-[0_4px_18px_rgba(244,63,94,0.35)] flex items-center gap-3"
          in:fly={{ y: 6, duration: 280 }}
        >
          <div class="shrink-0 w-8 h-8 rounded-lg bg-white/20 flex items-center justify-center">
            <Target class="w-4 h-4" />
          </div>
          <div class="flex-1 min-w-0">
            <div class="text-[10px] uppercase tracking-wider opacity-90 font-bold">
              Active pursuit
            </div>
            <div class="text-sm font-bold">
              {pursuitCount} boat{pursuitCount === 1 ? '' : 's'} in pursuit
              {#if upcomingShowingsCount > 0}
                · {upcomingShowingsCount} showing{upcomingShowingsCount === 1 ? '' : 's'} ahead
              {/if}
            </div>
          </div>
          <ArrowRight class="w-4 h-4 opacity-80" />
        </div>
      {/if}

      <!-- Stats row -->
      <div class="grid grid-cols-4 gap-2 mb-5">
        <div
          class="rounded-xl bg-white/60 dark:bg-neutral-800/40 backdrop-blur-sm
            border border-white/60 dark:border-neutral-700/40 p-2.5"
          in:fly={{ y: 6, duration: 280, delay: 0 }}
        >
          <div class="flex items-center gap-1 mb-0.5">
            <Waves class="w-3 h-3 text-ocean-600 dark:text-ocean-400" />
            <span class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              Miles
            </span>
          </div>
          <div class="text-lg font-bold text-neutral-900 dark:text-white tabular-nums">
            {milesSailed.toLocaleString()}
          </div>
        </div>
        <div
          class="rounded-xl bg-white/60 dark:bg-neutral-800/40 backdrop-blur-sm
            border border-white/60 dark:border-neutral-700/40 p-2.5"
          in:fly={{ y: 6, duration: 280, delay: 40 }}
        >
          <div class="flex items-center gap-1 mb-0.5">
            <MapPin class="w-3 h-3 text-rose-500 dark:text-rose-400" />
            <span class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              Ports
            </span>
          </div>
          <div class="text-lg font-bold text-neutral-900 dark:text-white tabular-nums">{portsVisited}</div>
        </div>
        <div
          class="rounded-xl bg-white/60 dark:bg-neutral-800/40 backdrop-blur-sm
            border border-white/60 dark:border-neutral-700/40 p-2.5"
          in:fly={{ y: 6, duration: 280, delay: 80 }}
        >
          <div class="flex items-center gap-1 mb-0.5">
            <Anchor class="w-3 h-3 text-emerald-600 dark:text-emerald-400" />
            <span class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              Days
            </span>
          </div>
          <div class="text-lg font-bold text-neutral-900 dark:text-white tabular-nums">{daysAtSea}</div>
        </div>
        <div
          class="rounded-xl bg-white/60 dark:bg-neutral-800/40 backdrop-blur-sm
            border border-white/60 dark:border-neutral-700/40 p-2.5"
          in:fly={{ y: 6, duration: 280, delay: 120 }}
        >
          <div class="flex items-center gap-1 mb-0.5">
            <Compass class="w-3 h-3 text-amber-600 dark:text-amber-400" />
            <span class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              Log
            </span>
          </div>
          <div class="text-lg font-bold text-neutral-900 dark:text-white tabular-nums">{events.length}</div>
        </div>
      </div>

      <!-- Recent entries -->
      <div class="space-y-1.5">
        <div class="flex items-center justify-between px-1 mb-1">
          <span class="text-[10px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
            Recent log entries
          </span>
          <span class="text-[10px] text-neutral-600 dark:text-neutral-400">{events.length} total</span>
        </div>

        {#each recentEvents as event, i (event.id)}
          {@const Icon = iconFor(event.icon)}
          <button
            type="button"
            onclick={() => {
              journeyStore.selectEvent(event.id);
              goto('/app/voyage');
            }}
            class="group w-full text-left flex items-center gap-3 px-3 py-2 rounded-lg
              bg-white/40 dark:bg-neutral-800/30 border border-white/40 dark:border-neutral-700/30
              hover:bg-white/80 dark:hover:bg-neutral-800/60 hover:border-ocean-400/60 transition-colors
              focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
            in:fly={{ x: -8, duration: 260, delay: i * 40 }}
          >
            <div
              class="shrink-0 w-7 h-7 rounded-lg flex items-center justify-center text-white shadow-depth-1 {categoryColor(
                event.category
              )}"
            >
              <Icon class="w-3.5 h-3.5" />
            </div>
            <div class="flex-1 min-w-0">
              <div class="text-xs font-semibold text-neutral-800 dark:text-neutral-200 truncate">
                {event.title}
              </div>
              {#if event.subtitle}
                <div class="text-[10px] text-neutral-600 dark:text-neutral-400 truncate">
                  {event.subtitle}
                </div>
              {/if}
            </div>
            <span class="text-[10px] font-mono tabular-nums text-neutral-600 dark:text-neutral-400 shrink-0">
              {relativeTime(event.timestamp)}
            </span>
          </button>
        {/each}
      </div>

      <!-- Next milestone teaser -->
      {#if nextMilestone}
        <button
          type="button"
          onclick={openVoyage}
          class="mt-4 w-full flex items-center gap-3 px-3 py-2.5 rounded-xl
            bg-gradient-to-r from-amber-50/80 to-yellow-50/80
            dark:from-amber-950/30 dark:to-yellow-950/30
            border border-amber-200/60 dark:border-amber-900/40
            hover:border-amber-400/80 dark:hover:border-amber-700/60
            transition-all duration-300"
          data-testid="voyage-preview-next-milestone"
        >
          <Award class="w-4 h-4 text-amber-600 dark:text-amber-400 shrink-0" />
          <div class="flex-1 text-left min-w-0">
            <div class="text-[11px] font-semibold text-amber-900 dark:text-amber-200 truncate">
              Next commendation: {nextMilestone.name}
            </div>
            <div class="text-xs text-amber-700 dark:text-amber-300">
              {nextMilestone.progress} / {nextMilestone.target} · {Math.round(
                (nextMilestone.progress / Math.max(1, nextMilestone.target)) * 100
              )}%
            </div>
          </div>
          <div class="flex-1 max-w-[120px] h-1.5 rounded-full bg-amber-200/60 dark:bg-amber-900/40 overflow-hidden">
            <div
              class="h-full bg-gradient-to-r from-amber-400 to-yellow-500 transition-all duration-500"
              style:width={`${Math.min(100, (nextMilestone.progress / Math.max(1, nextMilestone.target)) * 100)}%`}
            ></div>
          </div>
        </button>
      {/if}
    {/if}
  </div>
</div>

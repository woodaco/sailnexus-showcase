<script lang="ts">
  /**
   * The Voyage — a dedicated full-page experience for exploring the user's
   * entire sailboat-finding journey. Entered from the dashboard preview card
   * (VoyagePreviewCard) or by direct navigation to /app/voyage.
   *
   * Layout:
   *   1. VoyageHero (hero header with stats, stage, rank badge)
   *   2. Animated globe + scrubber + ribbon
   *   3. Stage tracker + Commendations panel
   *   4. Deep-dive view switcher → Logbook / Port Log / Insights / Threads
   */

  import { onMount } from 'svelte';
  import { goto } from '$app/navigation';
  import { fly, fade } from 'svelte/transition';
  import { Loader2, AlertTriangle, Info } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';

  import VoyageHero from '$lib/components/dashboard/journey/VoyageHero.svelte';
  import JourneyEmptyState from '$lib/components/dashboard/journey/JourneyEmptyState.svelte';
  import JourneyActivePursuitsStrip from '$lib/components/dashboard/journey/JourneyActivePursuitsStrip.svelte';
  import JourneyStageAndNextStrip from '$lib/components/dashboard/journey/JourneyStageAndNextStrip.svelte';
  import JourneyHeroGlobe from '$lib/components/dashboard/journey/JourneyHeroGlobe.svelte';
  import JourneyNowShowingPanel from '$lib/components/dashboard/journey/JourneyNowShowingPanel.svelte';
  import JourneyEventRibbon from '$lib/components/dashboard/journey/JourneyEventRibbon.svelte';
  import JourneyEventFilterBar from '$lib/components/dashboard/journey/JourneyEventFilterBar.svelte';
  import JourneyStageTracker from '$lib/components/dashboard/journey/JourneyStageTracker.svelte';
  import JourneyCommendationsPanel from '$lib/components/dashboard/journey/JourneyCommendationsPanel.svelte';
  import JourneyViewSwitcher from '$lib/components/dashboard/journey/JourneyViewSwitcher.svelte';
  import JourneyLogbookView from '$lib/components/dashboard/journey/JourneyLogbookView.svelte';
  import JourneyPortLogView from '$lib/components/dashboard/journey/JourneyPortLogView.svelte';
  import JourneyBoatsView from '$lib/components/dashboard/journey/JourneyBoatsView.svelte';
  import JourneyRewardsView from '$lib/components/dashboard/journey/JourneyRewardsView.svelte';
  import JourneyEventDetailModal from '$lib/components/dashboard/journey/JourneyEventDetailModal.svelte';
  import JourneyStageCeremony from '$lib/components/dashboard/journey/JourneyStageCeremony.svelte';
  import JourneyShareModal from '$lib/components/dashboard/journey/JourneyShareModal.svelte';

  let shareModalOpen = $state(false);
  let bannerDismissed = $state(false);

  onMount(() => {
    if (journeyStore.events.length === 0 && !journeyStore.loading) {
      void journeyStore.load();
    } else {
      void journeyStore.revalidateIfStale();
    }
    journeyStore.subscribeToLiveEvents();
    void atlasStore.load({ includeProgress: true });

    function onVisibility() {
      if (document.visibilityState === 'visible') {
        void journeyStore.revalidateIfStale();
      }
    }
    document.addEventListener('visibilitychange', onVisibility);
    return () => document.removeEventListener('visibilitychange', onVisibility);
  });

  const events = $derived(journeyStore.events);
  const loading = $derived(journeyStore.loading);
  const loadingMore = $derived(journeyStore.loadingMore);
  const nextCursor = $derived(journeyStore.nextCursor);
  const dateRangePreset = $derived(journeyStore.dateRangePreset);
  const error = $derived(journeyStore.error);
  const activeView = $derived(journeyStore.activeView);

  function goBack() {
    goto('/app/dashboard');
  }

  function shareVoyage() {
    shareModalOpen = true;
  }
</script>

<svelte:head>
  <title>The Voyage — SailNexus</title>
  <meta name="description" content="Replay your entire sailboat-finding journey — every view, favorite, broker contact, showing, and survey plotted on a world map." />
</svelte:head>

<div class="voyage-page min-h-screen" data-testid="voyage-page">
  <VoyageHero onBack={goBack} onShare={shareVoyage} />

  <!-- ═══════════════════════════════════════════════════════════════
       BODY — globe, scrubber, stages, commendations, deep dive
       ═══════════════════════════════════════════════════════════════
       W13-4: container-wide handles horizontal padding across breakpoints;
       py-4 on the smallest viewports keeps the stage strip from kissing
       the hero header on phones in portrait. -->
  <div class="container-wide px-3 sm:px-4 py-4 sm:py-6 md:py-8">
    {#if loading && events.length === 0}
      <div class="flex flex-col items-center justify-center py-24" in:fade={{ duration: 200 }}>
        <div class="relative">
          <div class="absolute inset-0 rounded-full bg-ocean-500/20 blur-2xl animate-pulse"></div>
          <Loader2 class="relative w-12 h-12 text-ocean-600 dark:text-ocean-400 animate-spin" />
        </div>
        <p class="mt-6 text-neutral-600 dark:text-neutral-400 font-medium">Loading your voyage</p>
        <p class="mt-1 text-sm text-neutral-600 dark:text-neutral-400">
          Gathering every log entry from your voyage
        </p>
      </div>
    {:else if error && events.length === 0}
      <div
        class="rounded-2xl border border-red-200 dark:border-red-900/50
          bg-red-50/80 dark:bg-red-950/30 p-6 flex items-start gap-4 max-w-xl mx-auto"
        in:fly={{ y: 10, duration: 300 }}
      >
        <AlertTriangle class="w-6 h-6 text-red-600 dark:text-red-400 shrink-0 mt-0.5" />
        <div>
          <h3 class="font-semibold text-red-900 dark:text-red-200">Couldn't load your voyage</h3>
          <p class="text-sm text-red-700 dark:text-red-300 mt-1">{error}</p>
          <button type="button"
            onclick={() => journeyStore.load()}
            class="mt-3 px-4 py-2 rounded-lg bg-red-600 hover:bg-red-700 text-white text-sm font-medium transition-colors"
          >
            Try again
          </button>
        </div>
      </div>
    {:else if events.length === 0}
      <JourneyEmptyState />
    {:else}
      {#if error && !bannerDismissed}
        <div
          class="mb-3 flex items-center gap-3 rounded-lg border border-red-200 dark:border-red-900/50
            bg-red-50/80 dark:bg-red-950/30 px-4 py-2.5"
          in:fly={{ y: 8, duration: 200 }}
        >
          <AlertTriangle class="w-4 h-4 text-red-600 dark:text-red-400 shrink-0 mt-0.5" />
          <p class="text-sm text-red-700 dark:text-red-300 flex-1 min-w-0">
            {error}
          </p>
          <button type="button"
            class="shrink-0 px-2.5 py-1 rounded text-xs font-medium bg-red-600 hover:bg-red-700 text-white transition-colors"
            onclick={() => journeyStore.load()}
          >
            Retry
          </button>
          <button type="button"
            class="shrink-0 text-red-500 hover:text-red-700 dark:text-red-400 dark:hover:text-red-300 transition-colors"
            onclick={() => (bannerDismissed = true)}
            aria-label="Dismiss"
          >
            ✕
          </button>
        </div>
      {/if}

      <!-- Act 1: "Where am I?" -->
      <div class="mb-4" data-testid="voyage-stage-strip" in:fly={{ y: 12, duration: 400 }}>
        <JourneyStageAndNextStrip />
      </div>

      <JourneyActivePursuitsStrip />

      <!-- Act 2: The voyage -->
      <div class="mb-3" in:fly={{ y: 20, duration: 400 }}>
        <JourneyHeroGlobe />
      </div>
      <div class="mb-3" in:fly={{ y: 10, duration: 400, delay: 40 }}>
        <JourneyNowShowingPanel />
      </div>
      <div class="mb-3" in:fly={{ y: 8, duration: 350, delay: 60 }}>
        <JourneyEventFilterBar />
      </div>

      <div class="mb-6" in:fly={{ y: 10, duration: 400, delay: 80 }}>
        <JourneyEventRibbon />
      </div>

      <!-- Stage tracker + commendations -->
      <div
        class="grid grid-cols-1 lg:grid-cols-[2fr_1fr] gap-4 mb-8"
        in:fly={{ y: 15, duration: 400, delay: 120 }}
      >
        <JourneyStageTracker />
        <JourneyCommendationsPanel />
      </div>

      <!-- Act 3: Deep dive -->
      <div id="voyage-deep-dive" class="scroll-mt-24">
        <div class="mb-4 flex items-center justify-between gap-3 flex-wrap">
          <div>
            <h2
              class="text-2xl md:text-3xl font-bold text-neutral-900 dark:text-white"
              style="font-family: 'Cal Sans', Inter, sans-serif;"
            >
              Deep dive
            </h2>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5 flex items-center gap-1.5">
              <Info class="w-3.5 h-3.5" />
              Boats you're tracking, ports you've called at, the full story, and your rewards.
            </p>
          </div>
          <div class="flex items-center gap-2 flex-wrap">
            <div class="flex items-center gap-1 rounded-lg border border-border/60 dark:border-neutral-700/60 p-0.5 bg-neutral-100/60 dark:bg-neutral-800/60">
              {#each ([['7d', 'Last 7d'], ['30d', 'Last 30d'], ['all', 'All time']] as const) as [preset, label]}
                <button type="button"
                  class="px-3 py-1 text-xs font-medium rounded-md transition-colors
                    {dateRangePreset === preset
                      ? 'bg-white dark:bg-neutral-700 text-neutral-900 dark:text-white shadow-sm'
                      : 'text-neutral-700 dark:text-neutral-300 hover:text-neutral-900 dark:hover:text-neutral-100'}"
                  onclick={() => journeyStore.setDateRangePreset(preset)}
                >{label}</button>
              {/each}
            </div>
            <JourneyViewSwitcher />
          </div>
        </div>

        <div in:fade={{ duration: 200 }}>
          {#if activeView === 'boats'}
            <JourneyBoatsView />
          {:else if activeView === 'ports'}
            <JourneyPortLogView />
          {:else if activeView === 'story'}
            <JourneyLogbookView />
          {:else if activeView === 'rewards'}
            <JourneyRewardsView />
          {/if}
        </div>

        {#if nextCursor}
          <div class="mt-6 flex justify-center">
            <button type="button"
              class="px-6 py-2.5 rounded-lg border border-border/60 dark:border-neutral-700/60
                bg-white dark:bg-neutral-800 text-sm font-medium text-neutral-700 dark:text-neutral-200
                hover:bg-neutral-50 dark:hover:bg-neutral-700/80 transition-colors
                disabled:opacity-50 disabled:cursor-not-allowed flex items-center gap-2"
              disabled={loadingMore}
              onclick={() => journeyStore.loadMore()}
            >
              {#if loadingMore}
                <Loader2 class="w-4 h-4 animate-spin" />
                Loading…
              {:else}
                Load more
              {/if}
            </button>
          </div>
        {/if}
      </div>
    {/if}
  </div>

  <JourneyEventDetailModal />
  <JourneyStageCeremony />
  <JourneyShareModal open={shareModalOpen} onClose={() => (shareModalOpen = false)} />
</div>

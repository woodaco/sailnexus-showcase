<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { semanticStore } from '$lib/stores/semanticStore.svelte';
  import { marketMapStore } from '$lib/stores/marketMapStore.svelte';
  import { apiService } from '$lib/services/apiService';
  import { toastStore } from '$lib/stores/toastStore.svelte';
  import { WindowEvents } from '$lib/constants/signalr';
  import { FeatureGate } from '$lib/components/subscription';
  import {
    MarketMapScatter,
    YourMatchRail,
    SegmentChipsBar,
    SegmentDetailPanel,
    BoatLookupPanel,
    BoatLookupSearchBox,
    MarketMapEmptyState,
    MarketMapAdvancedDrawer,
  } from '$lib/components/market-map';
  import SegmentCard from '$lib/components/discovery/SegmentCard.svelte';
  import type { SegmentDto } from '$lib/services/discovery/clusterDiscoveryService';
  import { Settings } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
  import type { ReclusterRequest, MarketSegmentSummary } from '$lib/types/marketMap';

  /** Project the existing marketMapStore segment shape onto the public
   * SegmentDto so the shared SegmentCard can render the top-N rail without
   * a second API call. */
  function toSegmentDto(s: MarketSegmentSummary): SegmentDto {
    return {
      key: s.id,
      label: s.label,
      size: s.boatCount,
      coherenceScore: s.coherenceScore,
      centroidPriceP50: s.centroidPriceP50,
      marketCategory: s.marketCategory,
      isOutlier: false,
    };
  }

  // URL state drives the three views (overview / segment / boat lookup).
  let urlParams = $derived($page.url.searchParams);
  let segmentParam = $derived(urlParams.get('segment'));
  let boatParam = $derived(urlParams.get('boat'));
  let advancedOpen = $state(false);
  let favoritesCount = $state(0);
  let favoriteBoatIds = $state<Set<number>>(new Set());

  let abortController = new AbortController();

  const isAdmin = $derived(authStore.isAdmin());

  function formatRelative(date: Date | null): string {
    if (!date) return 'never';
    const diffMs = Date.now() - date.getTime();
    const mins = Math.floor(diffMs / 60_000);
    if (mins < 1) return 'just now';
    if (mins < 60) return `${mins} min ago`;
    const hours = Math.floor(mins / 60);
    if (hours < 24) return `${hours} h ago`;
    return `${Math.floor(hours / 24)} d ago`;
  }

  async function refreshOverview() {
    abortController.abort();
    abortController = new AbortController();
    const signal = abortController.signal;

    await Promise.all([
      marketMapStore.loadSegments({ pageSize: 50 }, signal),
      marketMapStore.loadFavoriteSegments(signal),
      marketMapStore.loadFavoriteOutliers(3, signal),
      semanticStore.loadReadiness(),
      loadFavoritesSnapshot(signal),
    ]);
  }

  async function loadFavoritesSnapshot(signal: AbortSignal) {
    try {
      const response = await apiService.getFavorites(1, 200);
      if (signal.aborted) return;
      if (response.success && response.data) {
        const items = response.data.items ?? [];
        favoritesCount = response.data.totalCount ?? items.length;
        favoriteBoatIds = new Set(items.map((f) => f.boatId));
      }
    } catch {
      // Non-fatal: rail will show the "favorite some boats" CTA.
    }
  }

  async function loadSegmentIfNeeded(id: string | null) {
    if (!id) {
      marketMapStore.clearSegmentDetail();
      return;
    }
    if (marketMapStore.selectedSegmentId === id && marketMapStore.selectedSegment) return;
    abortController.abort();
    abortController = new AbortController();
    await marketMapStore.loadSegmentDetail(id, abortController.signal);
  }

  async function loadBoatLookupIfNeeded(idStr: string | null) {
    if (!idStr) return;
    const id = Number(idStr);
    if (!Number.isFinite(id) || id <= 0) return;
    abortController.abort();
    abortController = new AbortController();
    const signal = abortController.signal;
    await Promise.all([
      marketMapStore.loadBoatSegment(id, signal),
      marketMapStore.loadNeighbors(id, 10, signal),
    ]);
  }

  async function handleRecluster(request: ReclusterRequest) {
    const response = await marketMapStore.triggerRecluster(request);
    if (response) {
      toastStore.success(
        response.alreadyRunning ? 'Recluster already in flight' : 'Recluster queued',
        response.alreadyRunning
          ? 'Watching for results.'
          : `Analysis ${response.analysisId}. Watching for results.`,
      );
      advancedOpen = false;
    }
  }

  function showInOverview() {
    goto('/app/market-map');
  }

  function showSegment(segmentId: string) {
    goto(`/app/market-map?segment=${encodeURIComponent(segmentId)}`);
  }

  function showBoat(boatId: number) {
    goto(`/app/market-map?boat=${boatId}`);
  }

  $effect(() => {
    void segmentParam;
    loadSegmentIfNeeded(segmentParam);
  });

  $effect(() => {
    void boatParam;
    loadBoatLookupIfNeeded(boatParam);
  });

  // SignalR bridge: signalrService dispatches semantic events on window. We
  // subscribe in onMount and update store live-progress so the status line and
  // toast react to backend cluster runs without polling.
  function onProgressEvent(event: Event) {
    const detail = (event as CustomEvent<{ stage?: string; percent?: number; message?: string }>).detail;
    marketMapStore.onProgressUpdate({
      phase: detail?.stage ?? 'running',
      progress: detail?.percent,
      message: detail?.message,
    });
  }

  function onCompletedEvent() {
    marketMapStore.onAnalysisCompleted();
    refreshOverview();
    toastStore.success('Market map updated', 'New segments are available.');
  }

  function onErrorEvent(event: Event) {
    const detail = (event as CustomEvent<{ message?: string }>).detail;
    marketMapStore.onAnalysisError(detail?.message ?? 'Clustering failed');
  }

  onMount(() => {
    refreshOverview();
    if (typeof window !== 'undefined') {
      window.addEventListener(WindowEvents.analysisProgressUpdate, onProgressEvent);
      window.addEventListener(WindowEvents.semanticAnalysisProgress, onProgressEvent);
      window.addEventListener(WindowEvents.analysisCompleted, onCompletedEvent);
      window.addEventListener(WindowEvents.analysisError, onErrorEvent);
    }
  });

  onDestroy(() => {
    abortController.abort();
    if (typeof window !== 'undefined') {
      window.removeEventListener(WindowEvents.analysisProgressUpdate, onProgressEvent);
      window.removeEventListener(WindowEvents.semanticAnalysisProgress, onProgressEvent);
      window.removeEventListener(WindowEvents.analysisCompleted, onCompletedEvent);
      window.removeEventListener(WindowEvents.analysisError, onErrorEvent);
    }
  });

  let view = $derived(
    boatParam ? 'lookup' : segmentParam ? 'segment' : 'overview',
  );

  let favoriteSegmentIds = $derived(
    new Set(marketMapStore.favoriteSegments.map((s) => s.segmentId)),
  );

  let isLoadingOverview = $derived(
    marketMapStore.loading.segments && marketMapStore.segments.length === 0,
  );

  let liveProgress = $derived(marketMapStore.liveProgress);
  let statusLine = $derived(() => {
    if (liveProgress.phase === 'running' || liveProgress.phase === 'starting') {
      return liveProgress.message || 'Refreshing market segments…';
    }
    return `Updated ${formatRelative(marketMapStore.lastFetch)}`;
  });
</script>

<FeatureGate feature="ai">
  <!-- W13-4: shrink horizontal padding on phones (`p-3`) so the scatter
       plot and segment cards don't overflow at 375px. Header text scales
       down on the smallest viewports too. -->
  <div class="container mx-auto max-w-7xl space-y-6 p-3 sm:p-4 lg:p-8">
    <header class="flex flex-wrap items-start justify-between gap-4">
      <div class="min-w-0">
        <h1 class="text-2xl sm:text-3xl font-bold tracking-tight">Market Map</h1>
        <p class="mt-1 max-w-2xl text-sm text-muted-foreground">
          See the segments of the sailboat market — and where the boats you love fit.
        </p>
      </div>
      <div class="flex items-center gap-2">
        {#if isAdmin}
          <Button
            variant="outline"
            size="sm"
            data-testid="clustering-controls-button"
            onclick={() => (advancedOpen = true)}
          >
            <Settings class="mr-1 h-4 w-4" />
            Clustering controls
          </Button>
        {/if}
      </div>
    </header>

    {#if view === 'overview'}
      {#if isLoadingOverview}
        <MarketMapEmptyState variant="computing" />
      {:else if marketMapStore.error}
        <MarketMapEmptyState variant="error" message={marketMapStore.error} onRetry={refreshOverview} />
      {:else if marketMapStore.segments.length === 0}
        <MarketMapEmptyState
          variant="insufficient"
          boatCount={semanticStore.readiness?.boatListingsCount}
        />
      {:else}
        <!-- Featured segments rail — top-N by size, rendered with the
             shared discovery SegmentCard so /app/market-map looks the
             same as any future surface that surfaces clusters. Clicking
             a card calls the same showSegment handler the chips bar
             uses (URL-driven view switch). -->
        {#if marketMapStore.segments.length > 0}
          <section
            class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4"
            aria-label="Featured market segments"
          >
            {#each marketMapStore.segments.slice(0, 8) as seg (seg.id)}
              <SegmentCard segment={toSegmentDto(seg)} href={`?segment=${encodeURIComponent(seg.id)}`} />
            {/each}
          </section>
        {/if}

        <div class="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_320px]">
          <div class="space-y-4">
            <BoatLookupSearchBox onLookup={showBoat} />
            <MarketMapScatter
              segments={marketMapStore.segments}
              favoriteBoatIds={favoriteBoatIds}
              favoriteSegmentIds={favoriteSegmentIds}
              onSelectBoat={showBoat}
              onSelectSegment={showSegment}
            />
            <SegmentChipsBar
              segments={marketMapStore.segments}
              selectedId={null}
              onSelect={showSegment}
            />
            <p data-testid="market-map-status-line" class="text-xs text-muted-foreground" aria-live="polite">
              {statusLine()}
            </p>
          </div>
          <YourMatchRail
            favoriteSegments={marketMapStore.favoriteSegments}
            favoriteOutliers={marketMapStore.favoriteOutliers}
            favoritesCount={favoritesCount}
            loading={marketMapStore.loading.favorites || marketMapStore.loading.favoriteOutliers}
            onSelectSegment={showSegment}
          />
        </div>
      {/if}
    {:else if view === 'segment'}
      <SegmentDetailPanel
        detail={marketMapStore.selectedSegment}
        loading={marketMapStore.loading.segmentDetail}
        onBack={showInOverview}
      />
    {:else}
      {@const boatId = Number(boatParam)}
      <BoatLookupPanel
        {boatId}
        boatSegment={marketMapStore.boatSegment}
        neighbors={marketMapStore.neighbors}
        loading={marketMapStore.loading.boatSegment || marketMapStore.loading.neighbors}
        onBack={showInOverview}
        onSegmentClick={showSegment}
      />
    {/if}
  </div>

  <MarketMapAdvancedDrawer
    open={advancedOpen}
    submitting={marketMapStore.loading.recluster}
    onClose={() => (advancedOpen = false)}
    onSubmit={handleRecluster}
  />
</FeatureGate>

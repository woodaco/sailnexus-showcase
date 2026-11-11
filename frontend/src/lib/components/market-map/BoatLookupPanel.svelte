<script lang="ts">
  import { ArrowLeft } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
  import NearestNeighborsList from './NearestNeighborsList.svelte';
  import type { BoatSegment, NearestNeighbor } from '$lib/types/marketMap';

  interface Props {
    boatId: number;
    boatSegment: BoatSegment | null;
    neighbors: readonly NearestNeighbor[];
    loading: boolean;
    onBack: () => void;
    onSegmentClick?: (segmentId: string) => void;
  }

  let { boatId, boatSegment, neighbors, loading, onBack, onSegmentClick }: Props = $props();

  const fmtPrice = (p: number | null) =>
    p == null ? '—' : p >= 1_000_000 ? `$${(p / 1_000_000).toFixed(2)}M` : `$${Math.round(p).toLocaleString()}`;
</script>

<div class="space-y-4">
  <div class="flex items-center gap-3">
    <Button variant="ghost" size="sm" onclick={onBack}>
      <ArrowLeft class="mr-1 h-4 w-4" />
      Back to Market Map
    </Button>
    <div>
      <h2 class="text-lg font-semibold">Where does this boat fit?</h2>
      <p class="text-xs text-muted-foreground">Listing #{boatId}</p>
    </div>
  </div>

  {#if loading}
    <div class="h-24 animate-pulse rounded-2xl bg-muted/40"></div>
    <div class="h-64 animate-pulse rounded-2xl bg-muted/40"></div>
  {:else}
    {#if boatSegment}
      <section class="rounded-2xl border border-border bg-card p-4">
        <p class="text-xs uppercase tracking-wide text-muted-foreground">Segment</p>
        <div class="mt-1 flex items-center gap-3">
          <button
            type="button"
            class="text-base font-semibold text-primary hover:underline"
            onclick={() => onSegmentClick?.(boatSegment.segmentId)}
          >
            {boatSegment.segmentLabel}
          </button>
          <span class="text-sm text-muted-foreground">
            {boatSegment.segmentSize} boats
            {#if boatSegment.marketCategory}· {boatSegment.marketCategory}{/if}
          </span>
        </div>
        <p class="mt-3 grid grid-cols-2 gap-3 text-sm md:grid-cols-3">
          <span class="text-muted-foreground">
            Similarity to centroid:
            <strong class="text-foreground">{Math.round(boatSegment.similarityScore * 100)}%</strong>
          </span>
          {#if boatSegment.priceResidual != null}
            <span class="text-muted-foreground">
              Price residual:
              <strong class={`text-foreground ${boatSegment.priceResidual > 0 ? 'text-emerald-600 dark:text-emerald-400' : ''}`}>
                {fmtPrice(boatSegment.priceResidual)}
                {boatSegment.priceResidual > 0 ? '(below centroid)' : '(above centroid)'}
              </strong>
            </span>
          {/if}
        </p>
      </section>
    {:else}
      <p class="rounded-2xl border border-border bg-card p-4 text-sm text-muted-foreground">
        This boat hasn't been clustered yet. Once it's included in the next market map refresh, it'll show up here.
      </p>
    {/if}

    <section class="rounded-2xl border border-border bg-card p-4">
      <h3 class="mb-3 text-sm font-semibold uppercase tracking-wide text-muted-foreground">Nearest neighbors</h3>
      <NearestNeighborsList {neighbors} />
    </section>
  {/if}
</div>

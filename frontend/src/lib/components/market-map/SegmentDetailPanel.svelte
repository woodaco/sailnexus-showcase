<script lang="ts">
  import { ArrowLeft } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
  import SegmentDistributionCharts from './SegmentDistributionCharts.svelte';
  import SegmentMap from './SegmentMap.svelte';
  import SegmentBoatList from './SegmentBoatList.svelte';
  import type { SegmentDetail } from '$lib/types/marketMap';

  interface Props {
    detail: SegmentDetail | null;
    loading: boolean;
    onBack: () => void;
  }

  let { detail, loading, onBack }: Props = $props();
</script>

<div class="space-y-4">
  <div class="flex items-center gap-3">
    <Button variant="ghost" size="sm" onclick={onBack}>
      <ArrowLeft class="mr-1 h-4 w-4" />
      Back to Market Map
    </Button>
    {#if detail}
      <div>
        <h2 class="text-lg font-semibold">{detail.summary.label}</h2>
        <p class="text-xs text-muted-foreground">
          {detail.totalBoats} boats
          {#if detail.summary.marketCategory}
            · {detail.summary.marketCategory}
          {/if}
          {#if detail.summary.algorithmUsed}
            · {detail.summary.algorithmUsed}
          {/if}
        </p>
      </div>
    {/if}
  </div>

  {#if loading}
    <div class="grid grid-cols-1 gap-4 md:grid-cols-3">
      {#each Array(3) as _, i (i)}
        <div class="h-40 animate-pulse rounded-2xl bg-muted/40"></div>
      {/each}
    </div>
    <div class="h-72 animate-pulse rounded-2xl bg-muted/40"></div>
  {:else if !detail}
    <div class="rounded-2xl border border-border bg-card p-6 text-center text-sm text-muted-foreground">
      Segment not found in the current map.
    </div>
  {:else}
    {#if detail.summary.description}
      <p class="text-sm text-muted-foreground">{detail.summary.description}</p>
    {/if}

    <SegmentDistributionCharts distributions={detail.distributions} />

    <SegmentMap boats={[...detail.representatives, ...detail.outliers]} />

    <div class="grid grid-cols-1 gap-4 lg:grid-cols-2">
      <SegmentBoatList title="Representative" boats={detail.representatives} />
      <SegmentBoatList
        title="Best deals (outliers)"
        boats={detail.outliers}
        emptyText="No underpriced boats in this segment right now."
        showResidual
      />
    </div>
  {/if}
</div>

<script lang="ts">
  import { Package } from '@lucide/svelte';
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import { formatPriceCompact } from '$lib/utils/boat';
  import type { MarketSegmentData, DemandAnalysisData } from './types';

  interface Props {
    marketSegments: MarketSegmentData[];
    demandAnalysis: DemandAnalysisData | null;
    onLoadSegments: () => void;
  }

  const { marketSegments, demandAnalysis, onLoadSegments }: Props = $props();

  const formatPrice = (price: number) => formatPriceCompact(price);

  function demandLevelFromScore(score: number | undefined): string {
    if (score == null) return '—';
    if (score >= 7) return 'HIGH';
    if (score >= 4) return 'MODERATE';
    return 'LOW';
  }
</script>

<div class="space-y-6">
  {#if marketSegments.length > 0}
    <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
      {#each marketSegments as segment}
        <Card class="hover:-translate-y-0.5 hover:shadow-md transition-all duration-200">
          <div class="p-4">
            <h4 class="font-semibold text-neutral-900 dark:text-white mb-2">{segment.segmentName}</h4>
            <div class="space-y-1 text-sm">
              <div class="flex justify-between">
                <span class="text-neutral-600 dark:text-neutral-400">Listings:</span>
                <span class="font-medium">{segment.count?.toLocaleString()}</span>
              </div>
              <div class="flex justify-between">
                <span class="text-neutral-600 dark:text-neutral-400">Avg Price:</span>
                <span class="font-medium">{formatPrice(segment.averagePrice || 0)}</span>
              </div>
              <div class="flex justify-between">
                <span class="text-neutral-600 dark:text-neutral-400">Market Share:</span>
                <span class="font-medium">{segment.marketShare != null ? segment.marketShare.toFixed(1) + '%' : '--'}</span>
              </div>
            </div>
          </div>
        </Card>
      {/each}
    </div>
  {:else}
    <div class="text-center py-12">
      <Package class="w-12 h-12 text-neutral-400 mx-auto mb-4" />
      <p class="text-neutral-600 dark:text-neutral-400 mb-4">Market segments not loaded</p>
      <Button onclick={onLoadSegments}>
        Load Market Segments
      </Button>
    </div>
  {/if}

  <!-- Demand Analysis -->
  {#if demandAnalysis}
    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Demand Analysis</h3>
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mb-2">Demand Level</p>
            <p class="text-xl font-bold text-neutral-900 dark:text-white">
              {demandLevelFromScore(demandAnalysis.demandScore)}
            </p>
          </div>
          <div>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mb-2">Trend</p>
            <p class="text-xl font-bold text-neutral-900 dark:text-white">
              {demandAnalysis.marketTrend?.toUpperCase() ?? '—'}
            </p>
          </div>
        </div>
      </div>
    </Card>
  {/if}
</div>

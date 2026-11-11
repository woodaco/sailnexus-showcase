<script lang="ts">
  import { TrendingUp, Sun } from '@lucide/svelte';
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import { formatPriceCompact } from '$lib/utils/boat';
  import type { PricePredictionsData, SeasonalPatternsData } from './types';

  interface Props {
    pricePredictions: PricePredictionsData | null;
    seasonalPatterns: SeasonalPatternsData | null;
    onLoadPredictions: () => void;
    onLoadSeasonalPatterns: () => void;
  }

  const { pricePredictions, seasonalPatterns, onLoadPredictions, onLoadSeasonalPatterns }: Props = $props();

  const formatPrice = (price: number) => formatPriceCompact(price);
  const formatPercent = (value: number): string => `${(value * 100).toFixed(1)}%`;
</script>

<div class="space-y-6">
  <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
    <!-- Price Predictions -->
    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Price Forecast</h3>
        {#if pricePredictions}
          {#if pricePredictions.status === 'InsufficientData'}
            <div class="bg-neutral-50 dark:bg-neutral-800/40 border border-dashed border-neutral-300 dark:border-neutral-700 rounded-lg p-4">
              <div class="text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-2">No prediction available</div>
              <p class="text-xs text-neutral-600 dark:text-neutral-400">
                {pricePredictions.statusReason ?? 'Insufficient comparable data for this segment.'}
              </p>
            </div>
          {:else}
            <div class="space-y-4">
              <div class="bg-gradient-to-r from-green-50 to-green-100 dark:from-green-900/20 dark:to-green-800/20 rounded-lg p-4">
                <div class="text-sm font-medium text-green-800 dark:text-green-300 mb-2">
                  {pricePredictions.timeHorizon ?? '6-Month'} Forecast
                </div>
                <div class="text-2xl font-bold text-green-900 dark:text-green-100">
                  {pricePredictions.predictedPrice != null ? formatPrice(pricePredictions.predictedPrice) : '--'}
                </div>
                {#if pricePredictions.minPrice != null && pricePredictions.maxPrice != null}
                  <p class="text-xs text-green-700 dark:text-green-300 mt-1">
                    Range: {formatPrice(pricePredictions.minPrice)} – {formatPrice(pricePredictions.maxPrice)}
                  </p>
                {/if}
                <p class="text-xs text-green-700 dark:text-green-300 mt-1">
                  Confidence: {pricePredictions.confidenceScore != null ? formatPercent(pricePredictions.confidenceScore) : '--'}
                </p>
              </div>
              {#if pricePredictions.factors && pricePredictions.factors.length > 0}
                <div>
                  <div class="text-xs font-medium text-neutral-700 dark:text-neutral-300 uppercase tracking-wide mb-2">
                    Why we predict this
                  </div>
                  <ul class="list-disc list-inside text-sm text-neutral-600 dark:text-neutral-400 space-y-1">
                    {#each pricePredictions.factors as factor}
                      <li>{factor}</li>
                    {/each}
                  </ul>
                </div>
              {/if}
            </div>
          {/if}
        {:else}
          <div class="text-center py-8">
            <TrendingUp class="w-8 h-8 text-neutral-400 mx-auto mb-2" />
            <p class="text-sm text-neutral-500">Click to load predictions</p>
            <Button onclick={onLoadPredictions} size="sm" class="mt-3">
              Load Forecasts
            </Button>
          </div>
        {/if}
      </div>
    </Card>

    <!-- Seasonal Patterns -->
    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Seasonal Patterns</h3>
        <Button onclick={onLoadSeasonalPatterns} size="sm" class="w-full">
          <Sun class="w-4 h-4 mr-2" />
          Analyze Seasonality
        </Button>
        {#if seasonalPatterns}
          <div class="mt-4 space-y-2">
            {#if seasonalPatterns.peakDemandPeriod}
              <p class="text-sm text-neutral-600 dark:text-neutral-400">
                Peak Demand: {seasonalPatterns.peakDemandPeriod}
              </p>
              {#if seasonalPatterns.bestSellingMonths && seasonalPatterns.bestSellingMonths.length > 0}
                <p class="text-sm text-neutral-600 dark:text-neutral-400">
                  Best-selling months: {seasonalPatterns.bestSellingMonths.join(', ')}
                </p>
              {/if}
            {:else}
              <p class="text-sm text-neutral-500">
                Not enough monthly history to detect a seasonal pattern yet.
              </p>
            {/if}
          </div>
        {/if}
      </div>
    </Card>
  </div>
</div>

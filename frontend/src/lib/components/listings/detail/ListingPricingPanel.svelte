<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { TrendingUp } from '@lucide/svelte';
  import ScoreBasisTooltip from '$lib/components/boats/ScoreBasisTooltip.svelte';
  import { formatDealScore, dealScoreColorClass } from '$lib/utils/scoring/dealScore';
  import { formatPrice, type BoatListing } from '$lib/types/boat';

  interface Props {
    boat: BoatListing;
    showFullAnalysis: boolean;
    onToggleAnalysis: () => void;
  }

  const { boat, showFullAnalysis, onToggleAnalysis }: Props = $props();
</script>

<Card class="hover:shadow-lg transition-shadow duration-300">
  <div class="p-6">
    <div class="text-center mb-6">
      <div class="text-3xl font-bold text-neutral-900 dark:text-white mb-1" data-testid="boat-price">
        {boat.price != null ? formatPrice(boat.price, boat.currency) : 'Price on request'}
      </div>
      {#if boat.dealAnalysis?.hasRecentPriceReduction || boat.hasPriceReduction}
        <div class="inline-flex items-center px-2 py-1 bg-sunset-100 dark:bg-sunset-900/50 text-sunset-700 dark:text-sunset-300 rounded-full text-xs font-medium mt-1">
          <TrendingUp class="w-3 h-3 mr-1 rotate-180" />
          Price Reduced
        </div>
      {/if}
    </div>

    {#if boat.dealAnalysis?.dealScore != null || boat.dealScore != null || (boat.dealAnalysis?.dealScoreBasis ?? boat.dealScoreBasis)?.status === 'InsufficientData'}
      {@const dealBasis = boat.dealAnalysis?.dealScoreBasis ?? boat.dealScoreBasis}
      {@const dealInsufficient = dealBasis?.status === 'InsufficientData'}
      {@const rawScore = boat.dealAnalysis?.dealScore ?? boat.dealScore ?? null}
      <div class="mb-6" data-testid="deal-score">
        <div class="flex items-center justify-between mb-2">
          <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400 inline-flex items-center">
            Deal Score
            <ScoreBasisTooltip basis={dealBasis} label="Deal" />
          </span>
          {#if rawScore != null && !dealInsufficient}
            {@const score = rawScore}
            <span class="text-lg font-bold {dealScoreColorClass(score)}">{formatDealScore(score)}</span>
          {:else}
            <span class="text-lg font-bold text-neutral-500 dark:text-neutral-400">—</span>
          {/if}
        </div>
        {#if rawScore != null && !dealInsufficient}
          {@const score = rawScore}
          <div class="relative h-3 bg-neutral-200 dark:bg-neutral-700 rounded-full overflow-hidden">
            <div
              class="absolute top-0 left-0 h-full rounded-full transition-all duration-500 {score >= 80 ? 'bg-seafoam-500' : score >= 60 ? 'bg-ocean-500' : score >= 40 ? 'bg-amber-500' : 'bg-red-500'}"
              style="width: {Math.max(0, Math.min(100, score))}%"
            ></div>
          </div>
          <div class="flex justify-between mt-1 text-xs text-neutral-500 dark:text-neutral-500">
            <span>Poor</span>
            <span>Fair</span>
            <span>Good</span>
            <span>Excellent</span>
          </div>
        {/if}
      </div>
    {/if}

    <div class="space-y-3 mb-6">
      {#if boat.dealAnalysis?.pricePerFoot || (boat.lengthOverall && boat.price)}
        {@const ppf = boat.dealAnalysis?.pricePerFoot ?? (boat.price && boat.lengthOverall ? boat.price / boat.lengthOverall : 0)}
        <div class="flex justify-between items-center py-2 border-b border-neutral-100 dark:border-neutral-800">
          <span class="text-sm text-neutral-600 dark:text-neutral-400">Price per Foot</span>
          <span class="font-semibold text-neutral-900 dark:text-white">{formatPrice(Math.round(ppf), boat.currency)}/ft</span>
        </div>
      {/if}

      {#if boat.dealAnalysis?.priceVsMarket}
        {@const pvm = boat.dealAnalysis.priceVsMarket}
        <div class="flex justify-between items-center py-2 border-b border-neutral-100 dark:border-neutral-800">
          <span class="text-sm text-neutral-600 dark:text-neutral-400">vs Market Avg</span>
          <span class="font-semibold {pvm <= 0 ? 'text-seafoam-600 dark:text-seafoam-400' : 'text-red-600 dark:text-red-400'}">
            {pvm > 0 ? '+' : ''}{pvm.toFixed(1)}%
          </span>
        </div>
      {/if}

      {#if boat.dealAnalysis?.priceChangePercent && boat.dealAnalysis.priceChangePercent !== 0}
        {@const pcp = boat.dealAnalysis.priceChangePercent}
        <div class="flex justify-between items-center py-2 border-b border-neutral-100 dark:border-neutral-800">
          <span class="text-sm text-neutral-600 dark:text-neutral-400">Price Change</span>
          <span class="font-semibold {pcp <= 0 ? 'text-seafoam-600 dark:text-seafoam-400' : 'text-red-600 dark:text-red-400'}">
            {pcp > 0 ? '+' : ''}{pcp.toFixed(1)}%
          </span>
        </div>
      {/if}
    </div>

    {#if boat.dealAnalysis?.analysis}
      <div class="border-t border-border dark:border-neutral-700 pt-4">
        <button type="button"
          onclick={onToggleAnalysis}
          class="w-full flex items-center justify-between text-left hover:bg-neutral-50 dark:hover:bg-neutral-800/50 -mx-2 px-2 py-2 rounded-lg transition-colors"
        >
          <span class="text-sm font-medium text-neutral-900 dark:text-white">AI Deal Analysis</span>
          <svg
            class="w-5 h-5 text-neutral-400 transition-transform duration-200 {showFullAnalysis ? 'rotate-180' : ''}"
            fill="none"
            stroke="currentColor"
            viewBox="0 0 24 24"
          >
            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 9l-7 7-7-7" />
          </svg>
        </button>

        {#if showFullAnalysis}
          <div class="mt-3 p-4 bg-neutral-50 dark:bg-neutral-800/50 rounded-lg">
            <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed whitespace-pre-wrap">
              {boat.dealAnalysis.analysis}
            </p>
            {#if boat.dealAnalysis.generatedAt}
              <p class="mt-3 text-xs text-neutral-500 dark:text-neutral-500">
                Analysis generated: {new Date(boat.dealAnalysis.generatedAt).toLocaleDateString()}
              </p>
            {/if}
          </div>
        {/if}
      </div>
    {/if}
  </div>
</Card>

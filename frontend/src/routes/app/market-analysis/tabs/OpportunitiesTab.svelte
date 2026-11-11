<script lang="ts">
  import { Award, Lightbulb, Map } from '@lucide/svelte';
  import Card from '$lib/components/ui/Card.svelte';
  import Button from '$lib/components/ui/Button.svelte';
  import { formatPriceCompact } from '$lib/utils/boat';
  import type { CompetitiveAnalysisData, MarketOpportunitiesData, MarketInsightsData } from './types';

  interface Props {
    competitiveAnalysis: CompetitiveAnalysisData | null;
    marketOpportunities: MarketOpportunitiesData | null;
    marketInsights: MarketInsightsData | null;
    onLoadOpportunities: () => void;
  }

  const { competitiveAnalysis, marketOpportunities, marketInsights, onLoadOpportunities }: Props = $props();

  const topRegions = $derived(
    [...(marketInsights?.regionData ?? [])].sort((a, b) => b.count - a.count).slice(0, 5)
  );

  const formatPrice = (price: number) => formatPriceCompact(price);
  // marketShare arrives as an already-scaled percentage (0–100) on the wire —
  // render it directly, no ×100. (riskScore is a 0–10 score, not a percent.)
  const formatPercent = (value: number): string => `${value.toFixed(1)}%`;
</script>

<div class="space-y-6">
  {#if competitiveAnalysis}
    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Competitive Landscape</h3>
        <div class="space-y-4">
          {#if competitiveAnalysis.competitors && competitiveAnalysis.competitors.length > 0}
            {#each competitiveAnalysis.competitors.slice(0, 5) as competitor}
              <div class="flex items-center justify-between p-3 bg-neutral-50 dark:bg-neutral-900 rounded-lg hover:bg-neutral-100 dark:hover:bg-neutral-800/50 transition-colors duration-200">
                <div class="flex items-center space-x-3">
                  <Award class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
                  <div>
                    <p class="font-medium text-neutral-900 dark:text-white">{competitor.competitorName ?? 'Unknown'}</p>
                    <p class="text-sm text-neutral-600 dark:text-neutral-400">
                      {competitor.metrics?.totalListings ?? 0} listings • {formatPrice(competitor.metrics?.averagePrice ?? 0)}
                      {#if competitor.competitivePosition}
                        • {competitor.competitivePosition}
                      {/if}
                    </p>
                  </div>
                </div>
                <div class="text-right">
                  <p class="font-semibold text-neutral-900 dark:text-white">
                    {competitor.marketShare != null ? formatPercent(competitor.marketShare) : '--'}
                  </p>
                  <p class="text-xs text-neutral-500">market share</p>
                </div>
              </div>
            {/each}
          {:else}
            <p class="text-sm text-neutral-600 dark:text-neutral-400 text-center py-4">
              No competitor data available for the current filters.
            </p>
          {/if}
        </div>
      </div>
    </Card>
  {/if}

  <!-- Market Opportunities -->
  <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Investment Opportunities</h3>
        <Button onclick={onLoadOpportunities} class="w-full">
          <Lightbulb class="w-4 h-4 mr-2" />
          Analyze Opportunities
        </Button>
        {#if marketOpportunities}
          <div class="mt-4 space-y-3">
            <div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-3">
              <div class="flex items-center justify-between">
                <p class="font-medium text-neutral-900 dark:text-white text-sm">
                  {marketOpportunities.opportunityType || 'Opportunity'}
                </p>
                {#if marketOpportunities.timeframe}
                  <span class="text-xs text-neutral-500">{marketOpportunities.timeframe}</span>
                {/if}
              </div>
              {#if marketOpportunities.description}
                <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
                  {marketOpportunities.description}
                </p>
              {/if}
              <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
                Potential Value: {formatPrice(marketOpportunities.potentialValue ?? 0)}
                {#if marketOpportunities.riskScore != null}
                  • Risk: {marketOpportunities.riskScore.toFixed(1)}/10
                {/if}
              </p>
            </div>

            {#if marketOpportunities.recommendations && marketOpportunities.recommendations.length > 0}
              <ul class="list-disc list-inside space-y-1">
                {#each marketOpportunities.recommendations.slice(0, 3) as recommendation}
                  <li class="text-xs text-neutral-600 dark:text-neutral-400">{recommendation}</li>
                {/each}
              </ul>
            {/if}
          </div>
        {/if}
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Geographic Opportunities</h3>
        {#if topRegions.length > 0}
          <div class="space-y-2">
            {#each topRegions as region}
              <div class="flex items-center justify-between p-3 bg-neutral-50 dark:bg-neutral-900 rounded-lg">
                <div class="flex items-center space-x-2">
                  <Map class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
                  <span class="text-sm font-medium text-neutral-900 dark:text-white">{region.region}</span>
                </div>
                <div class="text-right">
                  <p class="text-sm font-semibold text-neutral-900 dark:text-white">{region.count.toLocaleString()} listings</p>
                  <p class="text-xs text-neutral-500">{formatPrice(region.avgPrice)} avg</p>
                </div>
              </div>
            {/each}
          </div>
        {:else}
          <div class="flex items-center justify-center py-8">
            <Map class="w-16 h-16 text-neutral-300 dark:text-neutral-600" />
          </div>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 text-center">
            No regional listing data available yet.
          </p>
        {/if}
      </div>
    </Card>
  </div>
</div>

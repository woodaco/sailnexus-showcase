<script lang="ts">
  import { Target, DollarSign, Shield, TrendingUp, Calculator, BarChart3, Sparkles } from '@lucide/svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import * as Progress from '$lib/components/ui/progress';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { formatPrice } from '$lib/types/boat';
  import type { BoatRecommendationDto } from '$lib/types/recommendations';

  interface Props {
    recommendation: BoatRecommendationDto;
  }

  let { recommendation }: Props = $props();
</script>

<!-- Score Breakdown -->
<div class="grid grid-cols-2 gap-3">
  <Tooltip.Root>
    <Tooltip.Trigger>
      <div class="p-3 rounded-xl bg-gradient-to-br from-blue-50 to-blue-100 dark:from-blue-950/50 dark:to-blue-900/30 border border-blue-200 dark:border-blue-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
        <div class="flex items-center justify-between mb-2">
          <Target class="w-4 h-4 text-blue-600 dark:text-blue-400" />
          <span class="text-sm font-bold text-blue-700 dark:text-blue-300">
            {recommendation.matchScore.toFixed(0)}
          </span>
        </div>
        <div class="text-xs font-medium text-blue-600 dark:text-blue-400">Match</div>
        <Progress.Root value={recommendation.matchScore} class="h-1 mt-1" />
      </div>
    </Tooltip.Trigger>
    <Tooltip.Content>
      <p>How well this boat matches your preferences</p>
    </Tooltip.Content>
  </Tooltip.Root>

  <Tooltip.Root>
    <Tooltip.Trigger>
      <div class="p-3 rounded-xl bg-gradient-to-br from-green-50 to-green-100 dark:from-green-950/50 dark:to-green-900/30 border border-green-200 dark:border-green-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
        <div class="flex items-center justify-between mb-2">
          <DollarSign class="w-4 h-4 text-green-600 dark:text-green-400" />
          <span class="text-sm font-bold text-green-700 dark:text-green-300">
            {recommendation.valueScore.toFixed(0)}
          </span>
        </div>
        <div class="text-xs font-medium text-green-600 dark:text-green-400">Value</div>
        <Progress.Root value={recommendation.valueScore} class="h-1 mt-1" />
      </div>
    </Tooltip.Trigger>
    <Tooltip.Content>
      <p>Price competitiveness and market value</p>
    </Tooltip.Content>
  </Tooltip.Root>

  <Tooltip.Root>
    <Tooltip.Trigger>
      <div class="p-3 rounded-xl bg-gradient-to-br from-orange-50 to-orange-100 dark:from-orange-950/50 dark:to-orange-900/30 border border-orange-200 dark:border-orange-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
        <div class="flex items-center justify-between mb-2">
          <Shield class="w-4 h-4 text-orange-600 dark:text-orange-400" />
          <span class="text-sm font-bold text-orange-700 dark:text-orange-300">
            {recommendation.conditionScore.toFixed(0)}
          </span>
        </div>
        <div class="text-xs font-medium text-orange-600 dark:text-orange-400">Condition</div>
        <Progress.Root value={recommendation.conditionScore} class="h-1 mt-1" />
      </div>
    </Tooltip.Trigger>
    <Tooltip.Content>
      <p>Overall condition and maintenance quality</p>
    </Tooltip.Content>
  </Tooltip.Root>

  <Tooltip.Root>
    <Tooltip.Trigger>
      <div class="p-3 rounded-xl bg-gradient-to-br from-purple-50 to-purple-100 dark:from-purple-950/50 dark:to-purple-900/30 border border-purple-200 dark:border-purple-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
        <div class="flex items-center justify-between mb-2">
          <TrendingUp class="w-4 h-4 text-purple-600 dark:text-purple-400" />
          <span class="text-sm font-bold text-purple-700 dark:text-purple-300">
            {recommendation.dealScore.toFixed(0)}
          </span>
        </div>
        <div class="text-xs font-medium text-purple-600 dark:text-purple-400">Deal</div>
        <Progress.Root value={recommendation.dealScore} class="h-1 mt-1" />
      </div>
    </Tooltip.Trigger>
    <Tooltip.Content>
      <p>Overall deal quality and opportunity score</p>
    </Tooltip.Content>
  </Tooltip.Root>
</div>

<!-- Financial Summary -->
<div class="p-3 bg-muted/50 rounded-lg space-y-2">
  <h4 class="text-sm font-medium flex items-center gap-2">
    <Calculator class="w-4 h-4 text-muted-foreground" />
    Financial Overview
  </h4>
  <div class="grid grid-cols-3 gap-2 text-xs">
    <div class="text-center">
      <div class="font-medium">{formatPrice(recommendation.monthlyPayment)}</div>
      <div class="text-muted-foreground">Monthly</div>
    </div>
    <div class="text-center">
      <div class="font-medium">{formatPrice(recommendation.insuranceEstimate)}</div>
      <div class="text-muted-foreground">Insurance</div>
    </div>
    <div class="text-center">
      <div class="font-medium">{formatPrice(recommendation.maintenanceEstimate)}</div>
      <div class="text-muted-foreground">Maintenance</div>
    </div>
  </div>
</div>

<!-- Market Position -->
<div class="flex items-center justify-between p-3 bg-muted/30 rounded-lg">
  <div class="flex items-center gap-2">
    <BarChart3 class="w-4 h-4 text-muted-foreground" />
    <span class="text-sm">Market Position</span>
  </div>
  <Badge variant="outline" class="text-xs capitalize">
    {recommendation.marketPosition}
  </Badge>
</div>

{#if recommendation.isSeasonalOpportunity}
  <div class="flex items-center gap-2 p-3 bg-gradient-to-r from-yellow-50 to-orange-50 dark:from-yellow-950/30 dark:to-orange-950/30 rounded-lg border border-yellow-200 dark:border-yellow-800">
    <Sparkles class="w-4 h-4 text-yellow-600 dark:text-yellow-400" />
    <span class="text-sm text-yellow-700 dark:text-yellow-300 font-medium">
      Seasonal Opportunity
    </span>
  </div>
{/if}

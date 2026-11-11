<script lang="ts">
  import { fly, fade } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import type { DealAnalysisResult } from '$lib/types/boat';
  import {
    X, Trophy, AlertTriangle,
    CheckCircle, BarChart3, Shield,
    Info, Target, Star, Gauge
  } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';

  interface Props {
    analysis: DealAnalysisResult;
    boatTitle: string;
    boatPrice: number;
    onClose: () => void;
  }

  let { analysis, boatTitle, boatPrice, onClose }: Props = $props();

  // Score factor breakdown derived from the analysis
  let scoreFactors = $derived(computeScoreFactors(analysis));

  interface ScoreFactor {
    label: string;
    value: number;
    maxValue: number;
    color: string;
    description: string;
  }

  function computeScoreFactors(a: DealAnalysisResult): ScoreFactor[] {
    const factors: ScoreFactor[] = [];

    // Price vs Market factor (0-30 points)
    const priceVsMarketScore = a.priceVsMarket < 0
      ? Math.min(30, Math.abs(a.priceVsMarket) * 2)
      : Math.max(0, 15 - a.priceVsMarket * 1.5);
    factors.push({
      label: 'Price vs Market',
      value: Math.round(priceVsMarketScore),
      maxValue: 30,
      color: priceVsMarketScore >= 20 ? 'bg-green-500' : priceVsMarketScore >= 10 ? 'bg-yellow-500' : 'bg-red-500',
      description: a.priceVsMarket < 0
        ? `${Math.abs(a.priceVsMarket).toFixed(1)}% below market average`
        : `${a.priceVsMarket.toFixed(1)}% above market average`
    });

    // Days on Market factor (0-20 points) - longer = more negotiation room
    const domScore = a.daysOnMarket > 90 ? 20
      : a.daysOnMarket > 60 ? 15
      : a.daysOnMarket > 30 ? 10
      : 5;
    factors.push({
      label: 'Days on Market',
      value: domScore,
      maxValue: 20,
      color: domScore >= 15 ? 'bg-green-500' : domScore >= 10 ? 'bg-yellow-500' : 'bg-blue-500',
      description: `${a.daysOnMarket} days listed - ${a.daysOnMarket > 60 ? 'strong negotiation leverage' : a.daysOnMarket > 30 ? 'moderate negotiation room' : 'recently listed'}`
    });

    // Price Change factor (0-20 points)
    const priceChangeScore = a.hasRecentPriceReduction
      ? Math.min(20, Math.abs(a.priceChangePercent || 0) * 2 + 10)
      : a.priceChangePercent && a.priceChangePercent < 0
        ? Math.min(15, Math.abs(a.priceChangePercent) * 1.5)
        : 0;
    factors.push({
      label: 'Price Reductions',
      value: Math.round(priceChangeScore),
      maxValue: 20,
      color: priceChangeScore >= 15 ? 'bg-green-500' : priceChangeScore >= 8 ? 'bg-yellow-500' : 'bg-neutral-400',
      description: a.hasRecentPriceReduction
        ? `Recent price drop of ${Math.abs(a.priceChangePercent || 0).toFixed(1)}%`
        : 'No recent price reductions'
    });

    // Value per Foot factor (0-15 points)
    const marketPpf = a.marketComparison?.averagePrice && a.marketComparison.sampleSize > 0
      ? a.marketComparison.averagePrice
      : 0;
    const ppfScore = marketPpf > 0 && boatPrice < marketPpf ? 15 : marketPpf > 0 ? 5 : 8;
    factors.push({
      label: 'Value per Foot',
      value: ppfScore,
      maxValue: 15,
      color: ppfScore >= 12 ? 'bg-green-500' : ppfScore >= 7 ? 'bg-yellow-500' : 'bg-neutral-400',
      description: a.pricePerFoot > 0 ? `$${Math.round(a.pricePerFoot).toLocaleString()}/ft` : 'Price per foot data unavailable'
    });

    // Market Position factor (0-15 points)
    const percentile = a.marketComparison?.percentile || 50;
    const positionScore = percentile <= 20 ? 15
      : percentile <= 40 ? 12
      : percentile <= 60 ? 8
      : 4;
    factors.push({
      label: 'Market Position',
      value: positionScore,
      maxValue: 15,
      color: positionScore >= 12 ? 'bg-green-500' : positionScore >= 8 ? 'bg-yellow-500' : 'bg-orange-500',
      description: `${Math.round(percentile)}th percentile in price range`
    });

    return factors;
  }

  function getScoreColor(score: number): string {
    if (score >= 90) return 'text-green-600 dark:text-green-400';
    if (score >= 80) return 'text-blue-600 dark:text-blue-400';
    if (score >= 70) return 'text-purple-600 dark:text-purple-400';
    if (score >= 60) return 'text-yellow-600 dark:text-yellow-400';
    return 'text-neutral-600 dark:text-neutral-400';
  }

  function getScoreBg(score: number): string {
    if (score >= 90) return 'from-green-500 to-emerald-500';
    if (score >= 80) return 'from-blue-500 to-cyan-500';
    if (score >= 70) return 'from-purple-500 to-indigo-500';
    if (score >= 60) return 'from-yellow-500 to-orange-500';
    return 'from-neutral-500 to-slate-500';
  }

  function formatPrice(price: number): string {
    if (price >= 1000000) return `$${(price / 1000000).toFixed(1)}M`;
    if (price >= 1000) return `$${(price / 1000).toFixed(0)}K`;
    return `$${price.toLocaleString()}`;
  }
</script>

<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<!-- Overlay backdrop -->
<div
  class="fixed inset-0 z-50 flex items-center justify-center bg-black/50 backdrop-blur-sm"
  transition:fade={{ duration: 200 }}
  onclick={onClose}
  onkeydown={(e) => { if (e.key === 'Escape') onClose(); }}
  role="dialog"
  aria-modal="true"
  aria-label="Deal explanation for {boatTitle}"
  tabindex="-1"
>
  <!-- Panel -->
  <div
    class="bg-card dark:bg-neutral-900 rounded-2xl shadow-2xl border border-border dark:border-neutral-700 w-full max-w-2xl max-h-[90vh] overflow-y-auto m-4"
    transition:fly={{ y: 40, duration: 300, easing: cubicOut }}
    onclick={(e) => e.stopPropagation()}
    onkeydown={() => {}}
    role="document"
    tabindex="-1"
  >
    <!-- Header -->
    <div class="sticky top-0 z-10 bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-700 px-6 py-4 flex items-center justify-between rounded-t-2xl">
      <div class="flex items-center gap-3">
        <div class={cn(
          "w-12 h-12 rounded-xl flex items-center justify-center text-white bg-gradient-to-br shadow-lg",
          getScoreBg(analysis.dealScore)
        )}>
          <Trophy class="w-6 h-6" />
        </div>
        <div>
          <h2 class="text-lg font-bold text-neutral-900 dark:text-white">{boatTitle}</h2>
          <p class="text-sm text-muted-foreground">Deal Analysis Breakdown</p>
        </div>
      </div>
      <Button.Root variant="ghost" size="icon" onclick={onClose} class="hover:scale-110 transition-transform">
        <X class="w-5 h-5" />
      </Button.Root>
    </div>

    <div class="p-6 space-y-6">
      <!-- Overall Score -->
      <div class="text-center">
        <div class={cn("text-5xl font-bold", getScoreColor(analysis.dealScore))}>
          {analysis.dealScore}
        </div>
        <div class="text-sm text-muted-foreground mt-1">Overall Deal Score</div>
        <div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-3 mt-3">
          <div
            class={cn("h-3 rounded-full transition-all duration-700 bg-gradient-to-r", getScoreBg(analysis.dealScore))}
            style="width: {Math.min(analysis.dealScore, 100)}%"
          ></div>
        </div>
      </div>

      <!-- Score Factor Breakdown -->
      <Card.Root class="border-neutral-200 dark:border-neutral-700">
        <Card.Header class="pb-3">
          <Card.Title class="flex items-center gap-2 text-base">
            <BarChart3 class="w-5 h-5 text-indigo-600 dark:text-indigo-400" />
            Score Breakdown
          </Card.Title>
        </Card.Header>
        <Card.Content class="space-y-4">
          {#each scoreFactors as factor}
            <div>
              <div class="flex items-center justify-between mb-1">
                <span class="text-sm font-medium text-neutral-700 dark:text-neutral-300">{factor.label}</span>
                <span class="text-sm font-bold text-neutral-900 dark:text-white">{factor.value}/{factor.maxValue}</span>
              </div>
              <div class="w-full bg-neutral-200 dark:bg-neutral-700 rounded-full h-2.5">
                <div
                  class={cn("h-2.5 rounded-full transition-all duration-500", factor.color)}
                  style="width: {(factor.value / factor.maxValue) * 100}%"
                ></div>
              </div>
              <p class="text-xs text-muted-foreground mt-1">{factor.description}</p>
            </div>
          {/each}
        </Card.Content>
      </Card.Root>

      <!-- Market Comparison -->
      {#if analysis.marketComparison && analysis.marketComparison.sampleSize > 0}
        <Card.Root class="border-neutral-200 dark:border-neutral-700">
          <Card.Header class="pb-3">
            <Card.Title class="flex items-center gap-2 text-base">
              <Target class="w-5 h-5 text-blue-600 dark:text-blue-400" />
              Market Comparison
            </Card.Title>
            <p class="text-xs text-muted-foreground">Based on {analysis.marketComparison.sampleSize} similar boats</p>
          </Card.Header>
          <Card.Content>
            <div class="grid grid-cols-2 gap-4">
              <div class="p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg text-center">
                <div class="text-xs text-muted-foreground mb-1">This Boat</div>
                <div class="text-lg font-bold text-neutral-900 dark:text-white">{formatPrice(boatPrice)}</div>
              </div>
              <div class="p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg text-center">
                <div class="text-xs text-muted-foreground mb-1">Market Average</div>
                <div class="text-lg font-bold text-neutral-900 dark:text-white">{formatPrice(analysis.marketComparison.averagePrice)}</div>
              </div>
              <div class="p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg text-center">
                <div class="text-xs text-muted-foreground mb-1">Market Low</div>
                <div class="text-sm font-semibold text-green-600 dark:text-green-400">{formatPrice(analysis.marketComparison.minPrice)}</div>
              </div>
              <div class="p-3 bg-neutral-50 dark:bg-neutral-800 rounded-lg text-center">
                <div class="text-xs text-muted-foreground mb-1">Market High</div>
                <div class="text-sm font-semibold text-red-600 dark:text-red-400">{formatPrice(analysis.marketComparison.maxPrice)}</div>
              </div>
            </div>

            <!-- Price position bar -->
            {#if analysis.marketComparison.minPrice < analysis.marketComparison.maxPrice}
              {@const range = analysis.marketComparison.maxPrice - analysis.marketComparison.minPrice}
              {@const position = Math.max(0, Math.min(100, ((boatPrice - analysis.marketComparison.minPrice) / range) * 100))}
              <div class="mt-4">
                <div class="text-xs text-muted-foreground mb-2">Price Position in Market</div>
                <div class="relative w-full h-6 bg-gradient-to-r from-green-200 via-yellow-200 to-red-200 dark:from-green-900/40 dark:via-yellow-900/40 dark:to-red-900/40 rounded-full">
                  <div
                    class="absolute top-0 w-4 h-6 bg-indigo-600 dark:bg-indigo-400 rounded-full border-2 border-white dark:border-neutral-900 shadow-lg transition-all duration-700"
                    style="left: calc({position}% - 8px)"
                  ></div>
                </div>
                <div class="flex justify-between text-xs text-muted-foreground mt-1">
                  <span>Best Price</span>
                  <span>Most Expensive</span>
                </div>
              </div>
            {/if}
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Why It's a Deal -->
      {#if analysis.strengths && analysis.strengths.length > 0}
        <Card.Root class="border-green-200 dark:border-green-800 bg-green-50/50 dark:bg-green-950/20">
          <Card.Header class="pb-3">
            <Card.Title class="flex items-center gap-2 text-base text-green-700 dark:text-green-300">
              <CheckCircle class="w-5 h-5" />
              Why It's a Deal
            </Card.Title>
          </Card.Header>
          <Card.Content>
            <ul class="space-y-2">
              {#each analysis.strengths as strength}
                <li class="flex items-start gap-2 text-sm text-green-700 dark:text-green-300">
                  <Star class="w-4 h-4 mt-0.5 flex-shrink-0" />
                  <span>{strength}</span>
                </li>
              {/each}
            </ul>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Risk Assessment -->
      {#if analysis.concerns && analysis.concerns.length > 0}
        <Card.Root class="border-amber-200 dark:border-amber-800 bg-amber-50/50 dark:bg-amber-950/20">
          <Card.Header class="pb-3">
            <Card.Title class="flex items-center gap-2 text-base text-amber-700 dark:text-amber-300">
              <AlertTriangle class="w-5 h-5" />
              Risk Assessment
            </Card.Title>
          </Card.Header>
          <Card.Content>
            <ul class="space-y-2">
              {#each analysis.concerns as concern}
                <li class="flex items-start gap-2 text-sm text-amber-700 dark:text-amber-300">
                  <Shield class="w-4 h-4 mt-0.5 flex-shrink-0" />
                  <span>{concern}</span>
                </li>
              {/each}
            </ul>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- AI Recommendation -->
      {#if analysis.recommendation}
        <Card.Root class="border-indigo-200 dark:border-indigo-800 bg-indigo-50/50 dark:bg-indigo-950/20">
          <Card.Header class="pb-3">
            <Card.Title class="flex items-center gap-2 text-base text-indigo-700 dark:text-indigo-300">
              <Info class="w-5 h-5" />
              AI Recommendation
            </Card.Title>
          </Card.Header>
          <Card.Content>
            <p class="text-sm text-indigo-700 dark:text-indigo-300 leading-relaxed">{analysis.recommendation}</p>
          </Card.Content>
        </Card.Root>
      {/if}

      <!-- Analysis Metadata -->
      <div class="flex items-center justify-between text-xs text-muted-foreground pt-2 border-t border-border dark:border-neutral-700">
        <span>Analysis generated: {new Date(analysis.generatedAt).toLocaleDateString()}</span>
        <Badge variant="outline" class="text-xs">
          <Gauge class="w-3 h-3 mr-1" />
          {analysis.daysOnMarket} days on market
        </Badge>
      </div>
    </div>
  </div>
</div>

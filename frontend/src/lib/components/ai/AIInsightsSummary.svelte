<script lang="ts">
    import { Brain, TrendingUp, Shield, Wrench, AlertTriangle, ChevronRight, Sparkles } from '@lucide/svelte';
    import Card from '$lib/components/ui/Card.svelte';
    import Badge from '$lib/components/ui/badge/badge.svelte';
    import type { createAIAnalysisStore } from './AIAnalysisStore.svelte';
    import { formatDealScore, dealScoreColorClass } from '$lib/utils/scoring/dealScore';

    interface Props {
        store: ReturnType<typeof createAIAnalysisStore>;
        dealAnalysis?: {
            dealScore: number;
            pricePerFoot: number;
            priceVsMarket: number;
            hasRecentPriceReduction: boolean;
            daysOnMarket?: number;
            analysis?: string;
            recommendation?: string;
            strengths?: string[];
            concerns?: string[];
        } | null;
        isPremium?: boolean;
        onViewFull?: () => void;
    }

    let {
        store,
        dealAnalysis = null,
        isPremium = false,
        onViewFull
    }: Props = $props();

    // Derived data

    const dealScoreDisplay = $derived(
        dealAnalysis ? formatDealScore(dealAnalysis.dealScore) : null
    );

    const conditionScore = $derived(
        store.summary?.conditionScore ?? store.condition?.conditionScore ?? null
    );

    const authenticityScore = $derived(
        store.summary?.authenticityScore ?? store.authenticity?.authenticityScore ?? null
    );

    const authenticityRisk = $derived(
        store.authenticity?.riskLevel ?? store.summary?.riskLevel ?? null
    );

    const overallScore = $derived(store.overallScore);

    const keyInsights = $derived(
        store.summary?.keyInsights?.slice(0, 3) ?? []
    );

    const redFlagCount = $derived(
        store.summary?.redFlags?.length ?? 0
    );

    // Helpers

    function getScoreColor(score: number, max: number = 100): string {
        const normalized = max === 10 ? score * 10 : score;
        if (normalized >= 80) return 'text-seafoam-600 dark:text-seafoam-400';
        if (normalized >= 60) return 'text-ocean-600 dark:text-ocean-400';
        if (normalized >= 40) return 'text-amber-600 dark:text-amber-400';
        return 'text-red-600 dark:text-red-400';
    }
</script>

{#if dealAnalysis}
    <Card class="hover:shadow-md transition-shadow duration-300">
        <!-- Header -->
        <div class="flex items-center justify-between mb-4">
            <div class="flex items-center gap-2">
                <Brain class="size-5 text-ocean-600 dark:text-ocean-400" />
                <h2 class="text-xl font-semibold text-neutral-900 dark:text-white">AI Insights</h2>
            </div>
            {#if onViewFull}
                <button
                    type="button"
                    onclick={onViewFull}
                    class="flex items-center gap-1 text-sm text-ocean-600 dark:text-ocean-400 hover:underline cursor-pointer"
                >
                    View Full Analysis
                    <ChevronRight class="size-4" />
                </button>
            {/if}
        </div>

        <!-- Metrics Grid -->
        <div class="grid grid-cols-2 md:grid-cols-4 gap-3">
            <!-- Deal Score -->
            <div class="p-3 rounded-lg border bg-neutral-50 dark:bg-neutral-800/50">
                <div class="flex items-center gap-1 mb-1">
                    <TrendingUp class="size-3 text-muted-foreground" />
                    <span class="text-xs text-muted-foreground">Deal Score</span>
                </div>
                <span class="text-lg font-bold {dealScoreColorClass(dealAnalysis.dealScore)}">
                    {dealScoreDisplay}
                </span>
            </div>

            <!-- Condition -->
            <div class="p-3 rounded-lg border bg-neutral-50 dark:bg-neutral-800/50">
                <div class="flex items-center gap-1 mb-1">
                    <Wrench class="size-3 text-muted-foreground" />
                    <span class="text-xs text-muted-foreground">Condition</span>
                </div>
                {#if conditionScore != null}
                    <span class="text-lg font-bold {getScoreColor(conditionScore)}">
                        {conditionScore}/100
                    </span>
                {:else}
                    <span class="text-xs text-muted-foreground italic">&mdash;</span>
                {/if}
            </div>

            <!-- Authenticity -->
            <div class="p-3 rounded-lg border bg-neutral-50 dark:bg-neutral-800/50">
                <div class="flex items-center gap-1 mb-1">
                    <Shield class="size-3 text-muted-foreground" />
                    <span class="text-xs text-muted-foreground">Authenticity</span>
                </div>
                {#if authenticityScore != null}
                    <span class="text-lg font-bold {getScoreColor(authenticityScore)}">
                        {authenticityScore}/100
                    </span>
                    {#if authenticityRisk}
                        <p class="text-xs text-muted-foreground mt-0.5">{authenticityRisk}</p>
                    {/if}
                {:else}
                    <span class="text-xs text-muted-foreground italic">&mdash;</span>
                {/if}
            </div>

            <!-- Overall -->
            <div class="p-3 rounded-lg border bg-neutral-50 dark:bg-neutral-800/50">
                <div class="flex items-center gap-1 mb-1">
                    <Sparkles class="size-3 text-muted-foreground" />
                    <span class="text-xs text-muted-foreground">Overall</span>
                </div>
                {#if overallScore != null}
                    <span class="text-lg font-bold {getScoreColor(overallScore)}">
                        {overallScore}/100
                    </span>
                {:else}
                    <span class="text-xs text-muted-foreground italic">&mdash;</span>
                {/if}
            </div>
        </div>

        <!-- Key Insights -->
        {#if keyInsights.length > 0}
            {#if isPremium}
                <ul class="mt-4 space-y-1.5">
                    {#each keyInsights as insight}
                        <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
                            <span class="mt-1.5 size-1.5 shrink-0 rounded-full bg-ocean-600"></span>
                            {insight}
                        </li>
                    {/each}
                </ul>
            {:else}
                <div class="relative mt-4">
                    <ul class="space-y-1.5 blur-sm select-none" aria-hidden="true">
                        {#each keyInsights as insight}
                            <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
                                <span class="mt-1.5 size-1.5 shrink-0 rounded-full bg-ocean-600"></span>
                                {insight}
                            </li>
                        {/each}
                    </ul>
                    <p class="absolute inset-0 flex items-center justify-center text-xs text-muted-foreground font-medium">
                        Upgrade for insights
                    </p>
                </div>
            {/if}
        {/if}

        <!-- Red Flags -->
        {#if redFlagCount > 0}
            <div class="mt-3">
                <Badge variant="destructive" class="gap-1">
                    <AlertTriangle class="size-3" />
                    {redFlagCount} red flag{redFlagCount === 1 ? '' : 's'} detected
                </Badge>
            </div>
        {/if}

        <!-- Loading indicator while any component is queued or in-flight -->
        {#if store.isAnyLoading}
            <div class="mt-3 flex items-center gap-2 text-xs text-muted-foreground">
                <span class="flex gap-1">
                    <span class="size-1.5 rounded-full bg-ocean-500 animate-pulse"></span>
                    <span class="size-1.5 rounded-full bg-ocean-500 animate-pulse [animation-delay:150ms]"></span>
                    <span class="size-1.5 rounded-full bg-ocean-500 animate-pulse [animation-delay:300ms]"></span>
                </span>
                Loading analysis&hellip;
            </div>
        {/if}
    </Card>
{/if}

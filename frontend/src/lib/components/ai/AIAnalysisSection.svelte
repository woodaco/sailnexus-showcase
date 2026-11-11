<script lang="ts">
    import type { AIAnalysisStore, ComponentKey } from './AIAnalysisStore.svelte';
    import ConditionAnalysisCard from './ConditionAnalysisCard.svelte';
    import MarketPredictionCard from './MarketPredictionCard.svelte';
    import NegotiationTipsCard from './NegotiationTipsCard.svelte';
    import AuthenticityScoreCard from './AuthenticityScoreCard.svelte';
    import AnalysisLoadingCard from './AnalysisLoadingCard.svelte';
    import AnalysisUpgradeOverlay from './AnalysisUpgradeOverlay.svelte';
    import Card from '$lib/components/ui/Card.svelte';
    import { Button } from '$lib/components/ui/button';
    import { Brain, RefreshCw, AlertCircle, Wrench, TrendingUp, Handshake, ShieldCheck } from '@lucide/svelte';

    interface Props {
        store: AIAnalysisStore;
        boatId: number;
        boatPrice?: number;
        isPremium?: boolean;
    }

    let { store, isPremium = false }: Props = $props();

    let activeTab = $state<ComponentKey>('condition');

    const tabs: { key: ComponentKey; label: string; icon: typeof Brain }[] = [
        { key: 'condition', label: 'Condition', icon: Wrench },
        { key: 'market', label: 'Market', icon: TrendingUp },
        { key: 'negotiation', label: 'Negotiation', icon: Handshake },
        { key: 'authenticity', label: 'Authenticity', icon: ShieldCheck }
    ];

    const loadingMessages: Record<ComponentKey, { message: string; time: string }> = {
        condition: { message: 'Analyzing boat condition...', time: '10-20 seconds' },
        market: { message: 'Evaluating market position...', time: '10-15 seconds' },
        negotiation: { message: 'Building negotiation strategy...', time: '10-20 seconds' },
        authenticity: { message: 'Verifying listing authenticity...', time: '10-15 seconds' }
    };

    function getScoreColor(score: number): string {
        if (score >= 70) return 'text-seafoam-600 dark:text-seafoam-400';
        if (score >= 50) return 'text-amber-600 dark:text-amber-400';
        return 'text-red-600 dark:text-red-400';
    }
</script>

{#snippet idleState(IconCmp: typeof Brain, label: string)}
    <div class="flex flex-col items-center justify-center py-12 text-muted-foreground">
        <IconCmp class="h-10 w-10 mb-3 opacity-30" />
        <p class="text-sm">{label} analysis is queued — results stream in shortly.</p>
    </div>
{/snippet}

{#snippet failureState(IconCmp: typeof Brain, label: string, error: string | null, onretry: () => void)}
    <div class="flex flex-col items-center justify-center py-12 text-muted-foreground">
        <IconCmp class="h-10 w-10 mb-3 opacity-30" />
        <p class="text-sm mb-1">{label} analysis failed.</p>
        {#if error}
            <p class="text-xs text-red-500 mb-3 max-w-md text-center">{error}</p>
        {/if}
        <Button variant="outline" size="sm" onclick={onretry}>
            <RefreshCw class="h-4 w-4 mr-1" />
            Retry
        </Button>
    </div>
{/snippet}

<Card class="hover:shadow-md transition-shadow duration-300">
    <div class="flex items-center justify-between mb-6">
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white flex items-center gap-2">
            <Brain class="h-5 w-5 text-ocean-600 dark:text-ocean-400" />
            AI Analysis
        </h2>
        {#if store.hasStarted}
            <Button
                variant="outline"
                size="sm"
                onclick={() => store.regenerate()}
                disabled={store.isAnyLoading}
                title="Re-run all four AI analyses"
            >
                <RefreshCw class="h-4 w-4 {store.isAnyLoading ? 'animate-spin' : ''}" />
                Regenerate
            </Button>
        {/if}
    </div>

    {#if !store.hasStarted}
        <div class="flex flex-col items-center justify-center py-12 px-6 text-center">
            <div class="w-14 h-14 rounded-2xl bg-ocean-100 dark:bg-ocean-900/30 flex items-center justify-center mb-4">
                <Brain class="h-7 w-7 text-ocean-600 dark:text-ocean-400" />
            </div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-1">AI Analysis</h3>
            <p class="text-sm text-muted-foreground mb-5 max-w-md">
                Run a full AI assessment of this listing — condition, market position, negotiation
                strategy, and authenticity. Takes about 30–60 seconds; results stream in as each
                finishes.
            </p>
            <Button onclick={() => store.ensureAnalysis()} disabled={store.isAnyLoading}>
                <Brain class="h-4 w-4 mr-2 {store.isAnyLoading ? 'animate-pulse' : ''}" />
                Run AI analysis
            </Button>
        </div>
    {:else}
    <div class="flex border-b" role="tablist">
        {#each tabs as tab}
            {@const tabStatus = store.status[tab.key]}
            {@const TabIcon = tab.icon}
            <button type="button"
                role="tab"
                aria-selected={activeTab === tab.key}
                class="flex items-center justify-center gap-1.5 px-4 py-3 text-sm font-medium transition-colors {activeTab === tab.key
                    ? 'bg-background border-b-2 border-ocean-500 text-neutral-900 dark:text-white'
                    : 'text-muted-foreground hover:text-foreground'}"
                onclick={() => activeTab = tab.key}
            >
                <TabIcon class="h-3.5 w-3.5" />
                {tab.label}
                {#if tabStatus === 'completed'}
                    <span class="w-1.5 h-1.5 rounded-full bg-green-500" title="Loaded"></span>
                {:else if tabStatus === 'queued' || tabStatus === 'inFlight'}
                    <span class="w-1.5 h-1.5 rounded-full bg-yellow-500 animate-pulse" title="In progress"></span>
                {:else if tabStatus === 'failed'}
                    <span class="w-1.5 h-1.5 rounded-full bg-red-500" title="Failed"></span>
                {/if}
            </button>
        {/each}
    </div>

    {#if store.error}
        <div class="m-4 p-4 bg-red-50 dark:bg-red-950/30 border border-red-200 dark:border-red-800 rounded-lg flex items-start gap-3">
            <AlertCircle class="h-5 w-5 text-red-600 dark:text-red-400 flex-shrink-0 mt-0.5" />
            <div>
                <p class="text-sm font-medium text-red-800 dark:text-red-300">Analysis Error</p>
                <p class="text-sm text-red-600 dark:text-red-400">{store.error}</p>
            </div>
        </div>
    {/if}

    <div class="p-4 3xl:p-6 4xl:p-8" role="tabpanel">
        {#if activeTab === 'condition'}
            {#if store.condition && store.status.condition === 'completed'}
                <ConditionAnalysisCard analysis={store.condition} loading={false} />
            {:else if store.status.condition === 'queued' || store.status.condition === 'inFlight'}
                <AnalysisLoadingCard message={loadingMessages.condition.message} estimatedTime={loadingMessages.condition.time} />
            {:else if store.status.condition === 'failed'}
                {@render failureState(Wrench, 'Condition', store.componentError.condition, () => store.retryComponent('condition'))}
            {:else}
                {@render idleState(Wrench, 'Condition')}
            {/if}

        {:else if activeTab === 'market'}
            {#if store.market && store.status.market === 'completed'}
                <MarketPredictionCard prediction={store.market} loading={false} />
            {:else if store.status.market === 'queued' || store.status.market === 'inFlight'}
                <AnalysisLoadingCard message={loadingMessages.market.message} estimatedTime={loadingMessages.market.time} />
            {:else if store.status.market === 'failed'}
                {@render failureState(TrendingUp, 'Market', store.componentError.market, () => store.retryComponent('market'))}
            {:else}
                {@render idleState(TrendingUp, 'Market')}
            {/if}

        {:else if activeTab === 'negotiation'}
            {#if !isPremium}
                <AnalysisUpgradeOverlay teaser="Get AI-powered negotiation strategies with target prices, talking points, and leverage analysis">
                    {#snippet children()}
                        <NegotiationTipsCard strategy={null} loading={false} />
                    {/snippet}
                </AnalysisUpgradeOverlay>
            {:else if store.negotiation && store.status.negotiation === 'completed'}
                <NegotiationTipsCard strategy={store.negotiation} loading={false} />
            {:else if store.status.negotiation === 'queued' || store.status.negotiation === 'inFlight'}
                <AnalysisLoadingCard message={loadingMessages.negotiation.message} estimatedTime={loadingMessages.negotiation.time} />
            {:else if store.status.negotiation === 'failed'}
                {@render failureState(Handshake, 'Negotiation', store.componentError.negotiation, () => store.retryComponent('negotiation'))}
            {:else}
                {@render idleState(Handshake, 'Negotiation')}
            {/if}

        {:else if activeTab === 'authenticity'}
            {#if !isPremium}
                <AnalysisUpgradeOverlay teaser="Verify listing authenticity with fraud detection, seller verification, and market price validation">
                    {#snippet children()}
                        <AuthenticityScoreCard authenticity={null} loading={false} />
                    {/snippet}
                </AnalysisUpgradeOverlay>
            {:else if store.authenticity && store.status.authenticity === 'completed'}
                <AuthenticityScoreCard authenticity={store.authenticity} loading={false} />
            {:else if store.status.authenticity === 'queued' || store.status.authenticity === 'inFlight'}
                <AnalysisLoadingCard message={loadingMessages.authenticity.message} estimatedTime={loadingMessages.authenticity.time} />
            {:else if store.status.authenticity === 'failed'}
                {@render failureState(ShieldCheck, 'Authenticity', store.componentError.authenticity, () => store.retryComponent('authenticity'))}
            {:else}
                {@render idleState(ShieldCheck, 'Authenticity')}
            {/if}
        {/if}
    </div>

    {#if store.allCompleted && store.overallScore != null}
        <div class="p-4 border-t bg-neutral-50/50 dark:bg-neutral-800/30">
            <div class="flex items-center justify-between">
                <div>
                    <p class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Overall Assessment</p>
                    <p class="text-2xl font-bold {getScoreColor(store.overallScore)}">
                        {store.overallScore}/100
                    </p>
                </div>
            </div>
        </div>
    {:else if store.isPartiallyCompleted}
        <div class="p-4 border-t bg-amber-50/50 dark:bg-amber-950/20">
            <div class="flex items-center justify-between">
                <div>
                    <p class="text-sm font-medium text-amber-800 dark:text-amber-300">Partial analysis</p>
                    <p class="text-xs text-amber-700 dark:text-amber-400">
                        {store.succeededCount} of 4 components completed — retry the failed tabs above or regenerate.
                    </p>
                </div>
                <Button variant="outline" size="sm" onclick={() => store.regenerate()} disabled={store.isAnyLoading}>
                    <RefreshCw class="h-4 w-4 mr-1 {store.isAnyLoading ? 'animate-spin' : ''}" />
                    Regenerate
                </Button>
            </div>
        </div>
    {:else if store.isFullyFailed}
        <div class="p-4 border-t bg-red-50/50 dark:bg-red-950/20">
            <div class="flex items-center justify-between">
                <div>
                    <p class="text-sm font-medium text-red-800 dark:text-red-300">Analysis failed</p>
                    <p class="text-xs text-red-700 dark:text-red-400">
                        All 4 components failed. The LLM service may be unavailable.
                    </p>
                </div>
                <Button variant="outline" size="sm" onclick={() => store.regenerate()} disabled={store.isAnyLoading}>
                    <RefreshCw class="h-4 w-4 mr-1 {store.isAnyLoading ? 'animate-spin' : ''}" />
                    Retry All
                </Button>
            </div>
        </div>
    {/if}
    {/if}
</Card>

<script lang="ts">
	import { Bell, History, RefreshCw, Eye, Search, Sparkles, TrendingUp, Anchor } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { fly } from 'svelte/transition';

	interface Props {
		watchedBoatsCount: number;
		trackedModelsCount?: number;
		savedSearchesCount: number;
		smartDiscoveriesCount: number;
		matchesThisWeek: number;
		tierLimits: { maxWatchedBoats: number | null; maxSavedSearches: number | null; smartDiscoveriesEnabled: boolean } | null;
		onRefresh: () => void;
		onExport: () => void;
	}

	let {
		watchedBoatsCount,
		trackedModelsCount = 0,
		savedSearchesCount,
		smartDiscoveriesCount,
		matchesThisWeek,
		tierLimits,
		onRefresh,
		onExport
	}: Props = $props();

	// null limit = unlimited (Pro/Enterprise) — don't show usage fraction
	let watchedBoatsUsage = $derived(
		tierLimits && tierLimits.maxWatchedBoats != null
			? `${watchedBoatsCount}/${tierLimits.maxWatchedBoats}`
			: null
	);

	let savedSearchesUsage = $derived(
		tierLimits && tierLimits.maxSavedSearches != null
			? `${savedSearchesCount}/${tierLimits.maxSavedSearches}`
			: null
	);

	// Single source of truth for stat card styling — keeps the 5 cards visually identical.
	const STAT_CARD_CLASS =
		'bg-white dark:bg-white/10 shadow-sm dark:shadow-none backdrop-blur-sm rounded-xl p-4 border border-neutral-200 dark:border-transparent hover:-translate-y-0.5 hover:shadow-md transition-all duration-200';
	const STAT_LABEL_CLASS = 'text-neutral-500 dark:text-white/60 text-sm';
	const STAT_ICON_CLASS = 'w-4 h-4 text-neutral-400 dark:text-white/40';
	const STAT_VALUE_CLASS = 'text-2xl font-bold text-neutral-900 dark:text-white';
	const STAT_SUBLABEL_CLASS = 'text-xs text-neutral-400 dark:text-white/40 mt-1';
</script>

<!-- Hero Header -->
<div class="relative overflow-hidden bg-gradient-to-r from-ocean-50 via-aqua-50/50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-700 border-b border-ocean-100 dark:border-transparent">
	<!-- Wave SVG decoration (dark mode only) -->
	<div class="absolute inset-0 opacity-10 hidden dark:block">
		<svg class="absolute bottom-0 left-0 w-full h-32" viewBox="0 0 1440 120" preserveAspectRatio="none">
			<path d="M0,64L48,69.3C96,75,192,85,288,80C384,75,480,53,576,48C672,43,768,53,864,69.3C960,85,1056,107,1152,101.3C1248,96,1344,64,1392,48L1440,32L1440,120L1392,120C1344,120,1248,120,1152,120C1056,120,960,120,864,120C768,120,672,120,576,120C480,120,384,120,288,120C192,120,96,120,48,120L0,120Z" fill="currentColor" class="text-white/20"></path>
		</svg>
	</div>

	<div class="relative container-wide py-12 lg:py-16">
		<!-- Title area + action buttons -->
		<div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-6">
			<div class="flex-1" in:fly={{ y: -20, duration: 500 }}>
				<div class="flex items-center gap-4 mb-4">
					<div class="p-3 bg-ocean-100 dark:bg-white/20 backdrop-blur-sm rounded-xl">
						<Bell class="w-8 h-8 text-ocean-600 dark:text-white" />
					</div>
					<div>
						<h1
							data-testid="price-alerts-title"
							class="text-3xl lg:text-4xl font-bold text-neutral-900 dark:text-white font-display"
						>
							Your Market Monitor
						</h1>
						<p class="text-neutral-600 dark:text-white/80 mt-1">Your comprehensive boat monitoring command center</p>
					</div>
				</div>
			</div>

			<div class="flex flex-wrap items-center gap-3" in:fly={{ y: -20, duration: 500, delay: 100 }}>
				<Button
					onclick={onExport}
					variant="ghost"
					class="text-neutral-700 border-neutral-300 hover:bg-neutral-100 dark:text-white dark:border-white/30 dark:hover:bg-white/10"
					icon={History}
					data-testid="export-history-btn"
				>
					Export History
				</Button>
				<Button
					onclick={onRefresh}
					variant="ghost"
					class="text-neutral-700 border-neutral-300 hover:bg-neutral-100 dark:text-white dark:border-white/30 dark:hover:bg-white/10"
					icon={RefreshCw}
					data-testid="refresh-btn"
				>
					Refresh
				</Button>
			</div>
		</div>

		<!-- Stats bar -->
		<div
			class="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-4 mt-8"
			in:fly={{ y: 20, duration: 500, delay: 200 }}
			aria-live="polite"
		>
			<!-- Watched Boats -->
			<div class={STAT_CARD_CLASS}>
				<div class="flex items-center justify-between mb-1">
					<p class={STAT_LABEL_CLASS}>Watched Boats</p>
					<Eye class={STAT_ICON_CLASS} />
				</div>
				<p data-testid="active-alerts-count" class={STAT_VALUE_CLASS}>{watchedBoatsCount}</p>
				{#if watchedBoatsUsage}
					<p class={STAT_SUBLABEL_CLASS}>{watchedBoatsUsage} watched boats</p>
				{/if}
			</div>

			<!-- Tracked Models — NewListingForFavoritedModel (42) alerts. -->
			<div class={STAT_CARD_CLASS}>
				<div class="flex items-center justify-between mb-1">
					<p class={STAT_LABEL_CLASS}>Tracked Models</p>
					<Anchor class={STAT_ICON_CLASS} />
				</div>
				<p data-testid="tracked-models-count" class={STAT_VALUE_CLASS}>{trackedModelsCount}</p>
				{#if trackedModelsCount === 0}
					<p class={STAT_SUBLABEL_CLASS}>Favorite a design to track</p>
				{:else}
					<p class={STAT_SUBLABEL_CLASS}>Alerts on new listings</p>
				{/if}
			</div>

			<!-- Saved Searches -->
			<div class={STAT_CARD_CLASS}>
				<div class="flex items-center justify-between mb-1">
					<p class={STAT_LABEL_CLASS}>Saved Searches</p>
					<Search class={STAT_ICON_CLASS} />
				</div>
				<p class={STAT_VALUE_CLASS}>{savedSearchesCount}</p>
				{#if savedSearchesUsage}
					<p class={STAT_SUBLABEL_CLASS}>{savedSearchesUsage} searches</p>
				{/if}
			</div>

			<!-- Smart Discoveries -->
			<div class={STAT_CARD_CLASS}>
				<div class="flex items-center justify-between mb-1">
					<p class={STAT_LABEL_CLASS}>Smart Discoveries</p>
					<Sparkles class={STAT_ICON_CLASS} />
				</div>
				<p class={STAT_VALUE_CLASS}>{smartDiscoveriesCount}</p>
				{#if tierLimits && !tierLimits.smartDiscoveriesEnabled}
					<p class={STAT_SUBLABEL_CLASS}>Upgrade to enable</p>
				{/if}
			</div>

			<!-- Matches This Week -->
			<div class={STAT_CARD_CLASS}>
				<div class="flex items-center justify-between mb-1">
					<p class={STAT_LABEL_CLASS}>Matches This Week</p>
					<TrendingUp class={STAT_ICON_CLASS} />
				</div>
				<p data-testid="triggered-alerts-count" class={STAT_VALUE_CLASS}>{matchesThisWeek}</p>
			</div>
		</div>
	</div>
</div>

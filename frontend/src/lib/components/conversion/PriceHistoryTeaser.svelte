<script lang="ts">
	import { goto } from '$app/navigation';
	import { formatDate } from '$lib/utils/dateUtils';
	import { TrendingDown, TrendingUp, Calendar, History, ArrowRight, Sparkles } from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatPrice, type PriceHistory } from '$lib/types/boat';

	interface Props {
		priceHistory?: PriceHistory[];
		currentPrice: number;
		hasPriceReduction?: boolean;
		onSignupClick?: () => void;
	}

	let {
		priceHistory = [],
		currentPrice,
		hasPriceReduction = false,
		onSignupClick
	}: Props = $props();

	// Calculate teaser data
	let totalChanges = $derived(priceHistory.length);
	// First entry is the oldest (last in array)
	let firstEntry = $derived(priceHistory.length > 0 ? priceHistory[priceHistory.length - 1] : null);
	// Latest change is most recent (first in array)
	let latestChange = $derived(priceHistory.length > 1 ? priceHistory[0] : null);

	let priceChange = $derived(
		firstEntry
			? currentPrice - firstEntry.price
			: 0
	);

	let percentChange = $derived(
		firstEntry && firstEntry.price
			? Math.round((priceChange / firstEntry.price) * 100)
			: 0
	);

	let hasRecentDrop = $derived(
		hasPriceReduction ||
		(latestChange && latestChange.price > currentPrice)
	);

	function handleCta() {
		if (onSignupClick) {
			onSignupClick();
		} else {
			goto('/register');
		}
	}

</script>

{#if totalChanges > 0 || hasPriceReduction}
	<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 overflow-hidden">
		<!-- Header -->
		<div class="p-4 border-b border-neutral-100 dark:border-neutral-700">
			<div class="flex items-center justify-between">
				<div class="flex items-center gap-3">
					<div class="w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-500 flex items-center justify-center">
						<History class="w-5 h-5 text-white" />
					</div>
					<div>
						<h3 class="font-semibold text-neutral-900 dark:text-white">Price History</h3>
						<p class="text-sm text-neutral-500 dark:text-neutral-400">Track price changes over time</p>
					</div>
				</div>
				<Badge variant="secondary" class="bg-ocean-100 dark:bg-ocean-900/30 text-ocean-700 dark:text-ocean-300 border-0">
					{totalChanges} change{totalChanges !== 1 ? 's' : ''}
				</Badge>
			</div>
		</div>

		<!-- Teaser Content - Show first entry -->
		<div class="p-4 space-y-3">
			{#if hasRecentDrop}
				<div class="flex items-center gap-2 p-3 bg-seafoam-50 dark:bg-seafoam-900/20 rounded-lg border border-seafoam-200 dark:border-seafoam-800">
					<TrendingDown class="w-5 h-5 text-seafoam-600" />
					<span class="text-sm font-medium text-seafoam-700 dark:text-seafoam-300">Price recently reduced!</span>
				</div>
			{/if}

			{#if firstEntry}
				<div class="flex items-center justify-between py-2">
					<div class="flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400">
						<Calendar class="w-4 h-4" />
						<span>First listed</span>
					</div>
					<div class="text-right">
						<div class="font-semibold text-neutral-900 dark:text-white">
							{formatPrice(firstEntry.price)}
						</div>
						<div class="text-xs text-neutral-500">
							{formatDate(firstEntry.date)}
						</div>
					</div>
				</div>
			{/if}

			{#if percentChange !== 0}
				<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
					<span class="text-sm text-neutral-600 dark:text-neutral-400">Total change</span>
					<div class="flex items-center gap-1 {percentChange < 0 ? 'text-seafoam-600' : 'text-amber-600'}">
						{#if percentChange < 0}
							<TrendingDown class="w-4 h-4" />
						{:else}
							<TrendingUp class="w-4 h-4" />
						{/if}
						<span class="font-semibold">{percentChange > 0 ? '+' : ''}{percentChange}%</span>
					</div>
				</div>
			{/if}
		</div>

		<!-- Blurred preview of more history -->
		{#if totalChanges > 1}
			<div class="relative px-4 pb-2" aria-hidden="true">
				<div class="blur-sm select-none pointer-events-none space-y-2">
					{#each Array(Math.min(2, totalChanges - 1)) as _}
						<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
							<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-24"></div>
							<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-20"></div>
						</div>
					{/each}
				</div>
				<div class="absolute inset-0 bg-gradient-to-b from-transparent to-white dark:to-neutral-800"></div>
			</div>
		{/if}

		<!-- CTA -->
		<div class="p-4 bg-neutral-50 dark:bg-neutral-900/50 border-t border-neutral-100 dark:border-neutral-700">
			<button type="button"
				onclick={handleCta}
				class="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg text-sm font-medium bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white transition-all"
			>
				<History class="w-4 h-4" />
				Sign up to see full history
				<ArrowRight class="w-4 h-4" />
			</button>
			<p class="text-xs text-neutral-500 text-center mt-2">Get notified of future price drops</p>
		</div>
	</div>
{:else}
	<!-- Placeholder when no history -->
	<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 p-4">
		<div class="flex items-center gap-3 mb-3">
			<div class="w-10 h-10 rounded-xl bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center">
				<History class="w-5 h-5 text-neutral-400" />
			</div>
			<div>
				<h3 class="font-semibold text-neutral-900 dark:text-white">Price History</h3>
				<p class="text-sm text-neutral-500">No price changes recorded yet</p>
			</div>
		</div>
		<button type="button"
			onclick={handleCta}
			class="w-full flex items-center justify-center gap-2 py-2 text-sm text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 rounded-lg transition-colors"
		>
			<Sparkles class="w-4 h-4" />
			Get notified when price drops
		</button>
	</div>
{/if}

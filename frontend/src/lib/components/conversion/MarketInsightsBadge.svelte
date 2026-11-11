<script lang="ts">
	import { TrendingDown, TrendingUp, Minus, BarChart3, Sparkles } from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import { formatDealScore, dealScoreColorClass } from '$lib/utils/scoring/dealScore';

	interface Props {
		price: number;
		marketAverage?: number;
		percentDifference?: number;
		dealScore?: number;
		similarBoatsCount?: number;
		variant?: 'badge' | 'card' | 'inline';
		showSignupCTA?: boolean;
		onSignupClick?: () => void;
	}

	let {
		price,
		marketAverage,
		percentDifference,
		dealScore = 0,
		similarBoatsCount = 0,
		variant = 'badge',
		showSignupCTA = true,
		onSignupClick
	}: Props = $props();

	// Calculate percent difference if not provided
	let diff = $derived(
		percentDifference ?? (marketAverage && marketAverage > 0
			? Math.round(((price - marketAverage) / marketAverage) * 100)
			: null)
	);

	let position = $derived<'below' | 'above' | 'at'>(
		diff === null ? 'at' :
		diff < -5 ? 'below' :
		diff > 5 ? 'above' : 'at'
	);

	let badgeConfig = $derived({
		below: {
			icon: TrendingDown,
			text: `${Math.abs(diff || 0)}% below market`,
			class: 'bg-gradient-to-r from-seafoam-500 to-emerald-500 text-white border-0',
			tooltip: 'This boat is priced below similar listings in the market'
		},
		above: {
			icon: TrendingUp,
			text: `${Math.abs(diff || 0)}% above market`,
			class: 'bg-gradient-to-r from-amber-500 to-orange-500 text-white border-0',
			tooltip: 'This boat is priced above similar listings in the market'
		},
		at: {
			icon: Minus,
			text: 'At market price',
			class: 'bg-neutral-500 text-white border-0',
			tooltip: 'This boat is priced at the market average'
		}
	}[position]);

	function handleClick() {
		if (onSignupClick) {
			onSignupClick();
		}
	}
</script>

{#if variant === 'badge' && diff !== null}
	<Tooltip.Root>
		<Tooltip.Trigger>
			<Badge class="{badgeConfig.class} shadow-sm cursor-help">
				<badgeConfig.icon class="w-3 h-3 mr-1" />
				{badgeConfig.text}
			</Badge>
		</Tooltip.Trigger>
		<Tooltip.Content class="max-w-xs">
			<p class="text-sm">{badgeConfig.tooltip}</p>
			{#if similarBoatsCount > 0}
				<p class="text-xs text-neutral-400 mt-1">Based on {similarBoatsCount} similar boats</p>
			{/if}
			{#if showSignupCTA}
				<button type="button"
					onclick={handleClick}
					class="text-xs text-ocean-400 hover:text-ocean-300 mt-2 block"
				>
					Sign up to see full market analysis
				</button>
			{/if}
		</Tooltip.Content>
	</Tooltip.Root>

{:else if variant === 'card'}
	<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 p-4">
		<div class="flex items-center gap-3 mb-3">
			<div class="w-10 h-10 rounded-xl {position === 'below' ? 'bg-seafoam-100 dark:bg-seafoam-900/30' : position === 'above' ? 'bg-amber-100 dark:bg-amber-900/30' : 'bg-neutral-100 dark:bg-neutral-700'} flex items-center justify-center">
				<BarChart3 class="w-5 h-5 {position === 'below' ? 'text-seafoam-600' : position === 'above' ? 'text-amber-600' : 'text-neutral-600'}" />
			</div>
			<div>
				<div class="font-semibold text-neutral-900 dark:text-white">Market Position</div>
				<div class="text-sm text-neutral-500">How this price compares</div>
			</div>
		</div>

		{#if diff !== null}
			<div class="flex items-center gap-2 mb-3">
				<Badge class={badgeConfig.class}>
					<badgeConfig.icon class="w-3 h-3 mr-1" />
					{badgeConfig.text}
				</Badge>
			</div>
		{/if}

		{#if dealScore > 0}
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<span class="text-sm text-neutral-600 dark:text-neutral-400">Deal Score</span>
				<span class="font-semibold {dealScoreColorClass(dealScore)}">{formatDealScore(dealScore)}</span>
			</div>
		{/if}

		{#if similarBoatsCount > 0}
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<span class="text-sm text-neutral-600 dark:text-neutral-400">Similar Boats</span>
				<span class="font-semibold text-neutral-900 dark:text-white">{similarBoatsCount}</span>
			</div>
		{/if}

		{#if showSignupCTA}
			<button type="button"
				onclick={handleClick}
				class="w-full mt-3 py-2 text-sm text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 rounded-lg transition-colors flex items-center justify-center gap-2"
			>
				<Sparkles class="w-4 h-4" />
				See full market analysis
			</button>
		{/if}
	</div>

{:else if variant === 'inline'}
	<div class="flex items-center gap-4 text-sm">
		{#if diff !== null}
			<span class="flex items-center gap-1 {position === 'below' ? 'text-seafoam-600' : position === 'above' ? 'text-amber-600' : 'text-neutral-600'}">
				<badgeConfig.icon class="w-4 h-4" />
				{badgeConfig.text}
			</span>
		{/if}
		{#if similarBoatsCount > 0}
			<span class="text-neutral-500">
				vs {similarBoatsCount} similar boats
			</span>
		{/if}
	</div>
{/if}

<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import InlineAlertConfig from './InlineAlertConfig.svelte';
	import { Sparkles, DollarSign, Heart, Layers, Lock } from '@lucide/svelte';
	import {
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type SimilarBoatWatchCriteria
	} from '$lib/services/apiService';

	interface Props {
		alerts: AlertSubscription[];
		smartDiscoveriesEnabled: boolean;
		onToggleDealFinder: () => void;
		onToggleTasteMatcher: () => void;
		onUpdate?: (alert: AlertSubscription) => void;
	}

	let { alerts, smartDiscoveriesEnabled, onToggleDealFinder, onToggleTasteMatcher, onUpdate }: Props = $props();

	// Deal Finder = DealWatch subscription. Taste Matcher = SimilarBoatWatch
	// with a FavoritesSeed. The legacy numeric "smartAlertType" discriminator
	// is gone; the new system encodes these in Kind + criteria.
	let dealFinderAlert = $derived(alerts.find(a => a.kind === AlertSubscriptionKind.DealWatch));
	let tasteMatcherAlert = $derived(alerts.find(a => {
		if (a.kind !== AlertSubscriptionKind.SimilarBoatWatch) return false;
		const c = parseCriteria<SimilarBoatWatchCriteria>(a);
		return c?.seed?.$type === 'favorites';
	}));
	let similarFinderAlerts = $derived(alerts.filter(a => {
		if (a.kind !== AlertSubscriptionKind.SimilarBoatWatch) return false;
		const c = parseCriteria<SimilarBoatWatchCriteria>(a);
		return c?.seed?.$type === 'single';
	}));
	let expandedConfigId = $state<number | null>(null);

	function toggleExpandConfig(alertId: number) {
		expandedConfigId = expandedConfigId === alertId ? null : alertId;
	}
</script>

<section data-testid="smart-discoveries-section" class="space-y-4">
	<!-- Section Header -->
	<div class="flex items-center gap-3">
		<div class="p-2 bg-purple-100 dark:bg-purple-900/40 rounded-lg">
			<Sparkles class="w-5 h-5 text-purple-600 dark:text-purple-400" />
		</div>
		<div class="flex items-center gap-2">
			<h2 class="text-xl font-semibold text-neutral-900 dark:text-white">Smart Discoveries</h2>
			<Badge variant="secondary" class="bg-purple-100 text-purple-700 dark:bg-purple-900/50 dark:text-purple-300 border-transparent text-xs">
				Pro
			</Badge>
		</div>
	</div>

	<!-- Locked overlay CTA (non-Pro users) -->
	{#if !smartDiscoveriesEnabled}
		<div class="relative">
			<!-- Cards grid (locked) -->
			<div class="grid grid-cols-1 md:grid-cols-3 gap-4 opacity-60 pointer-events-none" aria-hidden="true">
				{@render dealFinderCard(true)}
				{@render tasteMatcherCard(true)}
				{@render similarFinderCard(true)}
			</div>

			<!-- Lock overlay -->
			<div class="absolute inset-0 flex items-center justify-center">
				<div class="bg-white/90 dark:bg-neutral-900/90 backdrop-blur-sm rounded-xl px-6 py-4 shadow-lg border border-purple-200 dark:border-purple-800 text-center max-w-sm">
					<Lock class="w-8 h-8 text-purple-500 mx-auto mb-2" />
					<p class="text-sm font-medium text-neutral-900 dark:text-white mb-1">AI-Powered Discoveries</p>
					<p class="text-xs text-neutral-500 dark:text-neutral-400">Upgrade to Pro to unlock AI-powered discoveries</p>
				</div>
			</div>
		</div>
	{:else}
		<!-- Cards grid (unlocked) -->
		<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
			{@render dealFinderCard(false)}
			{@render tasteMatcherCard(false)}
			{@render similarFinderCard(false)}
		</div>
	{/if}
</section>

<!-- Deal Finder Card -->
{#snippet dealFinderCard(locked: boolean)}
	<div
		data-testid="deal-finder-card"
		class="rounded-xl border p-5 text-center transition-all duration-300
			{dealFinderAlert && !locked
				? 'border-green-300 dark:border-green-700 bg-green-50/50 dark:bg-green-950/30 hover:shadow-depth-2 hover:-translate-y-0.5'
				: 'border-border dark:border-neutral-700 bg-card dark:bg-neutral-900 hover:shadow-depth-2 hover:-translate-y-0.5'}"
	>
		<!-- Icon -->
		<div class="inline-flex items-center justify-center p-3 rounded-full bg-green-100 dark:bg-green-900/40 mb-3">
			<DollarSign class="w-6 h-6 text-green-600 dark:text-green-400" />
		</div>

		<!-- Title -->
		<h3 class="text-base font-semibold text-neutral-900 dark:text-white mb-1">Deal Finder</h3>

		<!-- Description -->
		<p class="text-sm text-neutral-500 dark:text-neutral-400 mb-4">AI scans the market for undervalued boats</p>

		<!-- Toggle Switch -->
		{#if !locked}
			<button
				type="button"
				role="switch"
				aria-checked={!!dealFinderAlert}
				aria-label="Toggle Deal Finder"
				onclick={onToggleDealFinder}
				class="relative inline-flex h-6 w-11 shrink-0 rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none focus:ring-2 focus:ring-green-500 focus:ring-offset-2 dark:focus:ring-offset-neutral-900
					{dealFinderAlert ? 'bg-green-600' : 'bg-neutral-300 dark:bg-neutral-600'}"
			>
				<span
					class="pointer-events-none inline-block h-5 w-5 transform rounded-full bg-white shadow ring-0 transition duration-200 ease-in-out
						{dealFinderAlert ? 'translate-x-5' : 'translate-x-0'}"
				></span>
			</button>

			<p class="text-xs mt-2 font-medium {dealFinderAlert ? 'text-green-600 dark:text-green-400' : 'text-neutral-500 dark:text-neutral-400'}">
				{dealFinderAlert ? 'Active' : 'Off'}
			</p>
		{/if}

		<!-- Expandable Config -->
		{#if dealFinderAlert && !locked}
			<button
				type="button"
				onclick={() => toggleExpandConfig(dealFinderAlert!.id)}
				class="mt-3 text-xs text-green-600 dark:text-green-400 hover:underline focus:outline-none"
			>
				{expandedConfigId === dealFinderAlert.id ? 'Hide settings' : 'Configure alerts'}
			</button>

			{#if expandedConfigId === dealFinderAlert.id}
				<div class="mt-2 text-left">
					<InlineAlertConfig alert={dealFinderAlert} {onUpdate} />
				</div>
			{/if}
		{/if}
	</div>
{/snippet}

<!-- Taste Matcher Card -->
{#snippet tasteMatcherCard(locked: boolean)}
	<div
		data-testid="taste-matcher-card"
		class="rounded-xl border p-5 text-center transition-all duration-300
			{tasteMatcherAlert && !locked
				? 'border-pink-300 dark:border-pink-700 bg-pink-50/50 dark:bg-pink-950/30 hover:shadow-depth-2 hover:-translate-y-0.5'
				: 'border-border dark:border-neutral-700 bg-card dark:bg-neutral-900 hover:shadow-depth-2 hover:-translate-y-0.5'}"
	>
		<!-- Icon -->
		<div class="inline-flex items-center justify-center p-3 rounded-full bg-pink-100 dark:bg-pink-900/40 mb-3">
			<Heart class="w-6 h-6 text-pink-500 dark:text-pink-400" />
		</div>

		<!-- Title -->
		<h3 class="text-base font-semibold text-neutral-900 dark:text-white mb-1">Match My Taste</h3>

		<!-- Description -->
		<p class="text-sm text-neutral-500 dark:text-neutral-400 mb-4">AI builds a profile from your favorites and finds similar boats</p>

		<!-- Toggle Switch -->
		{#if !locked}
			<button
				type="button"
				role="switch"
				aria-checked={!!tasteMatcherAlert}
				aria-label="Toggle Match My Taste"
				onclick={onToggleTasteMatcher}
				class="relative inline-flex h-6 w-11 shrink-0 rounded-full border-2 border-transparent transition-colors duration-200 ease-in-out focus:outline-none focus:ring-2 focus:ring-pink-500 focus:ring-offset-2 dark:focus:ring-offset-neutral-900
					{tasteMatcherAlert ? 'bg-pink-500' : 'bg-neutral-300 dark:bg-neutral-600'}"
			>
				<span
					class="pointer-events-none inline-block h-5 w-5 transform rounded-full bg-white shadow ring-0 transition duration-200 ease-in-out
						{tasteMatcherAlert ? 'translate-x-5' : 'translate-x-0'}"
				></span>
			</button>

			<p class="text-xs mt-2 font-medium {tasteMatcherAlert ? 'text-pink-500 dark:text-pink-400' : 'text-neutral-500 dark:text-neutral-400'}">
				{tasteMatcherAlert ? 'Active' : 'Off'}
			</p>
		{/if}

		<!-- Expandable Config -->
		{#if tasteMatcherAlert && !locked}
			<button
				type="button"
				onclick={() => toggleExpandConfig(tasteMatcherAlert!.id)}
				class="mt-3 text-xs text-pink-500 dark:text-pink-400 hover:underline focus:outline-none"
			>
				{expandedConfigId === tasteMatcherAlert.id ? 'Hide settings' : 'Configure alerts'}
			</button>

			{#if expandedConfigId === tasteMatcherAlert.id}
				<div class="mt-2 text-left">
					<InlineAlertConfig alert={tasteMatcherAlert} {onUpdate} />
				</div>
			{/if}
		{/if}
	</div>
{/snippet}

<!-- Similar Finder Card -->
{#snippet similarFinderCard(locked: boolean)}
	<div
		data-testid="similar-finder-card"
		class="rounded-xl border p-5 text-center transition-all duration-300 border-border dark:border-neutral-700 bg-card dark:bg-neutral-900 hover:shadow-depth-2 hover:-translate-y-0.5"
	>
		<!-- Icon -->
		<div class="inline-flex items-center justify-center p-3 rounded-full bg-blue-100 dark:bg-blue-900/40 mb-3">
			<Layers class="w-6 h-6 text-blue-600 dark:text-blue-400" />
		</div>

		<!-- Title -->
		<h3 class="text-base font-semibold text-neutral-900 dark:text-white mb-1">Find Similar</h3>

		<!-- Description -->
		<p class="text-sm text-neutral-500 dark:text-neutral-400 mb-4">Discover boats similar to ones you're viewing</p>

		<!-- Informational count (not toggleable) -->
		{#if !locked}
			{#if similarFinderAlerts.length > 0}
				<div class="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-full bg-blue-100 dark:bg-blue-900/40 text-blue-700 dark:text-blue-300">
					<Layers class="w-3.5 h-3.5" />
					<span class="text-sm font-medium">
						Watching {similarFinderAlerts.length} boat{similarFinderAlerts.length === 1 ? '' : 's'} for similar listings
					</span>
				</div>
			{:else}
				<p class="text-xs text-neutral-500 dark:text-neutral-400 italic">
					Visit a listing page to add similar-boat alerts
				</p>
			{/if}
		{/if}
	</div>
{/snippet}

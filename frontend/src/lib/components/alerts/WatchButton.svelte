<script lang="ts">
	import { Eye, EyeOff, Loader2, ChevronDown, DollarSign } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import apiService from '$lib/services/apiService';
	import { AlertSubscriptionKind } from '$lib/services/apiService';
	import type { WatchScrapeStatus } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { notificationManagementStore } from '$lib/stores/notificationManagementStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('WatchButton');

	interface Props {
		boatId: number;
		boatTitle: string;
		currentPrice?: number;
		isWatching?: boolean;
		existingAlertId?: number | null;
		onWatchChange?: (watching: boolean) => void;
	}

	let {
		boatId,
		boatTitle,
		currentPrice,
		isWatching = false,
		existingAlertId = null,
		onWatchChange
	}: Props = $props();

	let loading = $state(false);
	let watching = $state(false);
	let alertId = $state<number | null>(null);
	let scrapeStatus = $state<WatchScrapeStatus | null>(null);
	let showTooltip = $state(false);

	// Target price editor — optional threshold that the user can set BEFORE
	// creating a watch. When set, the BoatWatch criteria carries a
	// PriceDropAbs derived from (currentPrice - targetPrice) so the matcher
	// fires only once the listing drops to the target. When unset, the
	// criteria sets WatchAnyPriceChange = true and the matcher fires on any
	// price movement from the basis price.
	let showTargetEditor = $state(false);
	let targetPriceInput = $state('');

	// T-0445: confirmation modal before destructive un-watch.
	let showUnwatchConfirm = $state(false);

	// Default target suggestion = 10% below current price, rounded to the
	// nearest $500 for a clean-looking number. Users can edit to anything.
	let suggestedTarget = $derived(
		currentPrice && currentPrice > 0
			? Math.round((currentPrice * 0.9) / 500) * 500
			: null
	);

	function openTargetEditor() {
		if (suggestedTarget !== null && targetPriceInput === '') {
			targetPriceInput = String(suggestedTarget);
		}
		showTargetEditor = true;
	}

	function parseTargetPrice(): number | undefined {
		const trimmed = targetPriceInput.trim().replace(/[$,]/g, '');
		if (!trimmed) return undefined;
		const parsed = Number(trimmed);
		if (!Number.isFinite(parsed) || parsed <= 0) return undefined;
		return parsed;
	}

	// Sync external prop changes (including initial value), but not during in-flight requests
	$effect(() => {
		if (!loading) {
			watching = isWatching;
		}
	});

	// Sync existingAlertId from parent (survives page reload)
	$effect(() => {
		if (existingAlertId != null) {
			alertId = existingAlertId;
		}
	});

	// Fetch scrape status when watching
	$effect(() => {
		if (watching && boatId) {
			loadScrapeStatus();
		} else {
			scrapeStatus = null;
		}
	});

	async function loadScrapeStatus() {
		try {
			const response = await apiService.getWatchScrapeStatus(boatId);
			if (response.success && response.data) {
				scrapeStatus = response.data;
			}
		} catch (err) {
			log.debug('Watch state preload failed (non-critical)', { error: String(err) });
		}
	}

	function formatTimeAgo(dateStr: string | null): string {
		if (!dateStr) return 'Never';
		const date = new Date(dateStr);
		const now = new Date();
		const diffMs = now.getTime() - date.getTime();
		const diffMin = Math.floor(diffMs / 60000);
		if (diffMin < 1) return 'Just now';
		if (diffMin < 60) return `${diffMin}m ago`;
		const diffHours = Math.floor(diffMin / 60);
		if (diffHours < 24) return `${diffHours}h ago`;
		const diffDays = Math.floor(diffHours / 24);
		return `${diffDays}d ago`;
	}

	function formatTimeUntil(dateStr: string | null): string {
		if (!dateStr) return 'Pending';
		const date = new Date(dateStr);
		const now = new Date();
		const diffMs = date.getTime() - now.getTime();
		if (diffMs <= 0) return 'Soon';
		const diffMin = Math.floor(diffMs / 60000);
		if (diffMin < 60) return `in ${diffMin}m`;
		const diffHours = Math.floor(diffMin / 60);
		if (diffHours < 24) return `in ${diffHours}h`;
		const diffDays = Math.floor(diffHours / 24);
		return `in ${diffDays}d`;
	}

	let tooltipLines = $derived.by(() => {
		if (!watching) return [] as Array<{ label: string; value: string }>;
		const lines: Array<{ label: string; value: string }> = [];

		// BoatWatch fires on any price drop from the criteria's basis price
		// (see BoatWatchMatchStrategy). We don't have the criteria here, only
		// the current price the parent passed in, so we describe the basis.
		if (currentPrice && currentPrice > 0) {
			lines.push({ label: 'Alert on drop from', value: `$${currentPrice.toLocaleString()}` });
		} else {
			lines.push({ label: 'Watching for', value: 'any price change' });
		}

		if (scrapeStatus) {
			lines.push({ label: 'Last checked', value: formatTimeAgo(scrapeStatus.lastScrapedAt) });
			lines.push({
				label: 'Next check',
				value: scrapeStatus.lastScrapedAt
					? formatTimeUntil(scrapeStatus.nextScrapeAt)
					: 'Pending first check'
			});
		} else {
			lines.push({ label: 'Status', value: 'Loading…' });
		}

		lines.push({ label: 'Notify', value: 'Email + Push' });
		return lines;
	});

	// T-0445: clicking "Watching" no longer immediately deletes the alert.
	// It opens a confirmation dialog. Creating a watch (off → on) still
	// happens directly because that path is non-destructive.
	function handleButtonClick() {
		if (loading) return;
		if (watching) {
			showUnwatchConfirm = true;
		} else {
			toggleWatch();
		}
	}

	function cancelUnwatch() {
		showUnwatchConfirm = false;
	}

	async function confirmUnwatch() {
		showUnwatchConfirm = false;
		await toggleWatch();
	}

	async function toggleWatch() {
		if (loading) return;
		loading = true;

		try {
			if (watching) {
				if (!alertId) {
					// No alertId available — just toggle state off visually
					watching = false;
					onWatchChange?.(false);
					return;
				}
				// Delete existing watch alert
				const response = await apiService.deleteAlertSubscription(alertId);
				if (response.success) {
					watching = false;
					alertId = null;
					scrapeStatus = null;
					// Refresh the global alert store so any other consumers
					// (boat-listings page derived state, /app/alerts list,
					// dashboard) reflect the deletion immediately.
					notificationManagementStore.loadPriceAlerts();
					notifications.add({
						type: 'info',
						title: 'Watch Removed',
						message: `No longer watching ${boatTitle}.`,
						duration: 3000
					});
					onWatchChange?.(false);
				} else {
					throw new Error('Failed to remove watch');
				}
			} else {
				// Create a BoatWatch subscription. The criteria captures the
				// listing id, the basis price (so future drops are measured
				// from "what it cost when you started watching"), and either
				// a PriceDropAbs threshold (when the user set a target) or
				// WatchAnyPriceChange = true (any movement). Mode = "favorite"
				// flags this as a personal-favorite-style watch so future
				// per-Kind UI can group it with the user's favorited listings.
				const targetPrice = parseTargetPrice();
				const response = await apiService.createAlertSubscription({
					kind: AlertSubscriptionKind.BoatWatch,
					name: boatTitle,
					criteria: {
						boatListingId: boatId,
						basisPrice: currentPrice ?? undefined,
						watchAnyPriceChange: !targetPrice,
						...(targetPrice && currentPrice ? { priceDropAbs: currentPrice - targetPrice } : {}),
						mode: 'favorite'
					},
					preferencesOverride: { email: true, push: true }
				});
				if (response.success && response.data) {
					watching = true;
					alertId = response.data.id;
					showTargetEditor = false;
					// Refresh the global alert store so the parent's
					// existingWatchAlert lookup picks up the new subscription
					// without needing a page reload.
					notificationManagementStore.loadPriceAlerts();
					notifications.add({
						type: 'success',
						title: 'Watching',
						message: targetPrice
							? `You'll be notified if ${boatTitle} drops below $${targetPrice.toLocaleString()}.`
							: `You will be notified of any price drops on ${boatTitle}.`,
						duration: 3000
					});
					onWatchChange?.(true);
				} else {
					throw new Error('Failed to create watch');
				}
			}
		} catch (err) {
			log.error('Watch toggle failed', err, { boatId, watching });
			notifications.add({
				type: 'error',
				title: 'Error',
				message: watching
					? 'Could not remove watch. Please try again.'
					: 'Could not create watch. Please try again.',
				duration: 5000
			});
		} finally {
			loading = false;
		}
	}
</script>

<style>
	@keyframes subtle-pulse {
		0%, 100% { opacity: 1; }
		50% { opacity: 0.8; }
	}

	.watching-pulse {
		animation: subtle-pulse 2s ease-in-out infinite;
	}
</style>

<div
	class="relative inline-block"
	role="presentation"
	onmouseenter={() => showTooltip = true}
	onmouseleave={() => showTooltip = false}
>
	<!--
		Split button: main "Watch" action on the left, small chevron on the
		right that opens the target-price editor. The chevron is only shown
		when the user is NOT already watching — once a watch exists, the
		target is fixed for the alert's lifetime (editing requires going
		through the inline alert editor on /app/alerts).
	-->
	<div class="inline-flex rounded-md overflow-hidden" role="group">
		<button
			type="button"
			onclick={handleButtonClick}
			disabled={loading}
			class="btn btn-sm active:scale-[0.97] transition-all duration-150
				{watching
					? 'bg-ocean-600 hover:bg-ocean-700 text-white border-ocean-600 dark:bg-ocean-500 dark:hover:bg-ocean-600 dark:border-ocean-500 watching-pulse'
					: 'btn-outline text-neutral-700 dark:text-neutral-300'}
				{!watching ? 'rounded-r-none border-r-0' : ''}"
			data-testid="watch-btn"
			aria-pressed={watching ? 'true' : 'false'}
			aria-label={watching ? 'Stop watching this boat' : 'Watch for price drops'}
		>
			<div class="flex items-center justify-center space-x-2">
				{#if loading}
					<Loader2 class="w-4 h-4 animate-spin" />
					<span>{watching ? 'Removing...' : 'Creating...'}</span>
				{:else if watching}
					<EyeOff class="w-4 h-4" />
					<span>Watching</span>
				{:else}
					<Eye class="w-4 h-4" />
					<span>Watch</span>
				{/if}
			</div>
		</button>

		{#if !watching && !loading}
			<button
				type="button"
				onclick={() => (showTargetEditor ? (showTargetEditor = false) : openTargetEditor())}
				class="btn btn-sm btn-outline text-neutral-700 dark:text-neutral-300 rounded-l-none px-2"
				aria-label="Set a target price"
				title="Set a target price"
				data-testid="watch-target-toggle"
			>
				<ChevronDown class="w-4 h-4 transition-transform {showTargetEditor ? 'rotate-180' : ''}" />
			</button>
		{/if}
	</div>

	{#if showTargetEditor && !watching}
		<div
			class="absolute top-full left-0 mt-2 z-50
				bg-card dark:bg-neutral-900 border border-border dark:border-neutral-700
				rounded-lg shadow-depth-3 p-3 min-w-[260px]"
			data-testid="watch-target-editor"
		>
			<label for="watch-target-price-input" class="text-xs font-semibold text-neutral-700 dark:text-neutral-300 block mb-1.5">
				Alert me when the price drops below
			</label>
			<div class="relative">
				<DollarSign class="absolute left-2.5 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
				<input
					id="watch-target-price-input"
					type="text"
					inputmode="numeric"
					bind:value={targetPriceInput}
					placeholder={suggestedTarget !== null ? suggestedTarget.toLocaleString() : '50,000'}
					class="w-full pl-8 pr-3 py-2 text-sm rounded-md border border-border dark:border-neutral-700
						bg-background dark:bg-neutral-800 text-neutral-900 dark:text-white
						focus:outline-none focus:ring-2 focus:ring-ocean-500"
				/>
			</div>
			{#if currentPrice && currentPrice > 0}
				<p class="text-[11px] text-neutral-500 dark:text-neutral-400 mt-1.5">
					Current price: ${currentPrice.toLocaleString()}
					{#if suggestedTarget !== null}
						· <button
							type="button"
							class="underline hover:text-ocean-600 dark:hover:text-ocean-400"
							onclick={() => (targetPriceInput = String(suggestedTarget))}
						>Suggest 10% off</button>
					{/if}
				</p>
			{/if}
			<p class="text-[11px] text-neutral-500 dark:text-neutral-400 mt-1">
				Leave blank to get notified of <em>any</em> price drop.
			</p>
			<div class="flex items-center gap-2 mt-3">
				<button
					type="button"
					onclick={toggleWatch}
					disabled={loading}
					class="flex-1 btn btn-sm bg-ocean-600 hover:bg-ocean-700 text-white border-ocean-600"
				>
					{#if loading}
						<Loader2 class="w-4 h-4 animate-spin mr-1" />
					{:else}
						<Eye class="w-4 h-4 mr-1" />
					{/if}
					Start watching
				</button>
				<button
					type="button"
					onclick={() => (showTargetEditor = false)}
					class="btn btn-sm btn-outline"
				>
					Cancel
				</button>
			</div>
		</div>
	{/if}

	<!--
		Tooltip: positioned BELOW the button (top-full) so it never clips into
		the sticky navbar above. Uses the project tooltip z-index (700) so it
		sits above the navbar (200) and any other sticky chrome. Native
		`title` attribute is intentionally omitted — we'd otherwise get a
		second browser tooltip racing with this one.
	-->
	{#if showUnwatchConfirm}
		<div
			class="fixed inset-0 z-[1000] flex items-center justify-center bg-black/50 backdrop-blur-sm"
			role="dialog"
			aria-modal="true"
			aria-labelledby="unwatch-confirm-title"
			data-testid="unwatch-confirm-dialog"
		>
			<div
				class="bg-card dark:bg-neutral-900 border border-border dark:border-neutral-700
					rounded-xl shadow-depth-3 p-5 max-w-sm w-[90%] mx-4"
			>
				<h2 id="unwatch-confirm-title" class="text-base font-semibold text-neutral-900 dark:text-white mb-2">
					Stop watching this boat?
				</h2>
				<p class="text-sm text-neutral-600 dark:text-neutral-300 mb-4">
					You will no longer receive price-drop alerts for {boatTitle}. Any custom thresholds you set will be lost.
				</p>
				<div class="flex items-center justify-end gap-2">
					<button
						type="button"
						onclick={cancelUnwatch}
						class="btn btn-sm btn-outline"
						data-testid="unwatch-cancel-btn"
					>
						Cancel
					</button>
					<button
						type="button"
						onclick={confirmUnwatch}
						disabled={loading}
						class="btn btn-sm bg-rose-600 hover:bg-rose-700 text-white border-rose-600"
						data-testid="unwatch-confirm-btn"
					>
						{#if loading}
							<Loader2 class="w-4 h-4 animate-spin mr-1" />
						{/if}
						Stop watching
					</button>
				</div>
			</div>
		</div>
	{/if}

	{#if watching && showTooltip && tooltipLines.length > 0}
		<div
			class="absolute top-full left-1/2 -translate-x-1/2 mt-2
				px-3 py-2.5 rounded-lg shadow-depth-2
				bg-neutral-900 dark:bg-neutral-800 text-white text-xs
				pointer-events-none min-w-[220px] max-w-[280px]
				border border-neutral-700 dark:border-neutral-700"
			style="z-index: var(--z-tooltip, 700);"
			data-testid="watch-tooltip"
			role="tooltip"
		>
			<!-- Upward arrow -->
			<div class="absolute bottom-full left-1/2 -translate-x-1/2 w-0 h-0
				border-l-4 border-r-4 border-b-4
				border-l-transparent border-r-transparent border-b-neutral-900 dark:border-b-neutral-800">
			</div>
			<div class="font-semibold text-ocean-300 dark:text-ocean-300 mb-1.5 pb-1.5 border-b border-neutral-700">
				Watching this boat
			</div>
			<dl class="space-y-1">
				{#each tooltipLines as line}
					<div class="flex items-baseline justify-between gap-3">
						<dt class="text-neutral-400 dark:text-neutral-400 text-[10px] uppercase tracking-wide">{line.label}</dt>
						<dd class="text-white font-medium text-right">{line.value}</dd>
					</div>
				{/each}
			</dl>
			<div class="mt-1.5 pt-1.5 border-t border-neutral-700 text-[10px] text-neutral-400">
				Click to stop watching
			</div>
		</div>
	{/if}
</div>

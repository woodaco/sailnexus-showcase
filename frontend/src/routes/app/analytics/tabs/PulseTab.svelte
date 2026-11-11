<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { AlertCircle, ArrowDownRight, ArrowUpRight, Clock, Anchor, Bell } from '@lucide/svelte';
	import { pulseStore } from '$lib/stores/analytics/pulseStore.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';
	import TrustBadge from '$lib/components/analytics/TrustBadge.svelte';

	const movers = $derived(pulseStore.movers);
	const alerts = $derived(pulseStore.alerts);
	const moverState = $derived(pulseStore.moverState);
	const alertState = $derived(pulseStore.alertState);

	const lookbackOptions = [7, 14, 30, 90];
	let lookback = $state(30);

	onMount(() => {
		void pulseStore.loadAll();
	});

	function changeLookback(days: number) {
		lookback = days;
		void pulseStore.loadMovers(days);
	}

	function fmtDays(n: number): string {
		if (n < 30) return `${n}d on market`;
		if (n < 365) return `${Math.round(n / 30)}mo on market`;
		return `${(n / 365).toFixed(1)}y on market`;
	}

	function severityClasses(severity: string): string {
		switch (severity?.toLowerCase()) {
			case 'high':
				return 'border-red-500/60 bg-red-50 dark:bg-red-900/10 text-red-800 dark:text-red-200';
			case 'medium':
				return 'border-amber-500/60 bg-amber-50 dark:bg-amber-900/10 text-amber-800 dark:text-amber-200';
			default:
				return 'border-blue-500/60 bg-blue-50 dark:bg-blue-900/10 text-blue-800 dark:text-blue-200';
		}
	}
</script>

<div class="space-y-6">
	<!-- Watchlist Movers -->
	<ChartShell
		title="Watchlist Movers"
		subtitle="Favorited boats whose price moved in the selected window"
		height={360}
		loading={moverState.loading}
		error={moverState.error}
		empty={!moverState.loading && !moverState.error && movers.length === 0}
		emptyTitle="No price moves on your watchlist yet"
		emptyBody={`Includes favorited listings AND active listings matching any boat-model you've favorited. None changed price in the last ${lookback} days — try a longer window, or favorite more boats to widen the net.`}
		emptyIcon={Anchor}
		onRetry={() => pulseStore.loadMovers(lookback)}
		attribution={{
			source: 'UserFavorites + PriceHistories',
			sampleSize: movers.length,
			methodology: `Anchor = last PriceHistory ≤ ${lookback}d ago; delta = current − anchor`,
			computedAt: new Date()
		}}
	>
		{#snippet actions()}
			<div class="flex items-center gap-1 rounded-md border border-neutral-300 dark:border-neutral-600 p-0.5">
				{#each lookbackOptions as days (days)}
					<button
						type="button"
						onclick={() => changeLookback(days)}
						class="px-2.5 py-1 text-xs font-medium rounded transition-colors {lookback === days
							? 'bg-ocean-600 text-white'
							: 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-700'}"
					>
						{days}d
					</button>
				{/each}
			</div>
		{/snippet}

		<div class="overflow-x-auto">
			<table class="w-full text-sm">
				<thead>
					<tr class="text-left text-xs uppercase tracking-wide text-neutral-500 dark:text-neutral-400 border-b border-neutral-200 dark:border-neutral-700">
						<th class="py-2 pr-4">Boat</th>
						<th class="py-2 px-2 text-right">Price</th>
						<th class="py-2 px-2 text-right">Change</th>
						<th class="py-2 px-2 text-right">Deal</th>
						<th class="py-2 pl-2 text-right">Listed</th>
					</tr>
				</thead>
				<tbody>
					{#each movers as m (m.boatListingId)}
						{@const isDown = m.priceDelta < 0}
						<tr
							class="border-b border-neutral-100 dark:border-neutral-800 hover:bg-neutral-50 dark:hover:bg-neutral-800/50 cursor-pointer transition-colors"
							onclick={() => goto(`/app/boat-listings/${m.boatListingId}`)}
						>
							<td class="py-3 pr-4">
								<div class="flex items-center gap-3">
									{#if m.primaryImageUrl}
										<img
											src={m.primaryImageUrl}
											alt=""
											class="w-12 h-9 object-cover rounded bg-neutral-100 dark:bg-neutral-700"
											loading="lazy"
										/>
									{:else}
										<div class="w-12 h-9 rounded bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center">
											<Anchor class="w-4 h-4 text-neutral-400" />
										</div>
									{/if}
									<div class="min-w-0">
										<div class="font-medium text-neutral-900 dark:text-white truncate max-w-xs flex items-center gap-1.5">
											<span class="truncate">{[m.year, m.make, m.model].filter(Boolean).join(' ') || m.title || `Listing #${m.boatListingId}`}</span>
											<TrustBadge score={m.authenticityScore} />
										</div>
										<div class="text-xs text-neutral-500 dark:text-neutral-400 inline-flex items-center gap-1">
											<Clock class="w-3 h-3" /> {fmtDays(m.daysOnMarket)}
										</div>
									</div>
								</div>
							</td>
							<td class="py-3 px-2 text-right tabular-nums font-medium text-neutral-900 dark:text-white">
								{formatPriceCompact(m.currentPrice)}
							</td>
							<td class="py-3 px-2 text-right">
								<span
									class="inline-flex items-center gap-0.5 tabular-nums font-semibold {isDown
										? 'text-green-600 dark:text-green-400'
										: 'text-red-600 dark:text-red-400'}"
								>
									{#if isDown}
										<ArrowDownRight class="w-3.5 h-3.5" />
									{:else}
										<ArrowUpRight class="w-3.5 h-3.5" />
									{/if}
									{m.priceDeltaPercent > 0 ? '+' : ''}{m.priceDeltaPercent.toFixed(1)}%
								</span>
								<div class="text-xs text-neutral-500 dark:text-neutral-400 tabular-nums">
									{formatPriceCompact(Math.abs(m.priceDelta))}
								</div>
							</td>
							<td class="py-3 px-2 text-right">
								{#if m.dealScore != null}
									{@const score = Math.round(Number(m.dealScore))}
									<span
										class="inline-flex items-center justify-center min-w-[2.5rem] px-1.5 py-0.5 rounded text-xs font-bold tabular-nums {score >= 80
											? 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-300'
											: score >= 60
												? 'bg-amber-100 text-amber-800 dark:bg-amber-900/30 dark:text-amber-300'
												: 'bg-neutral-100 text-neutral-700 dark:bg-neutral-700 dark:text-neutral-300'}"
									>
										{score}
									</span>
								{:else}
									<span class="text-xs text-neutral-400">—</span>
								{/if}
							</td>
							<td class="py-3 pl-2 text-right text-xs text-neutral-500 dark:text-neutral-400 tabular-nums">
								{new Date(m.firstSeenDate).toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: '2-digit' })}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>
	</ChartShell>

	<!-- Market Alerts -->
	<ChartShell
		title="Market Alerts"
		subtitle="Detected anomalies — price drops, inventory surges, long-listed boats"
		height={300}
		loading={alertState.loading}
		error={alertState.error}
		empty={!alertState.loading && !alertState.error && alerts.length === 0}
		emptyTitle="Quiet right now"
		emptyBody="No market-wide anomalies detected in the last 24h. This panel surfaces detected anomalies (price drops > 10%, inventory spikes, aged inventory) — it is independent from your saved price alerts (those live under Alerts in the sidebar)."
		emptyIcon={Bell}
		onRetry={() => pulseStore.loadAlerts()}
		attribution={{
			source: 'AnalyticsManager.GetMarketAlertsAsync',
			sampleSize: alerts.length,
			computedAt: new Date()
		}}
	>
		<div class="space-y-2">
			{#each alerts as alert (alert.id)}
				<div
					class="flex items-start gap-3 p-3 rounded-lg border-l-4 {severityClasses(alert.severity)}"
				>
					<AlertCircle class="w-4 h-4 mt-0.5 flex-shrink-0" />
					<div class="flex-1 min-w-0">
						<div class="flex items-start justify-between gap-2">
							<h4 class="text-sm font-semibold truncate">{alert.title}</h4>
							<time class="text-xs opacity-70 flex-shrink-0 tabular-nums">
								{new Date(alert.createdAt).toLocaleDateString(undefined, { month: 'short', day: 'numeric' })}
							</time>
						</div>
						<p class="text-xs mt-1 opacity-90">{alert.description}</p>
						{#if alert.relatedEntityType === 'boat' && alert.relatedEntityId}
							<a
								href={`/app/boat-listings/${alert.relatedEntityId}`}
								class="mt-1.5 inline-block text-xs font-medium underline decoration-dotted hover:opacity-80"
							>
								View listing →
							</a>
						{/if}
					</div>
				</div>
			{/each}
		</div>
	</ChartShell>
</div>

<script lang="ts">
	import {
		Bell,
		Plus,
		Trash2,
		ArrowRight,
		ToggleLeft,
		ToggleRight,
		Anchor
	} from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import {
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type BoatWatchCriteria
	} from '$lib/services/apiService';

	let {
		priceAlerts,
		formatPrice,
		formatDate,
		onDeletePriceAlert,
		onCreateAlert,
		onToggleAlertActive
	}: {
		priceAlerts: AlertSubscription[];
		formatPrice: (price: number) => string;
		formatDate: (dateString: string) => string;
		onDeletePriceAlert: (alertId: number) => void;
		onCreateAlert: () => void;
		onToggleAlertActive: (alertId: number, isActive: boolean) => void;
	} = $props();

	function isActive(a: AlertSubscription): boolean {
		return !a.pausedUntil || new Date(a.pausedUntil).getTime() < Date.now();
	}

	function displayName(a: AlertSubscription): string {
		return a.name || a.kindLabel || 'Alert';
	}

	function summary(a: AlertSubscription): string {
		if (a.kind === AlertSubscriptionKind.BoatWatch) {
			const c = parseCriteria<BoatWatchCriteria>(a);
			if (c?.priceDropAbs && c?.basisPrice) {
				return `Notify at ${formatPrice(c.basisPrice - c.priceDropAbs)}`;
			}
			if (c?.basisPrice) return `Watching from ${formatPrice(c.basisPrice)}`;
			return 'Watching for price drops';
		}
		return a.kindLabel;
	}

	function boatHref(a: AlertSubscription): string | undefined {
		if (a.kind !== AlertSubscriptionKind.BoatWatch) return undefined;
		const c = parseCriteria<BoatWatchCriteria>(a);
		return c?.boatListingId ? `/app/boat-listings/${c.boatListingId}` : undefined;
	}
</script>

<!-- Price Alerts Tab Container -->
<div
	class="group relative bg-card dark:bg-neutral-900/50
	rounded-2xl border border-border/60 dark:border-neutral-700/50
	shadow-depth-1 hover:shadow-depth-2 transition-all duration-500 overflow-hidden"
>
	<div
		class="absolute top-0 left-0 right-0 h-1
		bg-gradient-to-r from-emerald-400 via-aqua-400 to-emerald-400"
	></div>

	<div
		class="flex items-center justify-between px-6 py-5 border-b border-neutral-100 dark:border-neutral-800"
	>
		<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3">
			<div
				class="w-8 h-8 rounded-lg bg-gradient-to-br from-emerald-100 to-emerald-200
				dark:from-emerald-900 dark:to-emerald-800 flex items-center justify-center"
			>
				<Bell class="w-4 h-4 text-emerald-600 dark:text-emerald-400" />
			</div>
			Alert Subscriptions
		</h3>
		<div class="flex items-center gap-3">
			<a
				href="/app/alerts"
				class="text-sm font-medium text-ocean-600 hover:text-ocean-700
				flex items-center gap-1 group/link"
			>
				View All
				<ArrowRight class="w-4 h-4 group-hover/link:translate-x-1 transition-transform" />
			</a>
			<Button
				onclick={onCreateAlert}
				variant="secondary"
				icon={Plus}
				iconPosition="left"
				class="text-sm"
			>
				New Alert
			</Button>
		</div>
	</div>

	<div class="p-6">
		{#if priceAlerts.length > 0}
			<div class="space-y-4">
				{#each priceAlerts as alert (alert.id)}
					{@const active = isActive(alert)}
					{@const href = boatHref(alert)}
					<div
						class="group/alert relative flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 p-5 pl-6
						bg-card dark:bg-neutral-800/50
						rounded-2xl border border-border/60 dark:border-neutral-700/50
						shadow-sm hover:shadow-depth-2 hover:border-aqua-300 dark:hover:border-aqua-600
						hover:-translate-y-0.5 hover:scale-[1.01] transition-all duration-300 ease-out"
					>
						<div
							class="absolute left-0 top-4 bottom-4 w-1 rounded-full
							{active
								? 'bg-gradient-to-b from-emerald-400 to-emerald-600'
								: 'bg-neutral-300 dark:bg-neutral-600'}"
						></div>

						<div class="flex-1 min-w-0">
							{#if href}
								<a
									{href}
									class="font-semibold text-neutral-900 dark:text-white text-base line-clamp-1 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors"
								>
									{displayName(alert)}
								</a>
							{:else}
								<h4 class="font-semibold text-neutral-900 dark:text-white text-base line-clamp-1">
									{displayName(alert)}
								</h4>
							{/if}
							<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
								{summary(alert)} &bull; Created {formatDate(alert.createdAt)}
							</p>
							<div class="flex flex-wrap gap-2 mt-2">
								<span
									class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium
									bg-ocean-50 dark:bg-ocean-950/50 text-ocean-700 dark:text-ocean-300"
								>
									<Anchor class="w-3 h-3" />
									{alert.kindLabel}
								</span>
								{#if alert.matchCount > 0}
									<span
										class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium
										bg-emerald-50 dark:bg-emerald-950/50 text-emerald-700 dark:text-emerald-300"
									>
										{alert.matchCount} match{alert.matchCount === 1 ? '' : 'es'}
									</span>
								{/if}
							</div>
						</div>

						<div class="flex items-center gap-3 flex-shrink-0">
							<button type="button"
								onclick={() => onToggleAlertActive(alert.id, active)}
								class="p-2 rounded-lg transition-all duration-200 hover:scale-110 active:scale-[0.95]
								{active
									? 'text-emerald-500 hover:text-emerald-600 hover:bg-emerald-50 dark:hover:bg-emerald-950/30'
									: 'text-neutral-400 hover:text-neutral-600 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
								aria-label={active ? 'Pause alert' : 'Resume alert'}
								title={active ? 'Click to pause' : 'Click to resume'}
							>
								{#if active}
									<ToggleRight class="w-6 h-6" />
								{:else}
									<ToggleLeft class="w-6 h-6" />
								{/if}
							</button>

							<button type="button"
								onclick={() => onDeletePriceAlert(alert.id)}
								class="p-2 rounded-lg text-neutral-400 hover:text-red-500
								hover:bg-red-50 dark:hover:bg-red-950/30
								transition-all duration-200 hover:scale-110 active:scale-[0.97]"
								aria-label="Delete alert"
							>
								<Trash2 class="w-4 h-4" />
							</button>
						</div>
					</div>
				{/each}
			</div>
		{:else}
			<div
				class="group/empty relative flex flex-col items-center justify-center min-h-[300px] p-12
				bg-gradient-to-br from-emerald-100 via-emerald-50 to-aqua-100
				dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
				rounded-2xl overflow-hidden cursor-default"
			>
				<div
					class="absolute -top-24 -right-24 w-64 h-64
					bg-gradient-to-br from-emerald-200/30 to-transparent dark:from-emerald-800/10 rounded-full blur-3xl pointer-events-none"
				></div>
				<div
					class="absolute -bottom-24 -left-24 w-64 h-64
					bg-gradient-to-br from-aqua-200/30 to-transparent dark:from-aqua-800/10 rounded-full blur-3xl pointer-events-none"
				></div>

				<div class="relative mb-8">
					<div
						class="w-24 h-24 rounded-3xl bg-gradient-to-br from-emerald-400 to-aqua-500
						flex items-center justify-center shadow-ocean-lg
						group-hover/empty:scale-110 group-hover/empty:rotate-3 transition-all duration-300 group-hover/empty:shadow-2xl"
					>
						<Bell class="w-12 h-12 text-white" />
					</div>
				</div>

				<h4 class="text-2xl font-bold text-neutral-800 dark:text-neutral-100 mb-3 relative z-10">
					No alerts yet
				</h4>
				<p
					class="text-base text-neutral-600 dark:text-neutral-400 mb-8 max-w-sm text-center leading-relaxed relative z-10"
				>
					Watch a boat to get notified when its price drops or its listing changes.
				</p>
				<Button
					onclick={onCreateAlert}
					class="bg-gradient-to-r from-emerald-600 to-aqua-600 hover:from-emerald-500 hover:to-aqua-500
					text-white px-8 py-3 text-base font-semibold rounded-xl
					shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10"
				>
					Browse Boats
				</Button>
			</div>
		{/if}
	</div>
</div>

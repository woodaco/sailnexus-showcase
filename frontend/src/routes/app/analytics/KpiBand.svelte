<script lang="ts">
	import { onMount } from 'svelte';
	import { Anchor, Sparkles, BellRing, TrendingUp } from '@lucide/svelte';
	import { goto } from '$app/navigation';
	import { kpiStore } from '$lib/stores/analytics/kpiStore.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import KpiCard from '$lib/components/analytics/KpiCard.svelte';

	interface Props {
		onSelectTab?: (tab: 'pulse' | 'market' | 'deals' | 'near-me') => void;
	}

	const { onSelectTab }: Props = $props();

	const kpis = $derived(kpiStore.kpis);
	const loading = $derived(kpiStore.loading);

	onMount(() => {
		void kpiStore.load();
	});

	function fmtCount(n: number): string {
		return n.toLocaleString();
	}

	function makeAttribution(source: string) {
		return kpis
			? {
					source,
					computedAt: kpis.computedAt
				}
			: null;
	}
</script>

<div data-testid="analytics-kpi-cards" class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
	<!-- Watchlist Value -->
	<KpiCard
		title="Watchlist Value"
		value={kpis ? formatPriceCompact(kpis.watchlist.currentTotalValue) : '$0'}
		subtitle={kpis
			? `${fmtCount(kpis.watchlist.count)} watched ${kpis.watchlist.count === 1 ? 'boat' : 'boats'}`
			: 'No favorites yet'}
		delta={kpis?.watchlist.deltaPercent ?? null}
		deltaLabel="vs 30d ago"
		icon={Anchor}
		accent="ocean"
		{loading}
		attribution={makeAttribution('UserFavorites + PriceHistories (30d anchor)')}
		onclick={() => onSelectTab?.('pulse')}
	/>

	<!-- Best Deal — when no listing has been DealScored yet, the backend
	     returns a fallback pick (lowest $/ft) with dealScore = 0. Surface
	     that distinction in the badge so we don't claim a "0 score" deal. -->
	<KpiCard
		title="Best Deal Right Now"
		value={kpis?.bestDeal ? formatPriceCompact(kpis.bestDeal.price) : '—'}
		subtitle={kpis?.bestDeal
			? `${kpis.bestDeal.make ?? ''} ${kpis.bestDeal.model ?? ''}`.trim() ||
				(kpis.bestDeal.title ?? '')
			: 'Browse listings to surface deals'}
		badge={kpis?.bestDeal
			? (kpis.bestDeal.dealScore > 0
				? `${Math.round(kpis.bestDeal.dealScore)} score`
				: 'lowest $/ft')
			: null}
		icon={Sparkles}
		accent="amber"
		{loading}
		attribution={makeAttribution('BoatListings.DealScore (or $/ft fallback)')}
		onclick={() => {
			if (kpis?.bestDeal) {
				void goto(`/app/boat-listings/${kpis.bestDeal.boatListingId}`);
			} else {
				onSelectTab?.('deals');
			}
		}}
	/>

	<!-- Alerts This Week -->
	<KpiCard
		title="Alerts This Week"
		value={kpis ? fmtCount(kpis.alerts.matchesThisWeek) : '0'}
		subtitle={kpis
			? `${kpis.alerts.activeSubscriptions} active ${kpis.alerts.activeSubscriptions === 1 ? 'subscription' : 'subscriptions'}`
			: 'Set up your first alert'}
		icon={BellRing}
		accent="purple"
		{loading}
		attribution={makeAttribution('NotificationEvents (last 7 days, root-only)')}
		onclick={() => goto('/app/alerts')}
	/>

	<!-- Market Direction -->
	<KpiCard
		title="My Market Direction"
		value={kpis?.marketDirection.thirtyDayPercent != null
			? `${kpis.marketDirection.thirtyDayPercent > 0 ? '+' : ''}${kpis.marketDirection.thirtyDayPercent.toFixed(1)}%`
			: 'Tracking'}
		subtitle={kpis?.marketDirection.sampleSize
			? `${kpis.marketDirection.segmentLabel} • ${fmtCount(kpis.marketDirection.sampleSize)} price points`
			: kpis?.marketDirection.segmentLabel
				? `${kpis.marketDirection.segmentLabel} — need more price history to compute a 30d move`
				: 'Save a search to track a segment'}
		delta={kpis?.marketDirection.thirtyDayPercent ?? null}
		deltaLabel="30d"
		icon={TrendingUp}
		accent="green"
		{loading}
		attribution={makeAttribution('PriceHistories (median, 30d half-window split)')}
		onclick={() => onSelectTab?.('market')}
	/>
</div>

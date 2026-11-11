<script lang="ts">
	import { onMount } from 'svelte';
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import RejectionsTab, { type RejectionInsightsData } from '../sections/RejectionsTab.svelte';

	let selectedDomain = $state<string | null>(null);

	const insights = $derived<RejectionInsightsData | null>(
		mapInsights(adaptiveLearningStore.rejectionInsights)
	);
	const loading = $derived(adaptiveLearningStore.loading);

	function mapInsights(raw: unknown): RejectionInsightsData | null {
		if (!raw || typeof raw !== 'object') return emptyInsights();
		const data = raw as Record<string, unknown>;
		return {
			totalRejectionsProcessed: (data.totalRejectionsProcessed as number) || 0,
			rejectionPatterns:
				(data.rejectionPatterns as Record<string, Record<string, number>>) || {},
			domainAccuracyTrends: (data.domainAccuracyTrends as Record<string, number>) || {},
			topFailureReasons:
				(data.topFailureReasons as Array<{ category: string; count: number }>) || [],
			recentAdaptations:
				(data.recentAdaptations as Array<{
					domain: string;
					category: string;
					patternCount: number;
					problematicFields: string[];
					recommendation: string;
					timestamp: string;
				}>) || [],
			learningMetrics: (data.learningMetrics as Record<string, number>) || {}
		};
	}

	function emptyInsights(): RejectionInsightsData {
		return {
			totalRejectionsProcessed: 0,
			rejectionPatterns: {},
			domainAccuracyTrends: {},
			topFailureReasons: [],
			recentAdaptations: [],
			learningMetrics: {}
		};
	}

	async function refresh(): Promise<void> {
		await adaptiveLearningStore.loadRejectionInsights();
	}

	onMount(refresh);
</script>

<RejectionsTab
	{insights}
	{loading}
	{selectedDomain}
	onSelectDomain={(d) => (selectedDomain = d)}
	onRefresh={refresh}
/>

<script lang="ts">
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import ConfigNavigation from '$lib/components/ui/config-navigation.svelte';
	import ConfigNavigationMobile from '$lib/components/ui/config-navigation-mobile.svelte';
	import {
		ClusteringConfigPanel,
		MarketIntelligenceConfigPanel,
		RecommendationTuningPanel
	} from '$lib/components/semantic/admin';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Network, TrendingUp, Target, RefreshCw, Sparkles } from '@lucide/svelte';

	const sections = [
		{ id: 'clustering', title: 'Clustering', number: 1, color: 'emerald' as const, icon: Network },
		{ id: 'market-intelligence', title: 'Market Intelligence', number: 2, color: 'purple' as const, icon: TrendingUp },
		{ id: 'recommendations', title: 'Recommendations', number: 3, color: 'amber' as const, icon: Target }
	];

	let loading = $state(false);

	onMount(async () => {
		await loadConfiguration();
	});

	async function loadConfiguration() {
		loading = true;
		await semanticStore.loadConfiguration();
		loading = false;
	}

	async function refreshConfig() {
		await loadConfiguration();
		notifications.add({
			title: 'Refreshed',
			message: 'Configuration reloaded',
			type: 'success'
		});
	}
</script>

<div class="mb-4 flex flex-wrap items-center justify-end gap-2">
	<Button variant="outline" size="sm" onclick={refreshConfig} disabled={loading}>
		<RefreshCw class="w-4 h-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
		<span class="hidden sm:inline">Refresh</span>
	</Button>
	<Button variant="outline" size="sm" href="/admin/semantic-health">
		<Sparkles class="w-4 h-4 sm:mr-2" />
		<span class="hidden sm:inline">Semantic operations</span>
	</Button>
</div>

<ConfigNavigationMobile {sections} />

<div class="xl:grid xl:grid-cols-[1fr_14rem] xl:gap-6">
	<div class="grid gap-6">
		{#if loading && !semanticStore.configuration}
			<div class="text-center py-12 text-muted-foreground">Loading configuration...</div>
		{:else}
			<ConfigSection
				id="clustering"
				title="Clustering Configuration"
				description="Configure the semantic clustering algorithm and parameters"
				number={1}
				color="emerald"
				icon={Network}
			>
				<ClusteringConfigPanel />
			</ConfigSection>

			<ConfigSection
				id="market-intelligence"
				title="Market Intelligence"
				description="Configure market analysis scope and forecasting settings"
				number={2}
				color="purple"
				icon={TrendingUp}
			>
				<MarketIntelligenceConfigPanel />
			</ConfigSection>

			<ConfigSection
				id="recommendations"
				title="Recommendation Settings"
				description="Adjust recommendation weights and personalization"
				number={3}
				color="amber"
				icon={Target}
			>
				<RecommendationTuningPanel />
			</ConfigSection>
		{/if}
	</div>

	<div class="hidden xl:block">
		<ConfigNavigation {sections} />
	</div>
</div>

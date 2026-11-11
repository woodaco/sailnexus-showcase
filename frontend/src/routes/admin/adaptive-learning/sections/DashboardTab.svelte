<script lang="ts">
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { AdminSection, AdminEmpty, AdminStatCard, AdminBadge } from '$lib/components/admin/shell';

	interface Props {
		store: typeof adaptiveLearningStore;
	}

	const { store }: Props = $props();

	const events = $derived(store.recentEvents ?? []);

	function impactTone(impact: string): 'success' | 'warning' | 'danger' | 'neutral' {
		switch (impact) {
			case 'high':
				return 'danger';
			case 'medium':
				return 'warning';
			case 'low':
				return 'success';
			default:
				return 'neutral';
		}
	}
</script>

<div class="flex flex-col gap-6">
	<AdminSection testid="dashboard-system-stats" title="System statistics" description="Pulled live from /learning/statistics; updates when the optimizer or any rule lifecycle event fires.">
		<div class="grid grid-cols-2 gap-3 md:grid-cols-4">
			<AdminStatCard
				label="Total events"
				value={(store.learningEvents?.length ?? 0).toLocaleString()}
				testid="dashboard-stat-events"
			/>
			<AdminStatCard
				label="Active rules"
				value={(store.systemStats?.activeRules ?? 0).toLocaleString()}
				sub={store.systemStats
					? `${store.systemStats.totalRules.toLocaleString()} total`
					: undefined}
				testid="dashboard-stat-rules"
			/>
			<AdminStatCard
				label="Performance"
				value={`${((store.systemStats?.performanceScore ?? 0) * 100).toFixed(1)}%`}
				tone={(store.systemStats?.performanceScore ?? 0) > 0.8 ? 'good' : 'neutral'}
				testid="dashboard-stat-performance"
			/>
			<AdminStatCard
				label="Applications"
				value={(store.systemStats?.totalApplications ?? 0).toLocaleString()}
				sub={store.systemStats
					? `${(store.systemStats.recentApplications ?? 0).toLocaleString()} recent`
					: undefined}
				testid="dashboard-stat-applications"
			/>
		</div>
	</AdminSection>

	<AdminSection title="Recent learning events" description="The last 5 events the optimizer + extraction pipeline emitted.">
		{#if events.length === 0}
			<AdminEmpty
				title="No recent events"
				description="Events appear here as Python's adaptive_learner publishes rule_proposed / rule_applied envelopes."
			/>
		{:else}
			<ul class="flex flex-col gap-2">
				{#each events.slice(0, 5) as event (event.id)}
					<li class="rounded-md border border-cyan-400/10 bg-slate-900/40 p-3">
						<div class="flex items-center justify-between gap-2">
							<AdminBadge tone="info" uppercase>{event.eventType}</AdminBadge>
							<AdminBadge tone={impactTone(event.impact)} uppercase>{event.impact}</AdminBadge>
						</div>
						<p class="mt-2 text-sm text-cyan-100">{event.description}</p>
						<p class="mt-1 font-mono text-[11px] text-cyan-300/60">
							{new Date(event.timestamp).toLocaleString()}
						</p>
					</li>
				{/each}
			</ul>
		{/if}
	</AdminSection>
</div>

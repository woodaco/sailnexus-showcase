<script lang="ts">
	import type { LearningEvent } from '$lib/stores/adaptiveLearningStore.svelte';
	import { AdminSection, AdminEmpty, AdminBadge } from '$lib/components/admin/shell';

	interface Props {
		events: LearningEvent[];
		eventTypeFilter: string;
		impactFilter: string;
		onEventTypeFilterChange: (v: string) => void;
		onImpactFilterChange: (v: string) => void;
	}

	const {
		events,
		eventTypeFilter,
		impactFilter,
		onEventTypeFilterChange,
		onImpactFilterChange
	}: Props = $props();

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

	function markerColor(impact: string): string {
		switch (impact) {
			case 'high':
				return 'bg-red-400';
			case 'medium':
				return 'bg-amber-400';
			case 'low':
				return 'bg-emerald-400';
			default:
				return 'bg-slate-400';
		}
	}

	const selectClass =
		'rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none';
</script>

<AdminSection title="Learning events">
	{#snippet actions()}
		<select
			class={selectClass}
			value={eventTypeFilter}
			onchange={(e) => onEventTypeFilterChange((e.currentTarget as HTMLSelectElement).value)}
		>
			<option value="">All event types</option>
			<option value="rule_created">Rule created</option>
			<option value="rule_applied">Rule applied</option>
			<option value="optimization_run">Optimization</option>
		</select>
		<select
			class={selectClass}
			value={impactFilter}
			onchange={(e) => onImpactFilterChange((e.currentTarget as HTMLSelectElement).value)}
		>
			<option value="">All impact levels</option>
			<option value="high">High</option>
			<option value="medium">Medium</option>
			<option value="low">Low</option>
		</select>
	{/snippet}

	{#if events.length === 0}
		<AdminEmpty
			title={eventTypeFilter || impactFilter ? 'No matching events' : 'No learning events yet'}
			description={eventTypeFilter || impactFilter
				? 'Clear the filters above to see all events.'
				: 'Events appear here as Python\'s extraction pipeline publishes rule_proposed / rule_applied envelopes.'}
		/>
	{:else}
		<ol class="relative ml-3 border-l-2 border-cyan-400/15">
			{#each events as event (event.id)}
				<li class="relative mb-4 pl-4">
					<span
						class="absolute -left-[7px] top-1.5 h-3 w-3 rounded-full border-2 border-slate-950 {markerColor(event.impact)}"
					></span>
					<div class="flex flex-wrap items-baseline gap-2">
						<AdminBadge tone="info" uppercase>{event.eventType}</AdminBadge>
						<AdminBadge tone={impactTone(event.impact)} uppercase>{event.impact}</AdminBadge>
						<span class="font-mono text-[11px] text-cyan-300/60">
							{new Date(event.timestamp).toLocaleString()}
						</span>
					</div>
					<p class="mt-1 text-sm text-cyan-100">{event.description}</p>
					{#if event.ruleName}
						<p class="mt-1 text-xs text-cyan-300/80">Rule: <span class="font-mono">{event.ruleName}</span></p>
					{/if}
					{#if Object.keys(event.metrics).length > 0}
						<div class="mt-1 flex flex-wrap gap-1">
							{#each Object.entries(event.metrics) as [key, value]}
								<span class="rounded bg-slate-900/60 px-1.5 py-0.5 font-mono text-[10px] text-cyan-300/70">
									{key}: {value}
								</span>
							{/each}
						</div>
					{/if}
				</li>
			{/each}
		</ol>
	{/if}
</AdminSection>

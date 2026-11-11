<script lang="ts">
	import { AlertTriangle, CheckCircle, Database, Server, XCircle, Zap } from '@lucide/svelte';
	import { getStatusBg, getStatusColor, type SystemMetrics } from './types';

	interface Props {
		systemMetrics: SystemMetrics | null;
	}

	let { systemMetrics }: Props = $props();
</script>

<div class="bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-6" data-testid="services-panel">
	<h2 class="text-lg font-semibold text-gray-900 dark:text-white mb-6 flex items-center gap-2">
		<Server class="w-5 h-5 text-blue-400" />
		Service Status
	</h2>
	{#if systemMetrics?.components}
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
			{#each Object.entries(systemMetrics.components) as [name, component]}
				{@const comp = component as { status: string; details?: string; responseTime?: number; activeRuns?: number }}
				<div class={`rounded-xl border p-5 ${getStatusBg(comp.status)}`} data-testid="service-card-{name}">
					<div class="flex items-start justify-between mb-3">
						<div class="flex items-center gap-2">
							{#if name === 'database'}
								<Database class="w-5 h-5 text-blue-400" />
							{:else if name === 'scrapers'}
								<Server class="w-5 h-5 text-purple-400" />
							{:else if name === 'apiServer'}
								<Zap class="w-5 h-5 text-yellow-400" />
							{:else}
								<Server class="w-5 h-5 text-gray-400" />
							{/if}
							<span class="text-gray-900 dark:text-white font-medium capitalize">{name.replace(/([A-Z])/g, ' $1').replace(/^./, s => s.toUpperCase()).trim()}</span>
						</div>
						<div class={`flex items-center gap-1 ${getStatusColor(comp.status)}`} data-testid="service-status-{name}">
							{#if comp.status?.toLowerCase() === 'healthy' || comp.status?.toLowerCase() === 'online'}
								<CheckCircle class="w-4 h-4" />
							{:else if comp.status?.toLowerCase() === 'error' || comp.status?.toLowerCase() === 'offline'}
								<XCircle class="w-4 h-4" />
							{:else}
								<AlertTriangle class="w-4 h-4" />
							{/if}
							<span class="text-sm font-medium">{comp.status?.toUpperCase() || 'UNKNOWN'}</span>
						</div>
					</div>
					<p class="text-sm text-gray-500 dark:text-gray-400 mb-2">{comp.details || 'No details available'}</p>
					{#if comp.responseTime}
						<p class="text-xs text-gray-500">Response time: {comp.responseTime}ms</p>
					{/if}
					{#if comp.activeRuns !== undefined}
						<p class="text-xs text-gray-500">Active runs: {comp.activeRuns}</p>
					{/if}
				</div>
			{/each}
		</div>
	{:else}
		<div class="text-center py-12 text-gray-500">
			<Server class="w-12 h-12 mx-auto mb-3 text-gray-600" />
			<p>No service data available</p>
		</div>
	{/if}
</div>

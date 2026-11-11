<script lang="ts">
	import { AlertTriangle, Bell, CheckCircle, X, XCircle } from '@lucide/svelte';
	import type { SystemAlert } from './types';

	interface Props {
		alerts: SystemAlert[];
		onClearAll: () => void;
		onDismiss: (id: string) => void;
	}

	let { alerts, onClearAll, onDismiss }: Props = $props();
</script>

<div class="bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-6" data-testid="error-list">
	<div class="flex items-center justify-between mb-6">
		<h2 class="text-lg font-semibold text-gray-900 dark:text-white flex items-center gap-2">
			<Bell class="w-5 h-5 text-yellow-400" />
			System Alerts
		</h2>
		{#if alerts.length > 0}
			<button type="button"
				onclick={onClearAll}
				class="text-sm text-gray-500 dark:text-gray-400 hover:text-gray-900 dark:hover:text-white transition-colors"
			>
				Clear All
			</button>
		{/if}
	</div>

	{#if alerts.length > 0}
		<div class="space-y-3">
			{#each alerts as alert (alert.id)}
				<div class={`flex items-start justify-between p-4 rounded-xl ${
					alert.severity === 'critical' ? 'bg-red-500/20 border border-red-500/30' :
					alert.severity === 'warning' ? 'bg-yellow-500/20 border border-yellow-500/30' :
					'bg-blue-500/20 border border-blue-500/30'
				}`}>
					<div class="flex items-start gap-3">
						{#if alert.severity === 'critical'}
							<XCircle class="w-5 h-5 text-red-400 flex-shrink-0 mt-0.5" />
						{:else if alert.severity === 'warning'}
							<AlertTriangle class="w-5 h-5 text-yellow-400 flex-shrink-0 mt-0.5" />
						{:else}
							<Bell class="w-5 h-5 text-blue-400 flex-shrink-0 mt-0.5" />
						{/if}
						<div>
							<p class="text-gray-900 dark:text-white">{alert.message}</p>
							<p class="text-xs text-gray-500 dark:text-gray-400 mt-1">{new Date(alert.timestamp).toLocaleString()}</p>
						</div>
					</div>
					<button type="button" onclick={() => onDismiss(alert.id)} class="text-gray-500 dark:text-gray-400 hover:text-gray-900 dark:hover:text-white p-1">
						<X class="w-4 h-4" />
					</button>
				</div>
			{/each}
		</div>
	{:else}
		<div class="text-center py-12 text-gray-500">
			<CheckCircle class="w-12 h-12 mx-auto mb-3 text-green-600" />
			<p class="text-lg font-medium text-gray-500 dark:text-gray-400">All Clear</p>
			<p class="text-sm mt-1">No alerts to display. All systems operating normally.</p>
		</div>
	{/if}
</div>

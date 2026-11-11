<script lang="ts">
	import { type SystemHealth, getHealthStatusColor } from './alertTypes';

	interface Props {
		systemHealth: SystemHealth | null;
		onRetry: () => void;
	}

	let { systemHealth, onRetry }: Props = $props();
</script>

{#if systemHealth}
	<div class="space-y-3">
		<div class="p-3 rounded-lg bg-slate-800/40 border border-cyan-400/20">
			<div class="flex items-center justify-between mb-2">
				<span class="text-sm font-medium text-cyan-300">Overall Status</span>
				<span class="text-sm font-bold {getHealthStatusColor(systemHealth.status)}"
					>{systemHealth.status}</span
				>
			</div>
			<div class="text-xs text-cyan-300/50">
				Last checked: {new Date(systemHealth.timestamp).toLocaleTimeString()}
			</div>
		</div>

		{#each systemHealth.components as component}
			<div
				class="p-3 rounded-lg bg-slate-800/30 border border-slate-600/30 hover:border-cyan-400/30 transition-colors"
			>
				<div class="flex items-center justify-between">
					<div class="flex items-center gap-2">
						<div
							class="w-2 h-2 rounded-full {component.status === 'Healthy'
								? 'bg-emerald-400'
								: component.status === 'Warning'
									? 'bg-yellow-400 animate-pulse'
									: 'bg-red-400 animate-pulse'}"
						></div>
						<span class="text-sm font-medium text-cyan-100">{component.name}</span>
					</div>
					<span class="text-sm font-bold {getHealthStatusColor(component.status)}"
						>{component.status}</span
					>
				</div>
				{#if component.message}
					<p class="text-xs text-cyan-300/60 mt-1 ml-4">{component.message}</p>
				{/if}
				{#if component.responseTime}
					<p class="text-xs text-cyan-300/40 mt-1 ml-4">Response: {component.responseTime}ms</p>
				{/if}
			</div>
		{/each}

		{#if systemHealth.components.length === 0}
			<div class="text-center py-4 text-cyan-300/50 text-sm">No health components reported</div>
		{/if}
	</div>
{:else}
	<div class="text-center py-8">
		<div
			class="w-12 h-12 mx-auto mb-3 bg-slate-700/50 rounded-full flex items-center justify-center"
		>
			<svg class="w-6 h-6 text-slate-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path
					stroke-linecap="round"
					stroke-linejoin="round"
					stroke-width="2"
					d="M9.75 17L9 20l-1 1h8l-1-1-.75-3M3 13h18M5 17h14a2 2 0 002-2V5a2 2 0 00-2-2H5a2 2 0 00-2 2v10a2 2 0 002 2z"
				/>
			</svg>
		</div>
		<p class="text-slate-400 text-sm">Unable to load system health</p>
		<button type="button" onclick={onRetry} class="mt-2 text-xs text-cyan-400 hover:text-cyan-300"
			>Retry</button
		>
	</div>
{/if}

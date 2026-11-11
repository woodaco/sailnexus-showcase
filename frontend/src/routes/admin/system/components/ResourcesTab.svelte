<script lang="ts">
	import { Activity, Clock, Cpu, HardDrive, MemoryStick, Server, Wifi, Zap } from '@lucide/svelte';
	import {
		formatUptime,
		getResourceColor,
		getResourceTextColor,
		type SystemMetrics
	} from './types';

	interface Props {
		systemMetrics: SystemMetrics | null;
	}

	let { systemMetrics }: Props = $props();
</script>

<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
	<!-- Resource Gauges -->
	<div class="bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-6">
		<h2 class="text-lg font-semibold text-gray-900 dark:text-white mb-6 flex items-center gap-2">
			<Cpu class="w-5 h-5 text-blue-400" />
			System Resources
		</h2>
		{#if systemMetrics}
			<div class="space-y-6">
				<!-- CPU -->
				<div data-testid="cpu-usage">
					<div class="flex justify-between items-center mb-2">
						<div class="flex items-center gap-2">
							<Cpu class="w-4 h-4 text-blue-400" />
							<span class="text-gray-600 dark:text-gray-300">CPU Usage</span>
						</div>
						<span class={`text-lg font-bold ${getResourceTextColor(systemMetrics.systemResources?.cpuPercent || 0)}`}>
							{systemMetrics.systemResources?.cpuPercent?.toFixed(1) || 0}%
						</span>
					</div>
					<div class="h-3 bg-gray-200 dark:bg-slate-700 rounded-full overflow-hidden">
						<div
							class={`h-full transition-all duration-500 ${getResourceColor(systemMetrics.systemResources?.cpuPercent || 0)}`}
							style="width: {Math.min(systemMetrics.systemResources?.cpuPercent || 0, 100)}%"
						></div>
					</div>
				</div>

				<!-- Memory -->
				<div data-testid="memory-usage">
					<div class="flex justify-between items-center mb-2">
						<div class="flex items-center gap-2">
							<MemoryStick class="w-4 h-4 text-purple-400" />
							<span class="text-gray-600 dark:text-gray-300">Memory Usage</span>
						</div>
						<span class={`text-lg font-bold ${getResourceTextColor(systemMetrics.systemResources?.memoryPercent || 0)}`}>
							{systemMetrics.systemResources?.memoryPercent?.toFixed(1) || 0}%
						</span>
					</div>
					<div class="h-3 bg-gray-200 dark:bg-slate-700 rounded-full overflow-hidden">
						<div
							class={`h-full transition-all duration-500 ${getResourceColor(systemMetrics.systemResources?.memoryPercent || 0)}`}
							style="width: {Math.min(systemMetrics.systemResources?.memoryPercent || 0, 100)}%"
						></div>
					</div>
				</div>

				<!-- Disk -->
				<div>
					<div class="flex justify-between items-center mb-2">
						<div class="flex items-center gap-2">
							<HardDrive class="w-4 h-4 text-green-400" />
							<span class="text-gray-600 dark:text-gray-300">Disk Usage</span>
						</div>
						<span class={`text-lg font-bold ${getResourceTextColor(systemMetrics.systemResources?.diskPercent || 0)}`}>
							{systemMetrics.systemResources?.diskPercent?.toFixed(1) || 0}%
						</span>
					</div>
					<div class="h-3 bg-gray-200 dark:bg-slate-700 rounded-full overflow-hidden">
						<div
							class={`h-full transition-all duration-500 ${getResourceColor(systemMetrics.systemResources?.diskPercent || 0)}`}
							style="width: {Math.min(systemMetrics.systemResources?.diskPercent || 0, 100)}%"
						></div>
					</div>
				</div>
			</div>
		{:else}
			<div class="text-center py-8 text-gray-500">
				<Cpu class="w-12 h-12 mx-auto mb-3 text-gray-600" />
				<p>No resource data available</p>
			</div>
		{/if}
	</div>

	<!-- System Info -->
	<div class="bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-6">
		<h2 class="text-lg font-semibold text-gray-900 dark:text-white mb-6 flex items-center gap-2">
			<Activity class="w-5 h-5 text-green-400" />
			System Info
		</h2>
		{#if systemMetrics}
			<div class="grid grid-cols-2 gap-4">
				<div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
					<div class="flex items-center gap-2 mb-2">
						<Clock class="w-4 h-4 text-blue-400" />
						<span class="text-sm text-gray-500 dark:text-gray-400">Uptime</span>
					</div>
					<p class="text-xl font-bold text-gray-900 dark:text-white">{formatUptime(systemMetrics.systemResources?.uptimeSeconds || 0)}</p>
				</div>
				<div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
					<div class="flex items-center gap-2 mb-2">
						<Wifi class="w-4 h-4 text-purple-400" />
						<span class="text-sm text-gray-500 dark:text-gray-400">Connections</span>
					</div>
					<p class="text-xl font-bold text-gray-900 dark:text-white" data-testid="session-count">{systemMetrics.systemResources?.networkConnections || 0}</p>
				</div>
				<div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
					<div class="flex items-center gap-2 mb-2">
						<Zap class="w-4 h-4 text-yellow-400" />
						<span class="text-sm text-gray-500 dark:text-gray-400">Version</span>
					</div>
					<p class="text-xl font-bold text-gray-900 dark:text-white">{systemMetrics.version || 'N/A'}</p>
				</div>
				<div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
					<div class="flex items-center gap-2 mb-2">
						<Server class="w-4 h-4 text-green-400" />
						<span class="text-sm text-gray-500 dark:text-gray-400">Service</span>
					</div>
					<p class="text-xl font-bold text-gray-900 dark:text-white truncate">{systemMetrics.service || 'Python API'}</p>
				</div>
			</div>
		{:else}
			<div class="text-center py-8 text-gray-500">
				<Activity class="w-12 h-12 mx-auto mb-3 text-gray-600" />
				<p>No system info available</p>
			</div>
		{/if}
	</div>
</div>

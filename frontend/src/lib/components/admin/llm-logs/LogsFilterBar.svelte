<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Filter } from '@lucide/svelte';
	import type { LlmRequestLogQueryParams } from '$lib/types/llmRequestLog';
	import type { LlmServer } from '$lib/types/llmServer';

	interface Props {
		filters: LlmRequestLogQueryParams;
		servers: LlmServer[];
		models: string[];
		operationTypes: string[];
		cyberTheme?: boolean;
		onApply: () => void;
		onClear: () => void;
	}

	let {
		filters = $bindable(),
		servers,
		models,
		operationTypes,
		cyberTheme = false,
		onApply,
		onClear
	}: Props = $props();
</script>

{#if cyberTheme}
	<div class="cyber-card p-6 data-stream relative overflow-hidden group">
		<div class="absolute inset-0 bg-gradient-to-br from-indigo-500/8 via-purple-500/5 to-cyan-500/8 group-hover:from-indigo-500/15 group-hover:via-purple-500/10 group-hover:to-cyan-500/15 transition-all duration-500"></div>
		<div class="relative">
			<div class="flex items-center mb-6">
				<Filter class="w-6 h-6 text-indigo-400 mr-3 animate-pulse" />
				<h3 class="holographic-text text-lg font-semibold">Filter Options</h3>
				<div class="ml-auto flex items-center space-x-2">
					<div class="w-2 h-2 bg-indigo-400 rounded-full animate-ping"></div>
					<span class="text-xs text-indigo-300/70 font-mono">Active</span>
				</div>
			</div>

			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-4">
				<div>
					<label for="server-filter-cyber" class="block text-sm font-medium text-cyan-300/90 mb-2">Server</label>
					<select id="server-filter-cyber" class="cyber-select w-full" bind:value={filters.serverId} onchange={onApply}>
						<option value={undefined}>All Servers</option>
						{#each servers as server}
							<option value={server.id}>{server.name}</option>
						{/each}
					</select>
				</div>
				<div>
					<label for="model-filter-cyber" class="block text-sm font-medium text-purple-300/90 mb-2">Model</label>
					<select id="model-filter-cyber" class="cyber-select w-full" bind:value={filters.model} onchange={onApply}>
						<option value={undefined}>All Models</option>
						{#each models as model}
							<option value={model}>{model}</option>
						{/each}
					</select>
				</div>
				<div>
					<label for="operation-filter-cyber" class="block text-sm font-medium text-emerald-300/90 mb-2">Operation Type</label>
					<select id="operation-filter-cyber" class="cyber-select w-full" bind:value={filters.operationType} onchange={onApply}>
						<option value={undefined}>All Operations</option>
						{#each operationTypes as opType}
							<option value={opType}>{opType}</option>
						{/each}
					</select>
				</div>
				<div>
					<label for="status-filter-cyber" class="block text-sm font-medium text-amber-300/90 mb-2">Status</label>
					<select id="status-filter-cyber" class="cyber-select w-full" bind:value={filters.success} onchange={onApply}>
						<option value={undefined}>All</option>
						<option value={true}>Success</option>
						<option value={false}>Failed</option>
					</select>
				</div>
				<div>
					<label for="start-date-cyber" class="block text-sm font-medium text-red-300/90 mb-2">Start Date</label>
					<input id="start-date-cyber" type="date" class="cyber-input w-full" bind:value={filters.startDate} onchange={onApply} />
				</div>
				<div>
					<label for="end-date-cyber" class="block text-sm font-medium text-indigo-300/90 mb-2">End Date</label>
					<input id="end-date-cyber" type="date" class="cyber-input w-full" bind:value={filters.endDate} onchange={onApply} />
				</div>
			</div>

			<div class="flex justify-end mt-4">
				<button
					type="button"
					onclick={onClear}
					class="px-4 py-2 bg-gradient-to-r from-slate-600/80 to-slate-700/80 hover:from-slate-500/80 hover:to-slate-600/80 border border-slate-400/30 rounded-lg text-slate-200 font-medium transition-all duration-300"
				>
					Clear Filters
				</button>
			</div>
		</div>
	</div>
{:else}
	<Card>
		<CardHeader class="pb-4">
			<CardTitle class="text-lg flex items-center gap-2">
				<Filter class="h-5 w-5" />
				Filters
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="grid grid-cols-6 gap-4">
				<div class="space-y-2">
					<Label for="server-filter">Server</Label>
					<select id="server-filter" class="w-full h-10 px-3 rounded-md border border-input bg-background text-sm" bind:value={filters.serverId} onchange={onApply}>
						<option value={undefined}>All Servers</option>
						{#each servers as server}
							<option value={server.id}>{server.name}</option>
						{/each}
					</select>
				</div>
				<div class="space-y-2">
					<Label for="model-filter">Model</Label>
					<select id="model-filter" class="w-full h-10 px-3 rounded-md border border-input bg-background text-sm" bind:value={filters.model} onchange={onApply}>
						<option value={undefined}>All Models</option>
						{#each models as model}
							<option value={model}>{model}</option>
						{/each}
					</select>
				</div>
				<div class="space-y-2">
					<Label for="operation-filter">Operation Type</Label>
					<select id="operation-filter" class="w-full h-10 px-3 rounded-md border border-input bg-background text-sm" bind:value={filters.operationType} onchange={onApply}>
						<option value={undefined}>All Operations</option>
						{#each operationTypes as opType}
							<option value={opType}>{opType}</option>
						{/each}
					</select>
				</div>
				<div class="space-y-2">
					<Label for="status-filter">Status</Label>
					<select id="status-filter" class="w-full h-10 px-3 rounded-md border border-input bg-background text-sm" bind:value={filters.success} onchange={onApply}>
						<option value={undefined}>All</option>
						<option value={true}>Success</option>
						<option value={false}>Failed</option>
					</select>
				</div>
				<div class="space-y-2">
					<Label for="start-date">Start Date</Label>
					<Input id="start-date" type="datetime-local" bind:value={filters.startDate} onchange={onApply} />
				</div>
				<div class="space-y-2">
					<Label for="end-date">End Date</Label>
					<Input id="end-date" type="datetime-local" bind:value={filters.endDate} onchange={onApply} />
				</div>
			</div>
			<div class="flex justify-end mt-4">
				<Button variant="outline" onclick={onClear}>Clear Filters</Button>
			</div>
		</CardContent>
	</Card>
{/if}

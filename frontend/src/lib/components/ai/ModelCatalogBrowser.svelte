<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Download, Check, Search } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { CatalogEntry } from '$lib/types/managedLlm';

	let filter = $state('');
	let capabilityFilter = $state<string>('all');

	const filtered = $derived.by(() => {
		let items = managedLlmStore.catalog;
		if (capabilityFilter !== 'all') {
			items = items.filter(e => e.capabilities.toLowerCase().includes(capabilityFilter.toLowerCase()));
		}
		if (filter.trim()) {
			const q = filter.toLowerCase();
			items = items.filter(e =>
				e.displayName.toLowerCase().includes(q) ||
				e.architecture.toLowerCase().includes(q) ||
				e.quantization.toLowerCase().includes(q));
		}
		return items;
	});

	function formatBytes(bytes: number): string {
		if (!bytes) return '0 B';
		const k = 1024;
		const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
		const i = Math.floor(Math.log(bytes) / Math.log(k));
		return `${(bytes / Math.pow(k, i)).toFixed(2)} ${sizes[i]}`;
	}

	async function download(entry: CatalogEntry) {
		await managedLlmStore.downloadFromCatalog(entry.slug);
	}
</script>

<div class="space-y-3">
	<div class="flex gap-2">
		<div class="relative flex-1">
			<Search class="absolute left-2 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
			<Input bind:value={filter} placeholder="Search models…" class="pl-8" />
		</div>
		<select bind:value={capabilityFilter}
			class="flex h-10 rounded-md border border-input bg-background px-3 py-2 text-sm">
			<option value="all">All capabilities</option>
			<option value="TextGeneration">Text Generation</option>
			<option value="Embedding">Embedding</option>
			<option value="Vision">Vision</option>
			<option value="ToolCalling">Tool Calling</option>
		</select>
	</div>

	<div class="grid gap-2 max-h-[65vh] overflow-y-auto pr-1">
		{#each filtered as entry (entry.slug)}
			{@const downloaded = entry.downloadStatus === 'Complete'}
			{@const downloading = entry.downloadStatus === 'Downloading'}
			<div class="border rounded-lg p-3 space-y-1">
				<div class="flex items-start justify-between gap-2">
					<div>
						<div class="font-medium">{entry.displayName}</div>
						<div class="text-xs text-muted-foreground">{entry.architecture} · {entry.quantization} · {formatBytes(entry.sizeBytes)} · {entry.license}</div>
					</div>
					{#if downloaded}
						<Button size="sm" variant="ghost" disabled><Check class="h-4 w-4 mr-1 text-emerald-400" /> Downloaded</Button>
					{:else if downloading}
						<Button size="sm" variant="ghost" disabled>Downloading…</Button>
					{:else}
						<Button size="sm" onclick={() => download(entry)}>
							<Download class="h-4 w-4 mr-1" /> Download
						</Button>
					{/if}
				</div>
				{#if entry.description}
					<p class="text-xs text-muted-foreground">{entry.description}</p>
				{/if}
				<div class="flex gap-1 flex-wrap">
					{#each entry.capabilities.split(', ').filter(c => c && c !== 'Unknown') as cap}
						<Badge variant="outline" class="text-xs">{cap}</Badge>
					{/each}
				</div>
			</div>
		{:else}
			<div class="text-center py-8 text-muted-foreground text-sm">No catalog entries match.</div>
		{/each}
	</div>
</div>

<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { RefreshCw, Radar, PlusCircle } from '@lucide/svelte';
	import type { DiscoveredServer } from '$lib/types/llmServer';

	interface Props {
		open: boolean;
		discoveredServers: DiscoveredServer[];
		selectedDiscoveredServers: Set<string>;
		addingDiscovered: boolean;
		onCancel: () => void;
		onSelectAll: () => void;
		onDeselectAll: () => void;
		onToggle: (url: string) => void;
		onAdd: () => void;
	}

	let {
		open = $bindable(),
		discoveredServers,
		selectedDiscoveredServers,
		addingDiscovered,
		onCancel,
		onSelectAll,
		onDeselectAll,
		onToggle,
		onAdd
	}: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="max-w-2xl">
		<DialogHeader>
			<DialogTitle class="flex items-center gap-2">
				<Radar class="h-5 w-5" />
				Discovered LLM Servers
			</DialogTitle>
			<DialogDescription>Select the servers you want to add to your configuration.</DialogDescription>
		</DialogHeader>
		<div class="py-4">
			{#if discoveredServers.length === 0}
				<p class="text-center text-muted-foreground py-8">No new servers discovered.</p>
			{:else}
				<div class="flex justify-between items-center mb-4">
					<p class="text-sm text-muted-foreground">Found {discoveredServers.length} server(s) not yet configured</p>
					<div class="flex gap-2">
						<Button variant="outline" size="sm" onclick={onSelectAll}>Select All</Button>
						<Button variant="outline" size="sm" onclick={onDeselectAll}>Deselect All</Button>
					</div>
				</div>
				<div class="space-y-3 max-h-[400px] overflow-y-auto">
					{#each discoveredServers as server}
						<div
							class="flex items-start gap-3 p-4 border rounded-lg cursor-pointer hover:bg-muted/50 transition-colors {selectedDiscoveredServers.has(server.url) ? 'border-primary bg-primary/5' : ''}"
							role="button"
							tabindex={0}
							onclick={() => onToggle(server.url)}
							onkeydown={(e) => {
								if (e.key === 'Enter' || e.key === ' ') {
									e.preventDefault();
									onToggle(server.url);
								}
							}}
						>
							<input type="checkbox" checked={selectedDiscoveredServers.has(server.url)} class="mt-1" />
							<div class="flex-1">
								<div class="flex items-center gap-2">
									<span class="font-medium">{server.hostname || server.ip}</span>
									{#if server.serverVersion}
										<Badge variant="outline" class="text-xs">v{server.serverVersion}</Badge>
									{/if}
								</div>
								<p class="text-sm text-muted-foreground font-mono">{server.url}</p>
								{#if server.availableModels && server.availableModels.length > 0}
									<div class="flex flex-wrap gap-1 mt-2">
										{#each server.availableModels as model}
											<Badge variant="secondary" class="text-xs">{model}</Badge>
										{/each}
									</div>
								{/if}
								<p class="text-xs text-muted-foreground mt-1">Response time: {server.responseTimeMs.toFixed(0)}ms</p>
							</div>
						</div>
					{/each}
				</div>
			{/if}
		</div>
		<DialogFooter>
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button onclick={onAdd} disabled={selectedDiscoveredServers.size === 0 || addingDiscovered}>
				{#if addingDiscovered}
					<RefreshCw class="h-4 w-4 mr-2 animate-spin" />
					Adding...
				{:else}
					<PlusCircle class="h-4 w-4 mr-2" />
					Add {selectedDiscoveredServers.size} Server{selectedDiscoveredServers.size !== 1 ? 's' : ''}
				{/if}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>

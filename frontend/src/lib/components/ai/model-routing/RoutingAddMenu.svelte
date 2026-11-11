<script lang="ts">
	import { Cloud, Plus, Server, X } from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import type { LlmServer } from '$lib/types/llmServer';
	import type { LlmProvider } from '$lib/types/llmProvider';
	import type { ModelTypeMeta } from './modelRoutingTypes';
	import { getHealthDot, getHealthIcon } from './modelRoutingHelpers';

	interface Props {
		mt: ModelTypeMeta;
		typeRouteCount: number;
		availServers: LlmServer[];
		availProviders: LlmProvider[];
		menuOpen: boolean;
		onToggleMenu: () => void;
		onCloseMenu: () => void;
		onAddServer: (server: LlmServer) => void;
		onAddProvider: (provider: LlmProvider) => void;
	}

	let {
		mt,
		typeRouteCount,
		availServers,
		availProviders,
		menuOpen,
		onToggleMenu,
		onCloseMenu,
		onAddServer,
		onAddProvider
	}: Props = $props();

	let hasAvailable = $derived(availServers.length > 0 || availProviders.length > 0);
</script>

<div class="px-2 pb-2 {mt.bg} rounded-b-xl" data-add-menu>
	{#if hasAvailable}
		<div class="relative">
			<button
				type="button"
				onclick={(e) => { e.stopPropagation(); onToggleMenu(); }}
				class="w-full flex items-center justify-center gap-1.5 py-2 rounded-lg
					border border-dashed border-border/50 hover:border-border
					text-xs text-muted-foreground hover:text-foreground
					hover:bg-background/60 transition-all"
			>
				<Plus class="h-3.5 w-3.5" />
				Add to chain
			</button>

			{#if menuOpen}
				<div
					class="absolute top-full left-0 right-0 mt-1 z-[100]
						bg-popover border border-border rounded-lg shadow-xl
						max-h-[300px] overflow-y-auto"
				>
					<div class="flex items-center justify-between px-3 py-1.5 border-b border-border/50">
						<span class="text-[10px] font-medium text-muted-foreground">Add to {mt.label}</span>
						<button
							type="button"
							onclick={onCloseMenu}
							class="p-0.5 rounded hover:bg-muted/50 text-muted-foreground"
						>
							<X class="h-3 w-3" />
						</button>
					</div>

					{#if availServers.length > 0}
						<div class="px-3 py-1.5 text-[10px] font-semibold text-muted-foreground uppercase tracking-wider bg-muted/30">
							Local Servers
						</div>
						{#each availServers as server}
							{@const HealthIcon = getHealthIcon(server.healthStatus)}
							<button
								type="button"
								onclick={() => onAddServer(server)}
								class="w-full flex items-center gap-2.5 px-3 py-2.5 text-left hover:bg-muted/50 transition-colors border-b border-border/20 last:border-b-0"
							>
								<span class="h-2 w-2 rounded-full flex-shrink-0 {getHealthDot(server.healthStatus)}"></span>
								<Server class="h-3.5 w-3.5 flex-shrink-0 text-muted-foreground" />
								<div class="min-w-0 flex-1">
									<span class="text-xs font-medium truncate block">{server.name}</span>
									<span class="text-[10px] text-muted-foreground truncate block">{server.url}</span>
								</div>
								<div class="flex items-center gap-1.5 flex-shrink-0">
									{#if !server.isEnabled}
										<Badge variant="outline" class="text-[8px] px-1 py-0 h-3.5 text-muted-foreground">
											off
										</Badge>
									{/if}
									<Badge variant="outline" class="text-[9px] px-1.5 py-0 h-4">
										P{server.priority}
									</Badge>
								</div>
							</button>
						{/each}
					{/if}

					{#if availProviders.length > 0}
						<div class="px-3 py-1.5 text-[10px] font-semibold text-muted-foreground uppercase tracking-wider bg-muted/30">
							Cloud Providers
						</div>
						{#each availProviders as provider}
							<button
								type="button"
								onclick={() => onAddProvider(provider)}
								class="w-full flex items-center gap-2.5 px-3 py-2.5 text-left hover:bg-muted/50 transition-colors border-b border-border/20 last:border-b-0"
							>
								<span class="h-2 w-2 rounded-full flex-shrink-0 bg-sky-500"></span>
								<Cloud class="h-3.5 w-3.5 flex-shrink-0 text-sky-500" />
								<div class="min-w-0 flex-1">
									<span class="text-xs font-medium truncate block">{provider.name}</span>
									<span class="text-[10px] text-muted-foreground truncate block">{provider.providerType}</span>
								</div>
								<Badge variant="outline" class="text-[9px] px-1.5 py-0 h-4 flex-shrink-0">
									{provider.modelCount} model{provider.modelCount !== 1 ? 's' : ''}
								</Badge>
							</button>
						{/each}
					{/if}

					{#if availServers.length === 0 && availProviders.length === 0}
						<div class="px-3 py-4 text-center">
							<p class="text-xs text-muted-foreground">All servers and providers are already in this chain</p>
						</div>
					{/if}
				</div>
			{/if}
		</div>
	{:else if typeRouteCount > 0}
		<div class="text-center py-1.5">
			<p class="text-[10px] text-muted-foreground/60">All sources added to chain</p>
		</div>
	{:else}
		<div class="text-center py-2">
			<p class="text-[10px] text-muted-foreground/60">
				No servers or cloud providers configured yet
			</p>
		</div>
	{/if}
</div>

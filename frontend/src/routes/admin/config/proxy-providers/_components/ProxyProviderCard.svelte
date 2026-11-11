<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Globe, RotateCw, Power, Pencil, Trash2 } from '@lucide/svelte';
	import type { ProxyProviderConfiguration } from '$lib/types/proxyProviderConfiguration';
	import { formatProxyNumber, formatProxyDate, getProviderIcon } from './proxyProviderHelpers';

	interface Props {
		provider: ProxyProviderConfiguration;
		toggling: number | null;
		deleting: number | null;
		onToggle: (provider: ProxyProviderConfiguration) => void;
		onEdit: (provider: ProxyProviderConfiguration) => void;
		onDelete: (provider: ProxyProviderConfiguration) => void;
		onResetMetrics: (provider: ProxyProviderConfiguration) => void;
	}
	let { provider, toggling, deleting, onToggle, onEdit, onDelete, onResetMetrics }: Props = $props();

	const ProviderIcon = $derived(getProviderIcon(provider.providerType));
</script>

<Card.Root class="relative {provider.isEnabled ? '' : 'opacity-60'}">
	<Card.Content class="pt-6">
		<div class="flex items-start justify-between">
			<div class="flex items-start gap-4">
				<div class="p-3 rounded-lg {provider.isEnabled ? 'bg-primary/10' : 'bg-muted'}">
					<ProviderIcon class="w-6 h-6 {provider.isEnabled ? 'text-primary' : 'text-muted-foreground'}" />
				</div>
				<div>
					<div class="flex items-center gap-2">
						<h3 class="font-semibold">{provider.name}</h3>
						<Badge variant={provider.isEnabled ? 'default' : 'secondary'}>
							{provider.isEnabled ? 'Enabled' : 'Disabled'}
						</Badge>
						<Badge variant="outline">{provider.providerType}</Badge>
					</div>
					<p class="text-sm text-muted-foreground mt-1">
						{provider.proxyHost}:{provider.proxyPort} ({provider.protocol})
					</p>
					<div class="flex items-center gap-4 mt-2 text-sm text-muted-foreground">
						<span class="flex items-center gap-1">
							<Globe class="w-3 h-3" />
							{provider.country || 'Any country'}
						</span>
						<span class="flex items-center gap-1">
							<RotateCw class="w-3 h-3" />
							{provider.sessionType === 'rotating' ? 'Rotating IP' : 'Sticky session'}
						</span>
						{#if provider.useResidential}
							<Badge variant="outline" class="text-xs">Residential</Badge>
						{/if}
						{#if provider.useDatacenter}
							<Badge variant="outline" class="text-xs">Datacenter</Badge>
						{/if}
						{#if provider.useMobile}
							<Badge variant="outline" class="text-xs">Mobile</Badge>
						{/if}
					</div>
				</div>
			</div>

			<div class="flex items-center gap-2">
				<Button variant="ghost" size="icon" onclick={() => onToggle(provider)} disabled={toggling === provider.id}>
					<Power class="w-4 h-4 {provider.isEnabled ? 'text-green-600' : 'text-muted-foreground'}" />
				</Button>
				<Button variant="ghost" size="icon" onclick={() => onEdit(provider)}>
					<Pencil class="w-4 h-4" />
				</Button>
				<Button variant="ghost" size="icon" onclick={() => onDelete(provider)} disabled={deleting === provider.id}>
					<Trash2 class="w-4 h-4 text-destructive" />
				</Button>
			</div>
		</div>

		<!-- Metrics -->
		<div class="grid grid-cols-5 gap-4 mt-4 pt-4 border-t">
			<div>
				<p class="text-xs text-muted-foreground">Total Requests</p>
				<p class="font-semibold">{formatProxyNumber(provider.totalRequests)}</p>
			</div>
			<div>
				<p class="text-xs text-muted-foreground">Success Rate</p>
				<p class="font-semibold {provider.successRate >= 90 ? 'text-green-600' : provider.successRate >= 70 ? 'text-yellow-600' : 'text-red-600'}">
					{provider.successRate.toFixed(1)}%
				</p>
			</div>
			<div>
				<p class="text-xs text-muted-foreground">Avg Response</p>
				<p class="font-semibold">{provider.averageResponseTimeMs.toFixed(0)}ms</p>
			</div>
			<div>
				<p class="text-xs text-muted-foreground">Last Used</p>
				<p class="font-semibold text-xs">{formatProxyDate(provider.lastUsedAt)}</p>
			</div>
			<div class="text-right">
				<Button variant="ghost" size="sm" onclick={() => onResetMetrics(provider)}>
					Reset Metrics
				</Button>
			</div>
		</div>

		{#if provider.lastErrorMessage}
			<div class="mt-2 p-2 bg-destructive/10 rounded text-sm text-destructive">
				<span class="font-medium">Last Error:</span>
				{provider.lastErrorMessage}
				<span class="text-xs ml-2">({formatProxyDate(provider.lastErrorAt)})</span>
			</div>
		{/if}
	</Card.Content>
</Card.Root>

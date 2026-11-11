<script lang="ts">
	import { onMount } from 'svelte';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import type { SemanticReadiness } from '$lib/stores/semanticStore.svelte';
	import {
		Globe,
		Ship,
		Brain,
		Layers,
		ArrowRight,
		CheckCircle,
		XCircle,
		AlertTriangle,
		RefreshCw,
		Loader2
	} from '@lucide/svelte';

	interface Props {
		readiness?: SemanticReadiness | null;
		onRefresh?: () => void;
		loading?: boolean;
	}

	let { readiness = null, onRefresh, loading = false }: Props = $props();

	// Pipeline node status types
	type NodeStatus = 'healthy' | 'warning' | 'error' | 'idle';

	interface PipelineNode {
		id: string;
		label: string;
		icon: typeof Globe;
		count: number;
		countLabel: string;
		status: NodeStatus;
		details: string;
	}

	// Compute pipeline nodes from readiness data
	let pipelineNodes = $derived.by(() => {
		if (!readiness) {
			return [
				{ id: 'scrapers', label: 'Scrapers', icon: Globe, count: 0, countLabel: 'sources', status: 'idle' as NodeStatus, details: 'Loading...' },
				{ id: 'listings', label: 'Listings', icon: Ship, count: 0, countLabel: 'boats', status: 'idle' as NodeStatus, details: 'Loading...' },
				{ id: 'analysis', label: 'Analysis', icon: Brain, count: 0, countLabel: 'runs', status: 'idle' as NodeStatus, details: 'Loading...' },
				{ id: 'clusters', label: 'Clusters', icon: Layers, count: 0, countLabel: 'groups', status: 'idle' as NodeStatus, details: 'Loading...' }
			];
		}

		const pythonStatus: NodeStatus = readiness.pythonServiceConnected ? 'healthy' : 'error';
		const listingsStatus: NodeStatus = readiness.boatListingsCount > 0 ? 'healthy' : 'warning';
		const analysisStatus: NodeStatus = readiness.lastAnalysisTime ? 'healthy' : 'idle';
		const clusterStatus: NodeStatus = readiness.clusterCount > 0 ? 'healthy' : (readiness.lastAnalysisTime ? 'warning' : 'idle');

		return [
			{
				id: 'scrapers',
				label: 'Data Sources',
				icon: Globe,
				count: readiness.pythonServiceConnected ? 1 : 0,
				countLabel: 'connected',
				status: pythonStatus,
				details: readiness.pythonServiceConnected ? 'Python service online' : 'Python service offline'
			},
			{
				id: 'listings',
				label: 'Boat Listings',
				icon: Ship,
				count: readiness.boatListingsCount,
				countLabel: 'boats',
				status: listingsStatus,
				details: readiness.boatListingsCount > 0
					? `${readiness.boatListingsCount} boats ready for analysis`
					: 'No boat data yet - run a scraper'
			},
			{
				id: 'analysis',
				label: 'Semantic Analysis',
				icon: Brain,
				count: readiness.lastAnalysisTime ? 1 : 0,
				countLabel: readiness.lastAnalysisTime ? 'completed' : 'runs',
				status: analysisStatus,
				details: readiness.lastAnalysisTime
					? `Last run: ${new Date(readiness.lastAnalysisTime).toLocaleDateString()}`
					: 'Never analyzed'
			},
			{
				id: 'clusters',
				label: 'Clusters',
				icon: Layers,
				count: readiness.clusterCount,
				countLabel: 'groups',
				status: clusterStatus,
				details: readiness.clusterCount > 0
					? `${readiness.clusterCount} semantic clusters`
					: 'No clusters generated'
			}
		];
	});

	function getStatusColor(status: NodeStatus): string {
		switch (status) {
			case 'healthy': return 'border-green-500 bg-green-50 dark:bg-green-950/30';
			case 'warning': return 'border-amber-500 bg-amber-50 dark:bg-amber-950/30';
			case 'error': return 'border-red-500 bg-red-50 dark:bg-red-950/30';
			default: return 'border bg-muted';
		}
	}

	function getStatusIconColor(status: NodeStatus): string {
		switch (status) {
			case 'healthy': return 'text-green-600';
			case 'warning': return 'text-amber-600';
			case 'error': return 'text-red-600';
			default: return 'text-muted-foreground';
		}
	}

	function getStatusIcon(status: NodeStatus) {
		switch (status) {
			case 'healthy': return CheckCircle;
			case 'warning': return AlertTriangle;
			case 'error': return XCircle;
			default: return null;
		}
	}
</script>

<Card.Root>
	<Card.Header class="pb-3">
		<div class="flex items-center justify-between">
			<Card.Title class="text-lg flex items-center gap-2">
				<Brain class="w-5 h-5 text-purple-600" />
				AI Pipeline Status
			</Card.Title>
			{#if onRefresh}
				<Button variant="ghost" size="sm" onclick={onRefresh} disabled={loading}>
					{#if loading}
						<Loader2 class="w-4 h-4 animate-spin" />
					{:else}
						<RefreshCw class="w-4 h-4" />
					{/if}
				</Button>
			{/if}
		</div>
	</Card.Header>
	<Card.Content>
		<!-- Pipeline Flow Visualization -->
		<div class="flex items-center justify-between gap-2">
			{#each pipelineNodes as node, idx}
				{@const NodeIcon = node.icon}
				<!-- Pipeline Node -->
				<div class="flex-1 min-w-0 group">
					<div class="relative p-4 rounded-lg border-2 transition-all {getStatusColor(node.status)}">
						<!-- Status Indicator -->
						{#if getStatusIcon(node.status)}
							{@const StatusIcon = getStatusIcon(node.status)}
							<div class="absolute -top-2 -right-2">
								<StatusIcon
									class="w-5 h-5 {getStatusIconColor(node.status)} bg-card rounded-full"
								/>
							</div>
						{/if}

						<!-- Node Content -->
						<div class="text-center">
							<NodeIcon class="w-8 h-8 mx-auto mb-2 {getStatusIconColor(node.status)}" />
							<div class="font-semibold text-sm text-foreground">{node.label}</div>
							<div class="text-2xl font-bold {getStatusIconColor(node.status)}">{node.count}</div>
							<div class="text-xs text-muted-foreground">{node.countLabel}</div>
						</div>

						<!-- Details Tooltip - shown on hover -->
						<div class="absolute left-1/2 -translate-x-1/2 top-full mt-2 w-48 p-2 bg-popover text-popover-foreground border shadow-md text-xs rounded-lg opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none z-10 invisible group-hover:visible">
							{node.details}
						</div>
					</div>

					<!-- Details below node -->
					<p class="text-xs text-center text-muted-foreground mt-2 truncate px-1" title={node.details}>
						{node.details}
					</p>
				</div>

				<!-- Arrow between nodes -->
				{#if idx < pipelineNodes.length - 1}
					<div class="flex-shrink-0 px-1">
						<ArrowRight class="w-5 h-5 text-muted-foreground" />
					</div>
				{/if}
			{/each}
		</div>

		<!-- Summary Status -->
		{#if readiness}
			<div class="mt-4 pt-4 border-t">
				<div class="flex items-center justify-between text-sm">
					<div class="flex items-center gap-2">
						{#if readiness.isReady}
							<Badge variant="default" class="bg-green-600">Ready for Analysis</Badge>
						{:else}
							<Badge variant="secondary">Not Ready</Badge>
						{/if}
					</div>
					<span class="text-muted-foreground">{readiness.message}</span>
				</div>
			</div>
		{/if}
	</Card.Content>
</Card.Root>

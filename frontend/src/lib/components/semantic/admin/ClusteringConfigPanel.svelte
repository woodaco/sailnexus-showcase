<script lang="ts">
	import { Label } from '$lib/components/ui/label';
	import { Input } from '$lib/components/ui/input';
	import { Button } from '$lib/components/ui/button';
	import { Switch } from '$lib/components/ui/switch';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Select from '$lib/components/ui/select';
	import { semanticStore, type SemanticConfiguration } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Play, Loader2 } from '@lucide/svelte';

	let localConfig = $state<Partial<SemanticConfiguration>>({
		clusteringAlgorithm: 'kmeans',
		minClusterSize: 3,
		maxClusters: 20,
		similarityThreshold: 0.7,
		scheduledClusteringEnabled: false
	});

	let reclusteringInProgress = $state(false);

	// Sync with store
	$effect(() => {
		if (semanticStore.configuration) {
			localConfig = { ...semanticStore.configuration };
		}
	});

	const algorithms = [
		{ value: 'kmeans', label: 'K-Means', description: 'Fast, works well for spherical clusters' },
		{ value: 'dbscan', label: 'DBSCAN', description: 'Density-based, handles irregular shapes' },
		{ value: 'hierarchical', label: 'Hierarchical', description: 'Tree-based, good for nested clusters' },
		{ value: 'hybrid', label: 'Hybrid', description: 'Combines multiple algorithms' }
	];

	async function saveChanges() {
		await semanticStore.updateConfiguration(localConfig);
		if (!semanticStore.error) {
			notifications.add({
				title: 'Success',
				message: 'Clustering configuration saved',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Error',
				message: semanticStore.error,
				type: 'error'
			});
		}
	}

	async function triggerReclustering() {
		reclusteringInProgress = true;
		const success = await semanticStore.triggerBatchClustering();
		reclusteringInProgress = false;
		if (success) {
			notifications.add({
				title: 'Clustering Started',
				message: 'Batch clustering job has been triggered',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Error',
				message: 'Failed to start clustering job',
				type: 'error'
			});
		}
	}
</script>

<div class="space-y-6">
	<!-- Algorithm Selection -->
	<div class="space-y-3">
		<Label class="text-base">Clustering Algorithm</Label>
		<div class="grid grid-cols-2 gap-3">
			{#each algorithms as algo}
				<Card.Root
					class="cursor-pointer transition-all {localConfig.clusteringAlgorithm === algo.value
						? 'ring-2 ring-primary'
						: 'hover:bg-muted/50'}"
					onclick={() => (localConfig.clusteringAlgorithm = algo.value)}
				>
					<Card.Content class="py-3">
						<div class="flex items-center justify-between">
							<div>
								<div class="font-medium">{algo.label}</div>
								<p class="text-xs text-muted-foreground">{algo.description}</p>
							</div>
							{#if localConfig.clusteringAlgorithm === algo.value}
								<Badge>Active</Badge>
							{/if}
						</div>
					</Card.Content>
				</Card.Root>
			{/each}
		</div>
	</div>

	<!-- Parameters -->
	<div class="grid grid-cols-2 gap-6">
		<div class="space-y-2">
			<Label>Minimum Cluster Size</Label>
			<Input type="number" min="2" max="20" bind:value={localConfig.minClusterSize} />
			<p class="text-xs text-muted-foreground">
				Minimum items required to form a cluster
			</p>
		</div>
		<div class="space-y-2">
			<Label>Maximum Clusters</Label>
			<Input type="number" min="5" max="100" bind:value={localConfig.maxClusters} />
			<p class="text-xs text-muted-foreground">
				Maximum number of clusters to create
			</p>
		</div>
	</div>

	<!-- Similarity Threshold -->
	<div class="space-y-2">
		<div class="flex items-center justify-between">
			<Label>Similarity Threshold</Label>
			<span class="text-sm font-medium">{((localConfig.similarityThreshold || 0.7) * 100).toFixed(0)}%</span>
		</div>
		<input
			type="range"
			min="0.3"
			max="0.95"
			step="0.05"
			bind:value={localConfig.similarityThreshold}
			class="w-full h-2 bg-muted rounded-lg appearance-none cursor-pointer"
		/>
		<div class="flex justify-between text-xs text-muted-foreground">
			<span>Looser (more items per cluster)</span>
			<span>Stricter (fewer, tighter clusters)</span>
		</div>
	</div>

	<!-- Scheduled Clustering -->
	<div class="flex items-center justify-between p-4 border rounded-lg">
		<div>
			<Label class="text-base">Scheduled Clustering</Label>
			<p class="text-sm text-muted-foreground">
				Automatically re-cluster when new data arrives
			</p>
		</div>
		<Switch bind:checked={localConfig.scheduledClusteringEnabled} />
	</div>

	<!-- Actions -->
	<div class="flex items-center justify-between pt-4 border-t">
		<Button variant="outline" onclick={triggerReclustering} disabled={reclusteringInProgress}>
			{#if reclusteringInProgress}
				<Loader2 class="w-4 h-4 mr-2 animate-spin" />
				Clustering...
			{:else}
				<Play class="w-4 h-4 mr-2" />
				Re-cluster All Data
			{/if}
		</Button>
		<Button onclick={saveChanges} disabled={semanticStore.loading.configuration}>
			{#if semanticStore.loading.configuration}
				<Loader2 class="w-4 h-4 mr-2 animate-spin" />
			{/if}
			Save Configuration
		</Button>
	</div>
</div>

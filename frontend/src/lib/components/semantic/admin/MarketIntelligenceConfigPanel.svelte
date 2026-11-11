<script lang="ts">
	import { Label } from '$lib/components/ui/label';
	import { Button } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { semanticStore, type SemanticConfiguration } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { TrendingUp, RefreshCw, Loader2, BarChart3 } from '@lucide/svelte';

	let localConfig = $state<Partial<SemanticConfiguration>>({
		marketAnalysisScope: 'comprehensive',
		forecastDays: 30
	});

	let analysisInProgress = $state(false);

	// Sync with store
	$effect(() => {
		if (semanticStore.configuration) {
			localConfig = { ...semanticStore.configuration };
		}
	});

	const scopes = [
		{ value: 'basic', label: 'Basic', description: 'Price trends and segment overview' },
		{ value: 'standard', label: 'Standard', description: 'Add competitive analysis and forecasts' },
		{ value: 'comprehensive', label: 'Comprehensive', description: 'Full analysis with investment insights' }
	];

	const forecastOptions = [
		{ value: 7, label: '7 days' },
		{ value: 14, label: '14 days' },
		{ value: 30, label: '30 days' },
		{ value: 60, label: '60 days' },
		{ value: 90, label: '90 days' }
	];

	async function saveChanges() {
		await semanticStore.updateConfiguration(localConfig);
		if (!semanticStore.error) {
			notifications.add({
				title: 'Success',
				message: 'Market intelligence configuration saved',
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

	async function triggerAnalysis() {
		analysisInProgress = true;
		const success = await semanticStore.triggerMarketAnalysis();
		analysisInProgress = false;
		if (success) {
			notifications.add({
				title: 'Analysis Started',
				message: 'Market intelligence analysis has been triggered',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Error',
				message: 'Failed to start market analysis',
				type: 'error'
			});
		}
	}

	async function refreshSegments() {
		await semanticStore.loadMarketSegments();
		if (!semanticStore.error) {
			notifications.add({
				title: 'Success',
				message: `Loaded ${semanticStore.marketSegments.length} market segments`,
				type: 'success'
			});
		}
	}
</script>

<div class="space-y-6">
	<!-- Analysis Scope -->
	<div class="space-y-3">
		<Label class="text-base">Analysis Scope</Label>
		<div class="grid grid-cols-3 gap-3">
			{#each scopes as scope}
				<Card.Root
					class="cursor-pointer transition-all {localConfig.marketAnalysisScope === scope.value
						? 'ring-2 ring-primary'
						: 'hover:bg-muted/50'}"
					onclick={() => (localConfig.marketAnalysisScope = scope.value)}
				>
					<Card.Content class="py-3 text-center">
						<div class="font-medium">{scope.label}</div>
						<p class="text-xs text-muted-foreground mt-1">{scope.description}</p>
						{#if localConfig.marketAnalysisScope === scope.value}
							<Badge class="mt-2">Selected</Badge>
						{/if}
					</Card.Content>
				</Card.Root>
			{/each}
		</div>
	</div>

	<!-- Forecast Period -->
	<div class="space-y-3">
		<Label class="text-base">Forecast Horizon</Label>
		<div class="flex gap-2">
			{#each forecastOptions as option}
				<Button
					variant={localConfig.forecastDays === option.value ? 'default' : 'outline'}
					size="sm"
					onclick={() => (localConfig.forecastDays = option.value)}
				>
					{option.label}
				</Button>
			{/each}
		</div>
		<p class="text-xs text-muted-foreground">
			How far ahead to generate market forecasts
		</p>
	</div>

	<!-- Current Segments Stats -->
	{#if semanticStore.marketSegments.length > 0}
		<Card.Root class="bg-muted/30">
			<Card.Content class="py-4">
				<div class="flex items-center justify-between">
					<div class="flex items-center gap-3">
						<BarChart3 class="w-5 h-5 text-purple-600" />
						<div>
							<p class="font-medium">{semanticStore.marketSegments.length} Market Segments</p>
							<p class="text-sm text-muted-foreground">Last updated from analysis</p>
						</div>
					</div>
					<Button variant="ghost" size="sm" onclick={refreshSegments}>
						<RefreshCw class="w-4 h-4" />
					</Button>
				</div>
			</Card.Content>
		</Card.Root>
	{/if}

	<!-- Actions -->
	<div class="flex items-center justify-between pt-4 border-t">
		<Button variant="outline" onclick={triggerAnalysis} disabled={analysisInProgress}>
			{#if analysisInProgress}
				<Loader2 class="w-4 h-4 mr-2 animate-spin" />
				Analyzing...
			{:else}
				<TrendingUp class="w-4 h-4 mr-2" />
				Generate Market Report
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

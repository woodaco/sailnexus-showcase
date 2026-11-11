<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import * as Card from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Loader2, Save } from '@lucide/svelte';

	// Types
	interface SchedulingConfiguration {
		maxConcurrentScrapers: number;
		loadBalancingStrategy: string;
		minDelayBetweenScrapersSeconds: number;
		availableStrategies: string[];
	}

	interface RunningScraperInfo {
		jobId: number;
		scraperId: number;
		scraperName: string;
		startedAt: string;
		elapsedMinutes: number;
	}

	interface RealtimeStatus {
		currentlyRunning: number;
		maxConcurrent: number;
		pendingInQueue: number;
		activeStrategy: string;
		runningScrapers: RunningScraperInfo[];
	}

	// State
	let config = $state<SchedulingConfiguration | null>(null);
	let realtimeStatus = $state<RealtimeStatus | null>(null);
	let loading = $state(true);
	let saving = $state(false);
	let error = $state<string | null>(null);
	let successMessage = $state<string | null>(null);

	// Editable values
	let selectedStrategy = $state('RoundRobin');
	let maxConcurrent = $state(5);
	let minDelay = $state(30);

	// Strategy descriptions for the UI
	const strategyDescriptions: Record<string, string> = {
		'RoundRobin': 'Rotates through scrapers in order, giving each a turn before repeating.',
		'WeightedRoundRobin': 'Higher priority jobs get more execution slots.',
		'LeastConnections': 'Picks the scraper with fewest currently running jobs.',
		'ResourceBased': 'Considers estimated duration and system load.',
		'Performance': 'Prioritizes scrapers with higher historical success rates.'
	};

	onMount(() => {
		loadConfiguration();
		loadRealtimeStatus();
		const unsubscribe = onPoll('fast', loadRealtimeStatus);
		return unsubscribe;
	});

	async function loadConfiguration() {
		try {
			loading = true;
			error = null;

			const response = await apiService.get('/api/admin/schedule/configuration');
			if (response?.success && response.data) {
				config = response.data as SchedulingConfiguration;
				selectedStrategy = config.loadBalancingStrategy;
				maxConcurrent = config.maxConcurrentScrapers;
				minDelay = config.minDelayBetweenScrapersSeconds;
			}
		} catch (err) {
			logger.error('Error loading scheduling configuration:', err);
			error = 'Failed to load configuration';
		} finally {
			loading = false;
		}
	}

	async function loadRealtimeStatus() {
		try {
			const response = await apiService.get('/api/admin/schedule/status/realtime');
			if (response?.success && response.data) {
				realtimeStatus = response.data as RealtimeStatus;
			}
		} catch (err) {
			logger.error('Error loading realtime status:', err);
		}
	}

	async function saveConfiguration() {
		try {
			saving = true;
			error = null;
			successMessage = null;

			const response = await apiService.put('/api/admin/schedule/configuration', {
				maxConcurrentScrapers: maxConcurrent,
				loadBalancingStrategy: selectedStrategy,
				minDelayBetweenScrapersSeconds: minDelay
			});

			if (response?.success) {
				successMessage = 'Configuration saved successfully';
				await loadConfiguration();
				setTimeout(() => { successMessage = null; }, 3000);
			} else {
				error = 'Failed to save configuration';
			}
		} catch (err) {
			logger.error('Error saving configuration:', err);
			error = 'Failed to save configuration';
		} finally {
			saving = false;
		}
	}

	function formatElapsed(minutes: number): string {
		if (minutes < 1) return `${Math.round(minutes * 60)}s`;
		if (minutes < 60) return `${Math.round(minutes)}m`;
		const hours = Math.floor(minutes / 60);
		const mins = Math.round(minutes % 60);
		return `${hours}h ${mins}m`;
	}

	// Check if config has changed
	let hasChanges = $derived(
		config && (
			selectedStrategy !== config.loadBalancingStrategy ||
			maxConcurrent !== config.maxConcurrentScrapers ||
			minDelay !== config.minDelayBetweenScrapersSeconds
		)
	);

	// Capacity percentage
	let capacityPercent = $derived(
		realtimeStatus ? Math.round((realtimeStatus.currentlyRunning / realtimeStatus.maxConcurrent) * 100) : 0
	);
</script>

<Card.Root>
	<Card.Header class="pb-3">
		<div class="flex items-center justify-between">
			<Card.Title class="text-lg font-semibold">Scheduling Control</Card.Title>
			<div class="flex items-center gap-2">
				{#if realtimeStatus}
					<span class="text-xs px-2 py-1 rounded-full border {realtimeStatus.currentlyRunning > 0 ? 'bg-emerald-500/20 border-emerald-500/30 text-emerald-600 dark:text-emerald-400' : 'bg-muted border text-muted-foreground'}">
						{realtimeStatus.currentlyRunning}/{realtimeStatus.maxConcurrent} Running
					</span>
				{/if}
			</div>
		</div>
	</Card.Header>

	<Card.Content>
		{#if loading}
			<div class="flex items-center justify-center py-8">
				<Loader2 class="h-6 w-6 animate-spin text-muted-foreground" />
				<span class="ml-2 text-muted-foreground text-sm">Loading...</span>
			</div>
		{:else if error && !config}
			<div class="text-center py-4">
				<p class="text-destructive text-sm mb-2">{error}</p>
				<button type="button" onclick={loadConfiguration} class="text-xs text-primary hover:underline">
					Retry
				</button>
			</div>
		{:else}
			<div class="space-y-4">
				<!-- Real-time Status Bar -->
				{#if realtimeStatus}
					<div class="rounded-lg p-3 border bg-muted/50">
						<div class="flex items-center justify-between mb-2">
							<span class="text-xs text-muted-foreground">Capacity Utilization</span>
							<span class="text-xs font-medium text-foreground">{capacityPercent}%</span>
						</div>
						<div class="h-2 bg-muted rounded-full overflow-hidden">
							<div
								class="h-full transition-all duration-500 {capacityPercent >= 90 ? 'bg-destructive' : capacityPercent >= 70 ? 'bg-amber-500' : 'bg-emerald-500'}"
								style="width: {capacityPercent}%"
							></div>
						</div>
						<div class="flex justify-between mt-2 text-xs text-muted-foreground">
							<span>Queue: {realtimeStatus.pendingInQueue} pending</span>
							<span>Strategy: {realtimeStatus.activeStrategy}</span>
						</div>
					</div>
				{/if}

				<!-- Running Scrapers List -->
				{#if realtimeStatus && realtimeStatus.runningScrapers.length > 0}
					<div class="space-y-2">
						<span class="text-xs text-muted-foreground font-medium">Currently Running</span>
						<div class="space-y-1 max-h-32 overflow-y-auto">
							{#each realtimeStatus.runningScrapers as scraper}
								<div class="flex items-center justify-between py-1.5 px-2 bg-emerald-500/10 rounded border border-emerald-500/20 dark:border-emerald-500/30">
									<div class="flex items-center gap-2">
										<div class="w-2 h-2 rounded-full bg-emerald-500 animate-pulse"></div>
										<span class="text-sm text-foreground truncate max-w-[120px]" title={scraper.scraperName}>
											{scraper.scraperName}
										</span>
									</div>
									<span class="text-xs text-muted-foreground">{formatElapsed(scraper.elapsedMinutes)}</span>
								</div>
							{/each}
						</div>
					</div>
				{/if}

				<!-- Configuration Controls -->
				<div class="space-y-3 pt-2 border-t">
					<!-- Strategy Selector -->
					<div>
						<label for="strategy" class="block text-xs text-muted-foreground mb-1">Scraper Job Scheduling Strategy</label>
						<select
							id="strategy"
							bind:value={selectedStrategy}
							class="w-full text-sm rounded-md border bg-background text-foreground px-3 py-2 focus:outline-none focus:ring-2 focus:ring-ring"
						>
							{#if config?.availableStrategies}
								{#each config.availableStrategies as strategy}
									<option value={strategy}>{strategy}</option>
								{/each}
							{/if}
						</select>
						<p class="text-xs text-muted-foreground mt-1">{strategyDescriptions[selectedStrategy] || ''}</p>
					</div>

					<!-- Max Concurrent Slider -->
					<div>
						<label for="maxConcurrent" class="flex justify-between text-xs text-muted-foreground mb-1">
							<span>Max Concurrent Scrapers</span>
							<span class="font-medium text-foreground">{maxConcurrent}</span>
						</label>
						<input
							type="range"
							id="maxConcurrent"
							bind:value={maxConcurrent}
							min="1"
							max="10"
							step="1"
							class="w-full h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
						/>
						<div class="flex justify-between text-xs text-muted-foreground mt-1">
							<span>1</span>
							<span>5</span>
							<span>10</span>
						</div>
					</div>

				</div>

				<!-- Save Button -->
				{#if hasChanges}
					<div class="pt-3 border-t">
						<Button
							onclick={saveConfiguration}
							disabled={saving}
							class="w-full"
							size="sm"
						>
							{#if saving}
								<Loader2 class="h-4 w-4 animate-spin mr-2" />
								Saving...
							{:else}
								<Save class="h-4 w-4 mr-2" />
								Save Changes
							{/if}
						</Button>
					</div>
				{/if}

				<!-- Messages -->
				{#if successMessage}
					<div class="p-2 bg-emerald-500/10 border border-emerald-500/20 rounded text-xs text-emerald-600 dark:text-emerald-400 text-center">
						{successMessage}
					</div>
				{/if}

				{#if error && config}
					<div class="p-2 bg-destructive/10 border border-destructive/20 rounded text-xs text-destructive text-center">
						{error}
					</div>
				{/if}
			</div>
		{/if}
	</Card.Content>
</Card.Root>

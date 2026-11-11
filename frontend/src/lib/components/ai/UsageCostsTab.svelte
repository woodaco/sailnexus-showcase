<script lang="ts">
	import { onMount } from 'svelte';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Select from '$lib/components/ui/select';
	import {
		RefreshCw,
		DollarSign,
		Activity,
		Zap,
		TrendingUp,
		Download,
		Calendar,
		Hash,
		Server,
		Clock,
		AlertTriangle
	} from '@lucide/svelte';
	import ProviderBreakdownCard from './UsageCostsTab/ProviderBreakdownCard.svelte';
	import ModelBreakdownCard from './UsageCostsTab/ModelBreakdownCard.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type {
		UsageSummary,
		ProviderUsageSummary,
		ModelUsageSummary,
		DailyUsage,
		UsageAnalyticsResponse,
		DateRangePreset
	} from '$lib/types/llmUsage';
	import {
		formatCurrency,
		formatTokenCount,
		DATE_RANGE_PRESETS,
		getDateRangeFromPreset
	} from '$lib/types/llmUsage';

	// State
	let loading = $state(false);
	let refreshing = $state(false);
	let exporting = $state(false);
	let errorMessage = $state<string | null>(null);

	// Date range
	let selectedPreset = $state<DateRangePreset>('30d');
	let startDate = $state('');
	let endDate = $state('');
	let useCustomRange = $state(false);

	// Data
	let summary = $state<UsageSummary | null>(null);
	let providerBreakdown = $state<ProviderUsageSummary[]>([]);
	let modelBreakdown = $state<ModelUsageSummary[]>([]);
	let dailyUsage = $state<DailyUsage[]>([]);

	// Per-model cost over the trailing 24h (independent of the selected range)
	// so the Cost-by-Model table can show 24h + range cost + estimated monthly.
	let modelBreakdown24h = $state<ModelUsageSummary[]>([]);

	// Number of days covered by the currently selected range — used to project
	// the Est. Monthly column from the per-model totalCost.
	let rangeDays = $derived.by(() => {
		if (!startDate || !endDate) return 30;
		const start = new Date(startDate).getTime();
		const end = new Date(endDate).getTime();
		const days = Math.max(1, Math.round((end - start) / (1000 * 60 * 60 * 24)));
		return days;
	});

	// Cost-by-model rows enriched with 24h cost + projected monthly. Sorted
	// by total range cost descending per ticket T-0234.
	let modelRows = $derived.by(() => {
		const lookup24h = new Map(modelBreakdown24h.map((m) => [`${m.providerId}::${m.modelId}`, m]));
		return [...modelBreakdown]
			.map((m) => {
				const m24 = lookup24h.get(`${m.providerId}::${m.modelId}`);
				return {
					...m,
					cost24h: m24?.totalCost ?? 0,
					requests24h: m24?.totalRequests ?? 0,
					estMonthly: m.totalCost > 0 ? (m.totalCost / rangeDays) * 30 : 0
				};
			})
			.sort((a, b) => b.totalCost - a.totalCost);
	});

	// Sorting
	let providerSortBy = $state<'cost' | 'requests' | 'tokens'>('cost');
	let providerSortDesc = $state(true);

	// Derived state for local vs cloud providers
	let localProviders = $derived(providerBreakdown.filter(p => p.providerType === 'Local'));
	let cloudProviders = $derived(providerBreakdown.filter(p => p.providerType !== 'Local'));
	let hasLocalUsage = $derived(localProviders.length > 0);
	let hasCloudUsage = $derived(cloudProviders.length > 0);

	// Separate summaries for local and cloud
	let cloudSummary = $derived.by(() => {
		const cloud = cloudProviders;
		return {
			totalCost: cloud.reduce((sum, p) => sum + p.totalCost, 0),
			totalRequests: cloud.reduce((sum, p) => sum + p.totalRequests, 0),
			totalTokens: cloud.reduce((sum, p) => sum + p.totalTokens, 0)
		};
	});

	let localSummary = $derived.by(() => {
		const local = localProviders;
		return {
			totalRequests: local.reduce((sum, p) => sum + p.totalRequests, 0),
			totalTokens: local.reduce((sum, p) => sum + p.totalTokens, 0),
			averageDurationMs: local.length > 0
				? local.reduce((sum, p) => sum + p.averageDurationMs, 0) / local.length
				: 0
		};
	});

	onMount(() => {
		const range = getDateRangeFromPreset(selectedPreset);
		startDate = range.startDate;
		endDate = range.endDate;
		loadUsageData();
	});

	function handlePresetChange(preset: DateRangePreset) {
		selectedPreset = preset;
		useCustomRange = false;
		const range = getDateRangeFromPreset(preset);
		startDate = range.startDate;
		endDate = range.endDate;
		loadUsageData();
	}

	function applyCustomRange() {
		if (startDate && endDate) {
			useCustomRange = true;
			loadUsageData();
		}
	}

	async function loadUsageData() {
		try {
			loading = true;
			errorMessage = null;

			const params = new URLSearchParams();
			if (startDate) params.set('startDate', startDate);
			if (endDate) params.set('endDate', endDate);

			const response = await apiService.get<UsageAnalyticsResponse>(`/api/llmusage/analytics?${params}`);

			if (response.success && response.data) {
				summary = response.data.summary;
				providerBreakdown = response.data.byProvider || [];
				modelBreakdown = response.data.byModel || [];
				dailyUsage = response.data.dailyUsage || [];

				// Fetch a separate 24h window so the model table can show
				// "Cost (24h)" alongside the selected range cost. Failures are
				// non-fatal — the column simply renders zero.
				try {
					const twentyFourH = new URLSearchParams();
					const since = new Date(Date.now() - 24 * 60 * 60 * 1000)
						.toISOString()
						.slice(0, 10);
					twentyFourH.set('startDate', since);
					twentyFourH.set('endDate', new Date().toISOString().slice(0, 10));
					const r24 = await apiService.get<UsageAnalyticsResponse>(
						`/api/llmusage/analytics?${twentyFourH}`
					);
					modelBreakdown24h = r24.success && r24.data ? r24.data.byModel || [] : [];
				} catch (err) {
					logger.warn('24h model breakdown load failed', { error: String(err) });
					modelBreakdown24h = [];
				}
			} else {
				errorMessage = 'No usage data is available. Usage analytics require the LLM usage tracking API to be configured.';
				summary = null;
				providerBreakdown = [];
				modelBreakdown = [];
				modelBreakdown24h = [];
				dailyUsage = [];
			}
		} catch (error) {
			errorMessage = 'Failed to load usage data. Please try again later.';
			summary = null;
			providerBreakdown = [];
			modelBreakdown = [];
			dailyUsage = [];
		} finally {
			loading = false;
		}
	}

	async function refreshUsageData() {
		refreshing = true;
		await loadUsageData();
		refreshing = false;
	}

	async function exportToCsv() {
		try {
			exporting = true;

			// Generate CSV client-side from the current data
			// This avoids issues with blob handling and works reliably
			generateClientCsv();
		} catch (error) {
			notifications.add({ title: 'Export Failed', message: 'Failed to export usage data', type: 'error' });
		} finally {
			exporting = false;
		}
	}

	function generateClientCsv() {
		if (!providerBreakdown.length) {
			notifications.add({ title: 'No Data', message: 'No usage data to export', type: 'info' });
			return;
		}

		const headers = ['Provider', 'Type', 'Is Free', 'Requests', 'Success Rate', 'Avg Latency (ms)', 'Prompt Tokens', 'Completion Tokens', 'Total Tokens', 'Input Cost', 'Output Cost', 'Total Cost'];
		const rows = providerBreakdown.map(p => [
			p.providerName,
			p.providerType,
			p.providerType === 'Local' ? 'Yes' : 'No',
			p.totalRequests.toString(),
			`${p.successRate.toFixed(1)}%`,
			p.averageDurationMs.toFixed(0),
			p.totalPromptTokens.toString(),
			p.totalCompletionTokens.toString(),
			p.totalTokens.toString(),
			p.providerType === 'Local' ? '$0.00' : `$${p.totalInputCost.toFixed(4)}`,
			p.providerType === 'Local' ? '$0.00' : `$${p.totalOutputCost.toFixed(4)}`,
			p.providerType === 'Local' ? '$0.00' : `$${p.totalCost.toFixed(4)}`
		]);

		const csv = [headers, ...rows].map(row => row.join(',')).join('\n');
		const blob = new Blob([csv], { type: 'text/csv' });
		const url = window.URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `llm-usage-${startDate}-to-${endDate}.csv`;
		document.body.appendChild(a);
		a.click();
		window.URL.revokeObjectURL(url);
		document.body.removeChild(a);
		notifications.add({ title: 'Export Complete', message: 'CSV file downloaded', type: 'success' });
	}

	// Sorted provider breakdown
	let sortedProviders = $derived.by(() => {
		const sorted = [...providerBreakdown].sort((a, b) => {
			let aVal: number, bVal: number;
			switch (providerSortBy) {
				case 'cost':
					aVal = a.totalCost;
					bVal = b.totalCost;
					break;
				case 'requests':
					aVal = a.totalRequests;
					bVal = b.totalRequests;
					break;
				case 'tokens':
					aVal = a.totalTokens;
					bVal = b.totalTokens;
					break;
				default:
					aVal = a.totalCost;
					bVal = b.totalCost;
			}
			return providerSortDesc ? bVal - aVal : aVal - bVal;
		});
		return sorted;
	});

	// Calculate max cost for bar visualization
	let maxProviderCost = $derived(
		providerBreakdown.length > 0
			? Math.max(...providerBreakdown.map(p => p.totalCost))
			: 1
	);

</script>

<div class="space-y-6">
	<!-- Date Range Controls -->
	<div class="flex flex-wrap items-end gap-4 justify-between">
		<div class="flex flex-wrap items-end gap-4">
			<!-- Preset buttons -->
			<div class="space-y-2">
				<Label class="text-xs text-muted-foreground">Quick Select</Label>
				<div class="flex gap-1">
					{#each Object.entries(DATE_RANGE_PRESETS) as [key, { label }]}
						<Button
							variant={!useCustomRange && selectedPreset === key ? 'default' : 'outline'}
							size="sm"
							onclick={() => handlePresetChange(key as DateRangePreset)}
						>
							{label}
						</Button>
					{/each}
				</div>
			</div>

			<!-- Custom date range -->
			<div class="flex items-end gap-2">
				<div class="space-y-2">
					<Label for="startDate" class="text-xs text-muted-foreground">From</Label>
					<Input
						id="startDate"
						type="date"
						bind:value={startDate}
						class="w-36"
					/>
				</div>
				<div class="space-y-2">
					<Label for="endDate" class="text-xs text-muted-foreground">To</Label>
					<Input
						id="endDate"
						type="date"
						bind:value={endDate}
						class="w-36"
					/>
				</div>
				<Button variant="outline" size="sm" onclick={applyCustomRange}>
					<Calendar class="h-4 w-4 mr-1" />
					Apply
				</Button>
			</div>
		</div>

		<!-- Actions -->
		<div class="flex gap-2">
			<Button variant="outline" onclick={refreshUsageData} disabled={refreshing}>
				<RefreshCw class="h-4 w-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
				Refresh
			</Button>
			<Button variant="outline" onclick={exportToCsv} disabled={exporting || !providerBreakdown.length}>
				<Download class="h-4 w-4 mr-2" />
				Export CSV
			</Button>
		</div>
	</div>

	<!-- Error Message -->
	{#if errorMessage}
		<Card class="border-destructive/50">
			<CardContent class="pt-6">
				<div class="flex items-center gap-3 text-destructive">
					<AlertTriangle class="h-5 w-5 shrink-0" />
					<p class="text-sm">{errorMessage}</p>
				</div>
			</CardContent>
		</Card>
	{/if}

	<!-- Summary Cards - Adaptive based on local vs cloud usage -->
	<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
		<!-- Cloud Costs Card (only if cloud usage exists) -->
		{#if hasCloudUsage}
			<Card>
				<CardContent class="pt-6">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
							<DollarSign class="h-5 w-5 text-green-600 dark:text-green-400" />
						</div>
						<div>
							<p class="text-sm text-muted-foreground">
								{hasLocalUsage ? 'Cloud Costs' : 'Total Cost'}
							</p>
							<p class="text-2xl font-bold">{formatCurrency(cloudSummary.totalCost, 2)}</p>
						</div>
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Local Usage Card (only if local usage exists) -->
		{#if hasLocalUsage}
			<Card>
				<CardContent class="pt-6">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
							<Server class="h-5 w-5 text-purple-600 dark:text-purple-400" />
						</div>
						<div>
							<p class="text-sm text-muted-foreground">Local Requests</p>
							<p class="text-2xl font-bold">{localSummary.totalRequests.toLocaleString()}</p>
							<Badge variant="secondary" class="mt-1 text-xs bg-purple-100 dark:bg-purple-900/30 text-purple-700 dark:text-purple-300">Free</Badge>
						</div>
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Total Requests Card -->
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
						<Activity class="h-5 w-5 text-blue-600 dark:text-blue-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Total Requests</p>
						<p class="text-2xl font-bold">{(summary?.totalRequests ?? 0).toLocaleString()}</p>
					</div>
				</div>
			</CardContent>
		</Card>

		<!-- Show Avg Cost only if cloud usage, otherwise show Avg Latency -->
		{#if hasCloudUsage && !hasLocalUsage}
			<Card>
				<CardContent class="pt-6">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
							<Hash class="h-5 w-5 text-purple-600 dark:text-purple-400" />
						</div>
						<div>
							<p class="text-sm text-muted-foreground">Avg Cost/Request</p>
							<p class="text-2xl font-bold">{formatCurrency(summary?.averageCostPerRequest ?? 0, 4)}</p>
						</div>
					</div>
				</CardContent>
			</Card>
		{:else if hasLocalUsage && !hasCloudUsage}
			<Card>
				<CardContent class="pt-6">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-cyan-100 dark:bg-cyan-900/30 rounded-lg">
							<Clock class="h-5 w-5 text-cyan-600 dark:text-cyan-400" />
						</div>
						<div>
							<p class="text-sm text-muted-foreground">Avg Latency</p>
							<p class="text-2xl font-bold">{localSummary.averageDurationMs.toFixed(0)}ms</p>
						</div>
					</div>
				</CardContent>
			</Card>
		{:else}
			<!-- Mixed: Show avg cost -->
			<Card>
				<CardContent class="pt-6">
					<div class="flex items-center gap-3">
						<div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
							<Hash class="h-5 w-5 text-purple-600 dark:text-purple-400" />
						</div>
						<div>
							<p class="text-sm text-muted-foreground">Avg Cost/Request</p>
							<p class="text-2xl font-bold">{formatCurrency(summary?.averageCostPerRequest ?? 0, 4)}</p>
						</div>
					</div>
				</CardContent>
			</Card>
		{/if}

		<!-- Success Rate Card -->
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-orange-100 dark:bg-orange-900/30 rounded-lg">
						<TrendingUp class="h-5 w-5 text-orange-600 dark:text-orange-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Success Rate</p>
						<p class="text-2xl font-bold">{(summary?.successRate ?? 0).toFixed(1)}%</p>
					</div>
				</div>
			</CardContent>
		</Card>
	</div>

	<!-- Token Summary -->
	<Card>
		<CardHeader>
			<CardTitle class="text-lg flex items-center gap-2">
				<Zap class="h-5 w-5 text-yellow-500" />
				Token Usage
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="grid grid-cols-3 gap-6">
				<div class="text-center p-4 bg-muted/30 rounded-lg">
					<p class="text-sm text-muted-foreground mb-1">Input Tokens</p>
					<p class="text-2xl font-bold">{formatTokenCount(summary?.totalPromptTokens ?? 0)}</p>
					<p class="text-sm text-green-600">{formatCurrency(summary?.totalInputCost ?? 0, 4)}</p>
				</div>
				<div class="text-center p-4 bg-muted/30 rounded-lg">
					<p class="text-sm text-muted-foreground mb-1">Output Tokens</p>
					<p class="text-2xl font-bold">{formatTokenCount(summary?.totalCompletionTokens ?? 0)}</p>
					<p class="text-sm text-blue-600">{formatCurrency(summary?.totalOutputCost ?? 0, 4)}</p>
				</div>
				<div class="text-center p-4 bg-primary/10 rounded-lg">
					<p class="text-sm text-muted-foreground mb-1">Total Tokens</p>
					<p class="text-2xl font-bold">{formatTokenCount(summary?.totalTokens ?? 0)}</p>
					<p class="text-sm text-primary">{formatCurrency(summary?.totalCost ?? 0, 4)}</p>
				</div>
			</div>
		</CardContent>
	</Card>

	<!-- Provider Breakdown -->
	<ProviderBreakdownCard
		{loading}
		{sortedProviders}
		{hasCloudUsage}
		{hasLocalUsage}
		{maxProviderCost}
		{providerSortBy}
		{providerSortDesc}
		onSortByChange={(v) => providerSortBy = v}
		onSortDirectionToggle={() => providerSortDesc = !providerSortDesc}
	/>

	<!-- Model Breakdown -->
	{#if modelBreakdown.length > 0}
		<ModelBreakdownCard {modelRows} {rangeDays} />
	{/if}

	<!-- Daily Trend (Simple list for now, can add chart later) -->
	{#if dailyUsage.length > 0}
		<Card>
			<CardHeader>
				<CardTitle class="text-lg flex items-center gap-2">
					<TrendingUp class="h-5 w-5" />
					Daily Usage Trend
				</CardTitle>
			</CardHeader>
			<CardContent>
				<div class="overflow-x-auto">
					<table class="w-full text-sm">
						<thead>
							<tr class="border-b">
								<th class="text-left py-2 px-3 font-medium">Date</th>
								<th class="text-right py-2 px-3 font-medium">Requests</th>
								<th class="text-right py-2 px-3 font-medium">Tokens</th>
								<th class="text-right py-2 px-3 font-medium">Cost</th>
							</tr>
						</thead>
						<tbody>
							{#each dailyUsage as day}
								<tr class="border-b hover:bg-muted/30">
									<td class="py-2 px-3">{new Date(day.date).toLocaleDateString()}</td>
									<td class="py-2 px-3 text-right">{day.requests.toLocaleString()}</td>
									<td class="py-2 px-3 text-right">{formatTokenCount(day.totalTokens)}</td>
									<td class="py-2 px-3 text-right font-medium">{formatCurrency(day.totalCost, 4)}</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>
			</CardContent>
		</Card>
	{/if}
</div>

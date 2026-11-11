<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Button } from '$lib/components/ui/button';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { RefreshCw, Trash2 } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type {
		LlmRequestLogDto,
		LlmRequestLogSummaryDto,
		LlmRequestLogPagedResponse,
		LlmRequestLogQueryParams,
		LlmOverallStatsDto
	} from '$lib/types/llmRequestLog';
	import type { LlmServer } from '$lib/types/llmServer';
	import LogsStatsCards from './llm-logs/LogsStatsCards.svelte';
	import LogsFilterBar from './llm-logs/LogsFilterBar.svelte';
	import LogsTable from './llm-logs/LogsTable.svelte';
	import LogBreakdownPanels from './llm-logs/LogBreakdownPanels.svelte';
	import LogDetailsDialog from './llm-logs/LogDetailsDialog.svelte';

	interface Props {
		showHeader?: boolean;
		showStats?: boolean;
		showFilters?: boolean;
		showModelStats?: boolean;
		showErrorDistribution?: boolean;
		compact?: boolean;
		autoRefresh?: boolean;
		pageSize?: number;
		cyberTheme?: boolean;
	}

	let {
		showHeader = true,
		showStats = true,
		showFilters = true,
		showModelStats = true,
		showErrorDistribution = true,
		autoRefresh = true,
		pageSize = 25,
		cyberTheme = false
	}: Props = $props();

	let logs = $state<LlmRequestLogSummaryDto[]>([]);
	let stats = $state<LlmOverallStatsDto | null>(null);
	let servers = $state<LlmServer[]>([]);
	let models = $state<string[]>([]);
	let operationTypes = $state<string[]>([]);
	let loading = $state(false);
	let refreshing = $state(false);

	// svelte-ignore state_referenced_locally
	let pagination = $state({
		page: 1,
		pageSize: pageSize,
		totalCount: 0,
		totalPages: 0
	});

	// svelte-ignore state_referenced_locally
	let filters = $state<LlmRequestLogQueryParams>({
		page: 1,
		pageSize: pageSize,
		serverId: undefined,
		model: undefined,
		operationType: undefined,
		success: undefined,
		startDate: undefined,
		endDate: undefined,
		sortBy: 'requestTimestamp',
		sortDescending: true
	});

	let selectedLogDetails = $state<LlmRequestLogDto | null>(null);
	let loadingDetails = $state(false);
	let detailsDialogOpen = $state(false);

	let clearDialogOpen = $state(false);
	let clearing = $state(false);

	let unsubscribePoll: (() => void) | null = null;

	onMount(async () => {
		await Promise.all([loadLogs(), loadStats(), loadServers(), loadModels(), loadOperationTypes()]);

		if (autoRefresh) {
			unsubscribePoll = onPoll('medium', () => {
				if (!loading) {
					refreshData();
				}
			});
		}
	});

	onDestroy(() => {
		unsubscribePoll?.();
	});

	async function loadLogs() {
		try {
			loading = true;
			const params = new URLSearchParams();

			params.append('page', filters.page?.toString() || '1');
			params.append('pageSize', filters.pageSize?.toString() || pageSize.toString());

			if (filters.serverId) params.append('serverId', filters.serverId.toString());
			if (filters.model) params.append('model', filters.model);
			if (filters.operationType) params.append('operationType', filters.operationType);
			if (filters.success !== undefined) params.append('success', filters.success.toString());
			if (filters.startDate) params.append('startDate', filters.startDate);
			if (filters.endDate) params.append('endDate', filters.endDate);
			if (filters.sortBy) params.append('sortBy', filters.sortBy);
			if (filters.sortDescending !== undefined) params.append('sortDescending', filters.sortDescending.toString());

			const response = await apiService.get<LlmRequestLogPagedResponse>(`/api/llmrequestlog?${params}`);
			if (response.success && response.data) {
				logs = response.data.items;
				pagination = {
					page: response.data.page,
					pageSize: response.data.pageSize,
					totalCount: response.data.totalCount,
					totalPages: response.data.totalPages
				};
			}
		} catch (err) {
			logger.error('Failed to load LLM request logs', err);
			notifications.add({ title: 'Error', message: 'Failed to load request logs', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function loadStats() {
		try {
			const response = await apiService.get<LlmOverallStatsDto>('/api/llmrequestlog/stats');
			if (response.success && response.data) {
				stats = response.data;
			}
		} catch (error) {
			logger.error('Failed to load stats:', error);
		}
	}

	async function loadServers() {
		try {
			const response = await apiService.get<LlmServer[]>('/api/llmserver');
			if (response.success && response.data) {
				servers = response.data;
			}
		} catch (error) {
			logger.error('Failed to load servers:', error);
		}
	}

	async function loadModels() {
		try {
			const response = await apiService.get<string[]>('/api/llmrequestlog/models');
			if (response.success && response.data) {
				models = response.data;
			}
		} catch (error) {
			logger.error('Failed to load models:', error);
		}
	}

	async function loadOperationTypes() {
		try {
			const response = await apiService.get<string[]>('/api/llmrequestlog/operation-types');
			if (response.success && response.data) {
				operationTypes = response.data;
			}
		} catch (error) {
			logger.error('Failed to load operation types:', error);
		}
	}

	async function refreshData() {
		refreshing = true;
		await Promise.all([loadLogs(), loadStats()]);
		refreshing = false;
	}

	async function loadLogDetails(logId: number) {
		try {
			loadingDetails = true;
			const response = await apiService.get<LlmRequestLogDto>(`/api/llmrequestlog/${logId}`);
			if (response.success && response.data) {
				selectedLogDetails = response.data;
			}
		} catch (err) {
			logger.error('Failed to load LLM log details', err);
			notifications.add({ title: 'Error', message: 'Failed to load log details', type: 'error' });
		} finally {
			loadingDetails = false;
		}
	}

	function openLogDetails(logId: number) {
		selectedLogDetails = null;
		detailsDialogOpen = true;
		loadLogDetails(logId);
	}

	function handleDetailsOpenChange(open: boolean) {
		detailsDialogOpen = open;
		if (!open) {
			selectedLogDetails = null;
		}
	}

	async function applyFilters() {
		filters.page = 1;
		await loadLogs();
	}

	async function clearFilters() {
		filters = {
			page: 1,
			pageSize: pageSize,
			serverId: undefined,
			model: undefined,
			operationType: undefined,
			success: undefined,
			startDate: undefined,
			endDate: undefined,
			sortBy: 'requestTimestamp',
			sortDescending: true
		};
		await loadLogs();
	}

	async function goToPage(page: number) {
		if (page < 1 || page > pagination.totalPages) return;
		filters.page = page;
		await loadLogs();
	}

	async function clearAllLogs() {
		try {
			clearing = true;
			const response = await apiService.delete<{ deleted: number; message: string }>('/api/llmrequestlog/clear-all');
			if (response.success && response.data) {
				notifications.add({
					title: 'Logs Cleared',
					message: response.data.message || `Deleted ${response.data.deleted} logs`,
					type: 'success'
				});
				await Promise.all([loadLogs(), loadStats()]);
			} else {
				notifications.add({ title: 'Error', message: 'Failed to clear logs', type: 'error' });
			}
		} catch (err) {
			logger.error('Failed to clear LLM logs', err);
			notifications.add({ title: 'Error', message: 'Failed to clear logs', type: 'error' });
		} finally {
			clearing = false;
			clearDialogOpen = false;
		}
	}

	let totalRequests = $derived(stats?.totalRequests ?? 0);
	let successRate = $derived(stats?.overallSuccessRate ?? 0);
	let totalTokens = $derived((stats?.totalPromptTokens ?? 0) + (stats?.totalCompletionTokens ?? 0));
	let avgDuration = $derived(stats?.avgDurationMs ?? 0);
	let errorCount = $derived(stats?.totalFailed ?? 0);
</script>

<div class="space-y-6 min-w-0 w-full">
	{#if showHeader}
		<div class="flex justify-between items-center">
			<div>
				{#if cyberTheme}
					<h2 class="text-xl font-bold text-cyan-100">LLM Request Logs</h2>
					<p class="text-cyan-300/70 text-sm">Monitor and analyze LLM API requests across all servers</p>
				{:else}
					<h2 class="text-xl font-bold">LLM Request Logs</h2>
					<p class="text-muted-foreground text-sm">Monitor and analyze LLM API requests across all servers</p>
				{/if}
			</div>
			<div class="flex items-center gap-3">
				{#if cyberTheme}
					<div class="flex items-center space-x-2 px-3 py-2 rounded-lg {autoRefresh ? 'bg-emerald-600/20 border border-emerald-400/30' : 'bg-slate-600/20 border border-slate-400/30'}">
						<div class="w-2 h-2 rounded-full {autoRefresh ? 'bg-emerald-400 animate-pulse' : 'bg-slate-400'}"></div>
						<span class="text-xs font-mono {autoRefresh ? 'text-emerald-300' : 'text-slate-300'}">{autoRefresh ? 'LIVE' : 'STATIC'}</span>
						{#if autoRefresh}<span class="text-xs text-emerald-300/60">30s</span>{/if}
					</div>
				{:else}
					<div class="flex items-center gap-2 px-3 py-1.5 rounded-md border {autoRefresh ? 'bg-green-50 dark:bg-green-900/20 border-green-200 dark:border-green-700' : 'bg-muted border-border'}">
						<div class="w-2 h-2 rounded-full {autoRefresh ? 'bg-green-500 animate-pulse' : 'bg-muted-foreground'}"></div>
						<span class="text-xs font-medium {autoRefresh ? 'text-green-700 dark:text-green-300' : 'text-muted-foreground'}">{autoRefresh ? 'Live Updates' : 'Static'}</span>
						{#if autoRefresh}<span class="text-xs text-green-600/70 dark:text-green-400/70">every 30s</span>{/if}
					</div>
				{/if}

				{#if cyberTheme}
					<button type="button" onclick={refreshData} disabled={refreshing} class="command-button flex items-center space-x-2 px-4 py-2 rounded-lg">
						<RefreshCw class="h-4 w-4 {refreshing ? 'animate-spin' : ''}" />
						<span>Refresh</span>
					</button>
					<button type="button" onclick={() => clearDialogOpen = true} disabled={pagination.totalCount === 0} class="command-button flex items-center space-x-2 px-4 py-2 rounded-lg text-red-300 hover:text-red-200">
						<Trash2 class="h-4 w-4" />
						<span>Clear Logs</span>
					</button>
				{:else}
					<Button variant="outline" size="sm" onclick={refreshData} disabled={refreshing}>
						<RefreshCw class="h-4 w-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
						Refresh
					</Button>
					<Button variant="outline" size="sm" onclick={() => clearDialogOpen = true} disabled={pagination.totalCount === 0}>
						<Trash2 class="h-4 w-4 mr-2" />
						Clear Logs
					</Button>
				{/if}
			</div>
		</div>
	{/if}

	{#if showStats}
		<LogsStatsCards {totalRequests} {successRate} {totalTokens} {avgDuration} {errorCount} {cyberTheme} />
	{/if}

	{#if showFilters}
		<LogsFilterBar bind:filters {servers} {models} {operationTypes} {cyberTheme} onApply={applyFilters} onClear={clearFilters} />
	{/if}

	<LogsTable {logs} {loading} {pagination} {cyberTheme} onOpenDetails={openLogDetails} onGoToPage={goToPage} />

	{#if !cyberTheme}
		<LogBreakdownPanels {stats} {showModelStats} {showErrorDistribution} />
	{/if}
</div>

<Dialog bind:open={clearDialogOpen}>
	<DialogContent class="max-w-md">
		<DialogHeader>
			<DialogTitle>Clear All Request Logs?</DialogTitle>
			<DialogDescription>
				This will permanently delete all <strong>{pagination.totalCount.toLocaleString()}</strong> request logs. This action cannot be undone.
			</DialogDescription>
		</DialogHeader>
		<DialogFooter class="gap-2 sm:gap-0">
			<Button variant="outline" onclick={() => clearDialogOpen = false}>Cancel</Button>
			<Button variant="destructive" onclick={clearAllLogs} disabled={clearing}>
				{#if clearing}
					<RefreshCw class="h-4 w-4 mr-2 animate-spin" />
					Clearing...
				{:else}
					Delete All Logs
				{/if}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>

<LogDetailsDialog
	bind:open={detailsDialogOpen}
	{loadingDetails}
	details={selectedLogDetails}
	onOpenChange={handleDetailsOpenChange}
/>

<style>
	.command-button {
		background: linear-gradient(135deg, rgba(51, 65, 85, 0.8), rgba(71, 85, 105, 0.8));
		border: 1px solid rgba(148, 163, 184, 0.3);
		color: rgb(226, 232, 240);
		box-shadow: 0 0 15px rgba(59, 130, 246, 0.1);
		transition: all 0.3s;
	}

	.command-button:hover {
		background: linear-gradient(135deg, rgba(71, 85, 105, 0.8), rgba(100, 116, 139, 0.8));
		box-shadow: 0 0 25px rgba(59, 130, 246, 0.2);
		transform: translateY(-1px);
	}

	.command-button:disabled {
		opacity: 0.5;
		cursor: not-allowed;
		transform: none;
	}

	:global(.holographic-text) {
		text-shadow: 0 0 10px rgba(96, 165, 250, 0.3);
	}

	:global(.metric-display) {
		text-shadow: 0 0 15px currentColor;
	}

	:global(.cyber-input) {
		background-color: rgb(30 41 59);
		border: 2px solid rgb(71 85 105);
		color: rgb(165 243 252);
		border-radius: 0.5rem;
		padding: 0.5rem 0.75rem;
		transition: all 0.3s;
	}

	:global(.cyber-input::placeholder) {
		color: rgba(165, 243, 252, 0.5);
	}

	:global(.cyber-input:focus) {
		border-color: rgb(34 211 238);
		box-shadow: 0 0 0 2px rgb(6 182 212);
		background-color: rgb(51 65 85);
		outline: none;
	}

	:global(.cyber-select) {
		background-color: rgb(30 41 59);
		border: 2px solid rgb(71 85 105);
		color: rgb(165 243 252);
		border-radius: 0.5rem;
		padding: 0.5rem 0.75rem;
		transition: all 0.3s;
	}

	:global(.cyber-select:focus) {
		border-color: rgb(34 211 238);
		box-shadow: 0 0 0 2px rgb(6 182 212);
		background-color: rgb(51 65 85);
		outline: none;
	}

	:global(.cyber-select option) {
		background-color: rgb(30 41 59);
		color: rgb(165 243 252);
	}
</style>

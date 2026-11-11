<script lang="ts">
	import { onMount, onDestroy, setContext } from 'svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import { RefreshCw } from '@lucide/svelte';
	import { AdminPage, AdminLoading } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import { getStatusBg, getStatusColor, type SystemAlert, type SystemMetrics } from './components/types';
	import { ADMIN_SYSTEM_CONTEXT, type AdminSystemContext } from './context';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	let loading = $state(true);
	let autoRefresh = $state(true);
	let unsubscribePoll: (() => void) | null = null;
	let lastRefresh = $state(new Date());
	let systemMetrics = $state<SystemMetrics | null>(null);
	let connected = $state(false);
	let alerts = $state<SystemAlert[]>([]);

	const tabs = tabsForParent('System status');

	async function loadData() {
		loading = true;
		try {
			const response = await apiService.get('/api/scrapers/python-health');
			if (response.success && 'data' in response) {
				systemMetrics = response.data as SystemMetrics;
				connected = true;
			} else {
				systemMetrics = null;
				connected = false;
			}
			lastRefresh = new Date();
		} catch {
			// Keep page navigable even when the health endpoint is offline.
			systemMetrics = null;
			connected = false;
			lastRefresh = new Date();
		} finally {
			loading = false;
		}
	}

	function startAutoRefresh() {
		if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}
		if (autoRefresh) {
			unsubscribePoll = onPoll('medium', () => loadData());
		}
	}

	function addAlert(alert: SystemAlert) {
		alerts = [alert, ...alerts.slice(0, 49)];
	}

	function dismissAlert(id: string) {
		alerts = alerts.filter((a) => a.id !== id);
	}

	function clearAlerts() {
		alerts = [];
	}

	const handleAlertTriggered = (...args: unknown[]) => {
		const data = args[0] as { message?: string; severity?: string };
		addAlert({
			id: Date.now().toString(),
			type: 'alert',
			message: data.message || 'System alert triggered',
			timestamp: new Date().toISOString(),
			severity: data.severity || 'warning'
		});
	};

	const handleStaleRunsCleanedUp = (...args: unknown[]) => {
		const data = args[0] as { message?: string; cleanedCount?: number };
		addAlert({
			id: Date.now().toString(),
			type: 'info',
			message: data.message || `${data.cleanedCount || 0} stale runs were cleaned up`,
			timestamp: new Date().toISOString(),
			severity: 'warning'
		});
	};

	onMount(async () => {
		await loadData();
		startAutoRefresh();
		signalrService.on('AlertTriggered', handleAlertTriggered);
		signalrService.on('StaleRunsCleanedUp', handleStaleRunsCleanedUp);
	});

	onDestroy(() => {
		if (unsubscribePoll) unsubscribePoll();
		signalrService.off('AlertTriggered', handleAlertTriggered);
		signalrService.off('StaleRunsCleanedUp', handleStaleRunsCleanedUp);
	});

	const ctx: AdminSystemContext = {
		get loading() {
			return loading;
		},
		get systemMetrics() {
			return systemMetrics;
		},
		get connected() {
			return connected;
		},
		get alerts() {
			return alerts;
		},
		dismissAlert,
		clearAlerts,
		refresh: loadData
	};
	setContext(ADMIN_SYSTEM_CONTEXT, ctx);
</script>

<svelte:head>
	<title>System status — SailNexus</title>
</svelte:head>

<AdminPage
	title="System status"
	description="Monitor system resources, services, and performance"
	{tabs}
>
	{#snippet actions()}
		<button
			type="button"
			onclick={() => {
				autoRefresh = !autoRefresh;
				startAutoRefresh();
			}}
			aria-pressed={autoRefresh}
			class="inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1.5 text-sm
			{autoRefresh
				? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-100'
				: 'border-cyan-400/30 bg-cyan-400/5 text-cyan-200'}"
		>
			Auto {autoRefresh ? 'ON' : 'OFF'}
		</button>
		<button
			type="button"
			onclick={() => loadData()}
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/15"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</button>
	{/snippet}

	<div class="mb-4 flex flex-wrap items-center gap-3" data-testid="health-status">
		<span class="inline-flex items-center gap-1.5 text-sm">
			<span
				class="h-2.5 w-2.5 rounded-full {connected ? 'animate-pulse bg-emerald-400' : 'bg-rose-400'}"
			></span>
			<span class="text-cyan-200" data-testid="system-status-text">
				{connected ? 'Connected' : 'Disconnected'}
			</span>
		</span>
		<span
			class="inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium {systemMetrics
				? getStatusBg(systemMetrics.overallStatus)
				: 'border-slate-500/30 bg-slate-500/10'} {systemMetrics
				? getStatusColor(systemMetrics.overallStatus)
				: 'text-cyan-300/70'}"
			data-testid="system-status-badge"
		>
			{systemMetrics
				? systemMetrics.overallStatus?.toUpperCase() || 'UNKNOWN'
				: connected
					? 'PENDING'
					: 'OFFLINE'}
		</span>
		<span class="text-xs text-cyan-300/60">
			Last updated: {lastRefresh.toLocaleTimeString()}
		</span>
	</div>

	{#if loading && !systemMetrics}
		<AdminLoading label="Loading system data…" />
	{:else}
		{@render children()}
	{/if}
</AdminPage>

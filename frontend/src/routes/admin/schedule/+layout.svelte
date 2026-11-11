<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, setContext } from 'svelte';
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		Clock,
		BarChart3,
		Plus,
		AlertTriangle,
		CheckCircle,
		Activity,
		TrendingUp,
		Filter,
		RefreshCw
	} from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import { AdminPage } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import FilterPanel from '$lib/components/scheduling/FilterPanel.svelte';
	import JobWizard from '$lib/components/scheduling/JobWizard.svelte';
	import type { ScheduleHealthStatus } from '$lib/types/scheduling';
	import { ADMIN_SCHEDULE_CONTEXT, type AdminScheduleContext } from './context';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	const tabs = tabsForParent('Schedule');

	let showFilterPanel = $state(false);
	let autoRefresh = $state(true);
	let unsubscribePoll: (() => void) | null = null;
	let showJobWizard = $state(false);
	let connectionStatus = $state<'connected' | 'connecting' | 'disconnected'>('connecting');

	let quickStats = $state({
		activeJobs: 0,
		completedToday: 0,
		failedJobs: 0,
		upcomingJobs: 0,
		unresolvedConflicts: 0,
		systemHealth: 'Excellent' as string,
		nextJobTime: null as string | null
	});

	$effect(() => {
		updateQuickStats();
	});

	$effect(() => {
		if (autoRefresh) {
			unsubscribePoll = onPoll('medium', async () => {
				await schedulingStore.loadDashboard();
				await schedulingStore.loadAnalytics();
				updateQuickStats();
			});
		} else if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}
		return () => {
			if (unsubscribePoll) {
				unsubscribePoll();
				unsubscribePoll = null;
			}
		};
	});

	onMount(async () => {
		try {
			if (!signalrService.connectionStarted) {
				await signalrService.start();
			}
			connectionStatus = 'connected';
			await schedulingStore.loadAll();
			updateQuickStats();
		} catch (error) {
			logger.error('Failed to initialize scheduling:', error);
			connectionStatus = 'disconnected';
			notifications.add({
				type: 'error',
				title: 'Initialization Failed',
				message: 'Failed to initialize scheduling system',
				duration: 8000
			});
		}
	});

	function updateQuickStats() {
		quickStats = {
			activeJobs: schedulingStore.activeJobs.length,
			completedToday: schedulingStore.completedJobs.length,
			failedJobs: schedulingStore.failedJobs.length,
			upcomingJobs: schedulingStore.upcomingJobs.length,
			unresolvedConflicts: schedulingStore.unresolvedConflicts.length,
			systemHealth: getHealthStatusText(schedulingStore.analytics?.overallHealthStatus) || 'Good',
			nextJobTime: schedulingStore.upcomingJobs[0]?.scheduledTime || null
		};
	}

	function getHealthStatusText(status?: ScheduleHealthStatus | string | number): string {
		if (!status) return 'Good';
		if (typeof status === 'string') {
			const s = status.toLowerCase();
			if (s === 'excellent') return 'Excellent';
			if (s === 'good') return 'Good';
			if (s === 'fair') return 'Fair';
			if (s === 'poor') return 'Poor';
			if (s === 'warning') return 'Warning';
			if (s === 'critical') return 'Critical';
			if (s === 'failed') return 'Failed';
			return status;
		}
		switch (status) {
			case 1:
				return 'Excellent';
			case 2:
				return 'Good';
			case 3:
				return 'Fair';
			case 4:
				return 'Poor';
			case 5:
				return 'Warning';
			case 6:
				return 'Critical';
			case 7:
				return 'Failed';
			default:
				return 'Unknown';
		}
	}

	async function handleRefresh() {
		try {
			await schedulingStore.loadAll();
			notifications.add({
				type: 'success',
				title: 'Data Refreshed',
				message: 'All scheduling data has been updated'
			});
		} catch {
			notifications.add({
				type: 'error',
				title: 'Refresh Failed',
				message: 'Failed to refresh scheduling data'
			});
		}
	}

	const ctx: AdminScheduleContext = {
		openJobWizard: () => (showJobWizard = true)
	};
	setContext(ADMIN_SCHEDULE_CONTEXT, ctx);
</script>

<svelte:head>
	<title>Scheduling — SailNexus</title>
</svelte:head>

<AdminPage
	title="Scheduling"
	description="Maritime task orchestration — manage scheduled jobs across the platform"
	{tabs}
>
	{#snippet actions()}
		<div
			class="hidden sm:inline-flex items-center gap-1.5 rounded-md border border-cyan-400/20 bg-slate-900/60 px-2.5 py-1.5 text-xs font-mono text-cyan-200"
		>
			{#if connectionStatus === 'connected'}
				<CheckCircle class="h-3.5 w-3.5 text-emerald-400" />
			{:else if connectionStatus === 'connecting'}
				<RefreshCw class="h-3.5 w-3.5 animate-spin text-amber-300" />
			{:else}
				<AlertTriangle class="h-3.5 w-3.5 text-rose-400" />
			{/if}
			{connectionStatus}
		</div>
		<Button
			variant="outline"
			size="sm"
			onclick={() => (autoRefresh = !autoRefresh)}
			aria-pressed={autoRefresh}
		>
			<RefreshCw class="h-4 w-4 sm:mr-2 {autoRefresh ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Auto {autoRefresh ? 'ON' : 'OFF'}</span>
		</Button>
		<Button variant="outline" size="sm" onclick={handleRefresh}>
			<RefreshCw class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		<Button
			variant={showFilterPanel ? 'default' : 'outline'}
			size="sm"
			onclick={() => (showFilterPanel = !showFilterPanel)}
		>
			<Filter class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Filters</span>
		</Button>
		<Button size="sm" onclick={() => (showJobWizard = true)}>
			<Plus class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">New job</span>
		</Button>
	{/snippet}

	<div class="space-y-4">
		<!-- Quick stats KPI strip — always visible across tabs -->
		<div class="grid grid-cols-2 gap-3 md:grid-cols-3 lg:grid-cols-6">
			{#each [
				{ label: 'Active', icon: Activity, value: quickStats.activeJobs },
				{ label: 'Completed', icon: CheckCircle, value: quickStats.completedToday },
				{ label: 'Failed', icon: AlertTriangle, value: quickStats.failedJobs },
				{ label: 'Upcoming', icon: Clock, value: quickStats.upcomingJobs },
				{ label: 'Conflicts', icon: AlertTriangle, value: quickStats.unresolvedConflicts },
				{ label: 'Health', icon: TrendingUp, value: quickStats.systemHealth }
			] as stat (stat.label)}
				{@const Icon = stat.icon}
				<div class="rounded-lg border border-cyan-400/15 bg-slate-900/50 p-3">
					<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-300/60">
						<Icon class="h-3.5 w-3.5" />
						{stat.label}
					</div>
					<div class="mt-1 truncate text-2xl font-semibold text-cyan-50">
						{stat.value}
					</div>
				</div>
			{/each}
		</div>

		{@render children()}
	</div>

	{#if showFilterPanel}
		<div
			class="fixed inset-y-0 right-0 z-50 w-96 border-l border-cyan-400/20 bg-slate-900/95 shadow-2xl backdrop-blur"
		>
			<FilterPanel bind:isOpen={showFilterPanel} />
		</div>
	{/if}
</AdminPage>

<JobWizard bind:isOpen={showJobWizard} />

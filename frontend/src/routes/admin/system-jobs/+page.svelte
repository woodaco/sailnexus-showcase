<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import {
		Clock,
		AlertTriangle,
		RefreshCw,
		TrendingUp,
		ExternalLink
	} from '@lucide/svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { canManageSystemJobs } from '$lib/constants/roles';
	import { type SystemJobsSummaryDto, isFailedStatus } from '$lib/components/admin/system-jobs/jobUtils';
	import StatsCards from '$lib/components/admin/system-jobs/StatsCards.svelte';
	import AllJobsTable from '$lib/components/admin/system-jobs/AllJobsTable.svelte';
	import RecurringJobsTable from '$lib/components/admin/system-jobs/RecurringJobsTable.svelte';
	import FailedJobsTable from '$lib/components/admin/system-jobs/FailedJobsTable.svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError
	} from '$lib/components/admin/shell';

	let loading = $state(true);
	let error = $state<string | null>(null);
	let summary = $state<SystemJobsSummaryDto | null>(null);
	let activeTab = $state<'all' | 'recurring' | 'failed'>('all');
	let expandedJobId = $state<string | null>(null);
	let unsubscribePoll: (() => void) | null = null;
	// S17 (FIND-070): Moderators see the jobs; only Admin/SuperAdmin trigger, retry or delete.
	const canManage = $derived(canManageSystemJobs(authStore.user?.roles));

	onMount(async () => {
		await loadData();
		unsubscribePoll = onPoll('medium', loadData);
	});

	onDestroy(() => {
		unsubscribePoll?.();
	});

	async function loadData() {
		loading = summary === null;
		try {
			const response = await apiService.get('/api/admin/system-jobs/summary');
			if (response.success && 'data' in response) {
				summary = response.data as SystemJobsSummaryDto;
				error = null;
			} else {
				error = 'Failed to load jobs data';
			}
		} catch {
			error = 'Error loading jobs';
		} finally {
			loading = false;
		}
	}

	async function triggerJob(jobId: string) {
		try {
			const response = await apiService.post('/api/admin/system-jobs/trigger', { jobId });
			if (response.success) await loadData();
			else error = 'Failed to trigger job';
		} catch {
			error = 'Error triggering job';
		}
	}

	async function retryJob(jobId: string) {
		try {
			const response = await apiService.retrySystemJob(jobId);
			if (response.success) await loadData();
			else error = 'Failed to retry job';
		} catch {
			error = 'Error retrying job';
		}
	}

	async function deleteJob(jobId: string) {
		const ok = await showConfirm({
			title: 'Delete job?',
			message: 'Are you sure you want to delete this background job?',
			confirmLabel: 'Delete',
			variant: 'destructive'
		});
		if (!ok) return;
		try {
			const response = await apiService.delete(`/api/admin/system-jobs/${jobId}`);
			if (response.success) await loadData();
			else error = 'Failed to delete job';
		} catch {
			error = 'Error deleting job';
		}
	}

	function toggleExpand(id: string) {
		expandedJobId = expandedJobId === id ? null : id;
	}

	const failedJobs = $derived(
		summary ? summary.recentJobs.filter((j) => isFailedStatus(j.status)) : []
	);

	function tabClass(tab: 'all' | 'recurring' | 'failed'): string {
		return [
			'inline-flex items-center gap-1.5 whitespace-nowrap rounded-md px-3 py-1.5 text-sm font-medium transition-colors',
			activeTab === tab
				? 'bg-cyan-400/15 text-cyan-50'
				: 'text-cyan-300/70 hover:text-cyan-100 hover:bg-cyan-400/5'
		].join(' ');
	}
</script>

<svelte:head>
	<title>System jobs — SailNexus</title>
</svelte:head>

<AdminPage title="System jobs" description="Manage Hangfire background jobs">
	{#snippet actions()}
		<a
			href="/hangfire"
			target="_blank"
			rel="noreferrer noopener"
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
		>
			<ExternalLink class="h-4 w-4" />
			Hangfire dashboard
		</a>
		<button
			type="button"
			onclick={() => loadData()}
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/15"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && !summary}
		<AdminLoading label="Loading jobs…" />
	{:else}
		<div class="space-y-4">
			{#if error}
				<AdminError message={error} onRetry={loadData} />
			{/if}

			{#if summary}
				<StatsCards {summary} />

				<div class="-mx-4 overflow-x-auto px-4 sm:mx-0 sm:px-0">
					<div class="inline-flex w-max rounded-md border border-cyan-400/15 bg-slate-900/60 p-1">
						<button type="button" onclick={() => (activeTab = 'all')} class={tabClass('all')}>
							<TrendingUp class="h-4 w-4" /> All jobs
						</button>
						<button
							type="button"
							onclick={() => (activeTab = 'recurring')}
							class={tabClass('recurring')}
						>
							<Clock class="h-4 w-4" /> Recurring
						</button>
						<button
							type="button"
							onclick={() => (activeTab = 'failed')}
							class={tabClass('failed')}
						>
							<AlertTriangle class="h-4 w-4" /> Failed
						</button>
					</div>
				</div>

				<AdminSection flush>
					{#if activeTab === 'all'}
						<AllJobsTable
							jobs={summary.recentJobs}
							{expandedJobId}
							onExpand={toggleExpand}
							onTrigger={canManage ? triggerJob : undefined}
							onRetry={canManage ? retryJob : undefined}
							onDelete={canManage ? deleteJob : undefined}
						/>
					{:else if activeTab === 'recurring'}
						<RecurringJobsTable
							jobs={summary.recurringJobs}
							{expandedJobId}
							onExpand={toggleExpand}
							onTrigger={canManage ? triggerJob : undefined}
						/>
					{:else if activeTab === 'failed'}
						<FailedJobsTable
							jobs={failedJobs}
							{expandedJobId}
							onExpand={toggleExpand}
							onRetry={canManage ? retryJob : undefined}
							onDelete={canManage ? deleteJob : undefined}
						/>
					{/if}
				</AdminSection>
			{/if}
		</div>
	{/if}
</AdminPage>

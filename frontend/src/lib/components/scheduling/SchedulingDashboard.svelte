<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { ScheduledJob } from '$lib/types/scheduling';

	const log = logger.scoped('SchedulingDashboard');
	import JobOverviewPanels from './JobOverviewPanels.svelte';
	import RunningJobsPanel from './RunningJobsPanel.svelte';
	import JobsList from './JobsList.svelte';
	import JobDetailsDialog from './JobDetailsDialog.svelte';
	import JobEditDialog, { type EditJobForm } from './JobEditDialog.svelte';

	interface Props {
		onCreateJob?: () => void;
	}
	let { onCreateJob }: Props = $props();

	// Dialog state
	let showJobDialog = $state(false);
	let selectedJob = $state<ScheduledJob | null>(null);

	let showEditDialog = $state(false);
	let editingJob = $state<ScheduledJob | null>(null);
	let editForm = $state<EditJobForm>({
		jobName: '',
		description: '',
		priority: 2,
		estimatedDurationMinutes: 60,
		maxRetries: 3,
		retryDelayMinutes: 5,
		tags: ''
	});
	let editSaving = $state(false);

	// Action loading state (per job / per execution)
	let actionLoading = $state<Record<number, boolean>>({});
	let stopLoading = $state<Record<number, boolean>>({});
	let resettingStuck = $state(false);

	// Job control handlers
	async function startJob(jobId: number) {
		actionLoading[jobId] = true;
		try {
			const result = await schedulingStore.startJob(jobId);
			if (result.success) {
				notifications.add({ type: 'success', title: 'Job Started', message: 'Job has been started successfully' });
			} else {
				notifications.add({ type: 'error', title: 'Start Failed', message: result.error || 'Failed to start job' });
			}
		} finally {
			actionLoading[jobId] = false;
		}
	}

	async function pauseJob(jobId: number) {
		actionLoading[jobId] = true;
		try {
			const result = await schedulingStore.pauseJob(jobId);
			if (result.success) {
				notifications.add({ type: 'info', title: 'Job Paused', message: 'Job has been paused' });
			}
		} finally {
			actionLoading[jobId] = false;
		}
	}

	async function cancelJob(jobId: number) {
		actionLoading[jobId] = true;
		try {
			const result = await schedulingStore.cancelJob(jobId);
			if (result.success) {
				notifications.add({ type: 'warning', title: 'Job Cancelled', message: 'Job has been cancelled' });
			}
		} finally {
			actionLoading[jobId] = false;
		}
	}

	async function retryJob(jobId: number) {
		actionLoading[jobId] = true;
		try {
			const result = await schedulingStore.retryJob(jobId);
			if (result.success) {
				notifications.add({ type: 'info', title: 'Job Retried', message: 'Job has been queued for retry' });
			}
		} finally {
			actionLoading[jobId] = false;
		}
	}

	async function executeJobNow(jobId: number) {
		actionLoading[jobId] = true;
		try {
			const result = await schedulingStore.executeJobNow(jobId);
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Job Executed',
					message: 'Job has been triggered for immediate execution'
				});
				await Promise.all([
					schedulingStore.loadJobs({}),
					schedulingStore.loadAllExecutions(50)
				]);
			} else {
				notifications.add({
					type: 'error',
					title: 'Execution Failed',
					message: result.error || 'Failed to execute job'
				});
			}
		} finally {
			actionLoading[jobId] = false;
		}
	}

	async function stopExecution(executionId: number, jobName: string) {
		stopLoading[executionId] = true;
		try {
			const result = await schedulingStore.stopExecution(executionId, 'Stopped by user from dashboard');
			if (result.success) {
				notifications.add({
					type: 'warning',
					title: 'Execution Stopped',
					message: `Execution of "${jobName}" has been stopped`
				});
				await schedulingStore.loadAllExecutions(50);
			} else {
				notifications.add({
					type: 'error',
					title: 'Stop Failed',
					message: result.error || 'Failed to stop execution'
				});
			}
		} finally {
			stopLoading[executionId] = false;
		}
	}

	async function resetStuckJobs() {
		resettingStuck = true;
		try {
			const result = await schedulingStore.resetAllStuckJobs();
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Stuck Jobs Reset',
					message: result.message || `Reset ${result.resetCount || 0} stuck jobs`
				});
				await schedulingStore.loadAllExecutions(50);
			} else {
				notifications.add({
					type: 'error',
					title: 'Reset Failed',
					message: result.error || 'Failed to reset stuck jobs'
				});
			}
		} finally {
			resettingStuck = false;
		}
	}

	// Dialog handlers
	function openJobDialog(job: ScheduledJob) {
		selectedJob = job;
		showJobDialog = true;
	}

	function openEditDialog(job: ScheduledJob, event?: Event) {
		event?.stopPropagation();
		editingJob = job;
		editForm = {
			jobName: job.jobName || '',
			description: job.description || '',
			priority: job.priority || 2,
			estimatedDurationMinutes: job.estimatedDurationMinutes || 60,
			maxRetries: job.maxRetries || 3,
			retryDelayMinutes: job.retryDelayMinutes || 5,
			tags: job.tags || ''
		};
		showEditDialog = true;
		showJobDialog = false;
	}

	async function saveEditedJob() {
		if (!editingJob) return;
		editSaving = true;
		try {
			const updateData = {
				jobName: editForm.jobName,
				description: editForm.description,
				priority: editForm.priority,
				estimatedDurationMinutes: editForm.estimatedDurationMinutes,
				maxRetries: editForm.maxRetries,
				retryDelayMinutes: editForm.retryDelayMinutes,
				tags: editForm.tags,
				scraperConfigurationId: editingJob.scraperConfigurationId ?? 0,
				scheduledTime: editingJob.scheduledTime,
				isRecurring: editingJob.isRecurring,
				recurrenceType: editingJob.recurrenceType,
				cronExpression: editingJob.cronExpression
			};
			const result = await schedulingStore.updateJob(editingJob.id, updateData);
			if (result.success) {
				notifications.add({
					type: 'success',
					title: 'Job Updated',
					message: `Job "${editForm.jobName}" has been updated successfully`
				});
				showEditDialog = false;
				editingJob = null;
			} else {
				notifications.add({
					type: 'error',
					title: 'Update Failed',
					message: result.error || 'Failed to update job'
				});
			}
		} catch (err) {
			log.error('Job update failed', err);
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'An error occurred while updating the job'
			});
		} finally {
			editSaving = false;
		}
	}

	function cancelEdit() {
		showEditDialog = false;
		editingJob = null;
	}
</script>

<div class="space-y-6">
	<JobOverviewPanels
		{stopLoading}
		onOpenJob={openJobDialog}
		onStopExecution={stopExecution}
	/>

	<RunningJobsPanel
		{actionLoading}
		{stopLoading}
		onStopExecution={stopExecution}
		onCancelJob={cancelJob}
	/>

	<JobsList
		{actionLoading}
		{resettingStuck}
		{onCreateJob}
		onOpenJob={openJobDialog}
		onOpenEdit={openEditDialog}
		onStartJob={startJob}
		onPauseJob={pauseJob}
		onCancelJob={cancelJob}
		onRetryJob={retryJob}
		onExecuteNow={executeJobNow}
		onResetStuck={resetStuckJobs}
	/>
</div>

<JobDetailsDialog
	open={showJobDialog}
	job={selectedJob}
	{actionLoading}
	onOpenChange={(o) => (showJobDialog = o)}
	onStartJob={startJob}
	onPauseJob={pauseJob}
	onCancelJob={cancelJob}
	onRetryJob={retryJob}
	onOpenEdit={(j) => openEditDialog(j)}
/>

<JobEditDialog
	open={showEditDialog}
	job={editingJob}
	bind:form={editForm}
	saving={editSaving}
	onOpenChange={(o) => { if (!o) cancelEdit(); }}
	onSave={saveEditedJob}
	onCancel={cancelEdit}
/>

<script lang="ts">
	import { getContext } from 'svelte';
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { AdminSection, AdminLoading } from '$lib/components/admin/shell';
	import CalendarView from '$lib/components/scheduling/CalendarView.svelte';
	import { ADMIN_SCHEDULE_CONTEXT, type AdminScheduleContext } from '../context';

	const ctx = getContext<AdminScheduleContext>(ADMIN_SCHEDULE_CONTEXT);
</script>

<AdminSection flush>
	<div class="p-4 sm:p-5">
		{#if schedulingStore.loading.jobs}
			<AdminLoading label="Loading calendar…" />
		{:else}
			<CalendarView
				onCreateJob={ctx.openJobWizard}
				onJobSelect={(job) => {
					schedulingStore.selectedJob = job;
					notifications.add({
						type: 'info',
						title: 'Job Selected',
						message: `Viewing details for "${job.jobName || 'Unnamed Job'}"`
					});
				}}
			/>
		{/if}
	</div>
</AdminSection>

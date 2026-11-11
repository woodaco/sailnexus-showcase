<script lang="ts">
	import { getContext } from 'svelte';
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { AdminSection, AdminLoading } from '$lib/components/admin/shell';
	import SchedulingDashboard from '$lib/components/scheduling/SchedulingDashboard.svelte';
	import { ADMIN_SCHEDULE_CONTEXT, type AdminScheduleContext } from './context';

	const ctx = getContext<AdminScheduleContext>(ADMIN_SCHEDULE_CONTEXT);
</script>

<AdminSection flush>
	<div class="p-4 sm:p-5">
		{#if schedulingStore.loading.dashboard}
			<AdminLoading label="Loading dashboard…" />
		{:else}
			<SchedulingDashboard onCreateJob={ctx.openJobWizard} />
		{/if}
	</div>
</AdminSection>

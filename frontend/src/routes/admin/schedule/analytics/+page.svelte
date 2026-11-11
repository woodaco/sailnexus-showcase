<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { AdminSection, AdminLoading } from '$lib/components/admin/shell';
	import SchedulingAnalytics from '$lib/components/scheduling/SchedulingAnalytics.svelte';
</script>

<AdminSection flush>
	<div class="p-4 sm:p-5">
		{#if schedulingStore.loading.analytics}
			<AdminLoading label="Loading analytics…" />
		{:else}
			<SchedulingAnalytics />
		{/if}
	</div>
</AdminSection>

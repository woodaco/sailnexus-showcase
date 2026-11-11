<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { AdminSection, AdminLoading } from '$lib/components/admin/shell';
	import TimelineView from '$lib/components/scheduling/TimelineView.svelte';
</script>

<AdminSection flush>
	<div class="p-4 sm:p-5">
		{#if schedulingStore.loading.jobs}
			<AdminLoading label="Loading timeline…" />
		{:else}
			<TimelineView />
		{/if}
	</div>
</AdminSection>

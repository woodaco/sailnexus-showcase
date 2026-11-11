<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { AdminSection, AdminLoading } from '$lib/components/admin/shell';
	import ConflictResolution from '$lib/components/scheduling/ConflictResolution.svelte';
</script>

<AdminSection flush>
	<div class="p-4 sm:p-5">
		{#if schedulingStore.loading.conflicts}
			<AdminLoading label="Loading conflicts…" />
		{:else}
			<ConflictResolution />
		{/if}
	</div>
</AdminSection>

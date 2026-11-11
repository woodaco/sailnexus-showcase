<script lang="ts">
	import LlmRequestLogsPanel from '$lib/components/admin/LlmRequestLogsPanel.svelte';
</script>

<LlmRequestLogsPanel
	showHeader={true}
	showStats={true}
	showFilters={true}
	showModelStats={true}
	showErrorDistribution={true}
	autoRefresh={true}
/>
